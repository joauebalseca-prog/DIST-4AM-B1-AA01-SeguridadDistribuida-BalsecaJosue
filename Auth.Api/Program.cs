using Auth.Api.Data;
using Auth.Api.Models;
using Auth.Api.Services;
using Google.Apis.Auth.AspNetCore3;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. BASE DE DATOS AUTHDB
// ==========================================

builder.Services.AddDbContext<AuthDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

// ==========================================
// 2. ASP.NET CORE IDENTITY
// ==========================================

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Requisitos de contraseña
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 8;

    // Correo único
    options.User.RequireUniqueEmail = true;

    // Bloqueo por intentos fallidos
    options.Lockout.DefaultLockoutTimeSpan =
        TimeSpan.FromMinutes(15);

    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
})
.AddEntityFrameworkStores<AuthDbContext>()
.AddDefaultTokenProviders();

// ==========================================
// 2.1 CADUCIDAD DE TOKENS DE IDENTITY
// ==========================================

// Los tokens del proveedor predeterminado
// de Identity durarán 15 minutos.

builder.Services.Configure<DataProtectionTokenProviderOptions>(
    options =>
    {
        options.TokenLifespan = TimeSpan.FromMinutes(15);
    });

// ==========================================
// 3. CONFIGURACIÓN JWT
// ==========================================

string jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "No se configuró Jwt:Key.");

string jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "No se configuró Jwt:Issuer.");

string jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "No se configuró Jwt:Audience.");

byte[] keyBytes = Convert.FromBase64String(jwtKey);

if (keyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "La clave JWT debe tener al menos 32 bytes.");
}

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme =
            JwtBearerDefaults.AuthenticationScheme;

        options.DefaultChallengeScheme =
            JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,

                ValidateAudience = true,
                ValidAudience = jwtAudience,

                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey =
                    new SymmetricSecurityKey(keyBytes),

                RoleClaimType = "role",
                NameClaimType = "sub"
            };

        // ==========================================
        // VALIDAR JWT CONTRA AUTHDB
        // ==========================================

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                // Obtener el identificador del JWT
                string? usuarioId = context.Principal?
                    .FindFirst("sub")?.Value;

                if (string.IsNullOrWhiteSpace(usuarioId))
                {
                    context.Fail(
                        "El token no contiene un usuario válido.");

                    return;
                }

                // Obtener UserManager desde los servicios
                var userManager = context.HttpContext
                    .RequestServices
                    .GetRequiredService<UserManager<ApplicationUser>>();

                // Buscar usuario actual en AuthDB
                var usuario = await userManager
                    .FindByIdAsync(usuarioId);

                // Verificar que la cuenta exista
                if (usuario == null)
                {
                    context.Fail(
                        "El usuario del token ya no existe.");

                    return;
                }

                // Verificar que la cuenta esté habilitada
                if (!usuario.EstaHabilitado)
                {
                    context.Fail(
                        "La cuenta del usuario está deshabilitada.");

                    return;
                }

                // ==========================================
                // VALIDAR SECURITY STAMP DEL JWT
                // ==========================================

                // Verificar que el JWT tenga el sello actual
                // de Identity; un cambio de contraseña
                // invalida los tokens anteriores.
                string? selloToken = context.Principal?
                    .FindFirst("security_stamp")?.Value;

                string selloActual = await userManager
                    .GetSecurityStampAsync(usuario);

                if (string.IsNullOrWhiteSpace(selloToken) ||
                    !string.Equals(
                        selloToken,
                        selloActual,
                        StringComparison.Ordinal))
                {
                    context.Fail(
                        "La sesión ya no es válida. " +
                        "Debe iniciar sesión nuevamente.");

                    return;
                }

                // Consultar roles actuales en AuthDB
                var rolesActuales = await userManager
                    .GetRolesAsync(usuario);

                // Consultar roles incluidos en el JWT
                var rolesToken = context.Principal!
                    .FindAll("role")
                    .Select(claim => claim.Value)
                    .ToList();

                // Verificar que los roles no hayan cambiado
                bool rolesCoinciden =
                    rolesActuales.Count == rolesToken.Count &&
                    !rolesActuales.Except(
                        rolesToken,
                        StringComparer.Ordinal).Any() &&
                    !rolesToken.Except(
                        rolesActuales,
                        StringComparer.Ordinal).Any();

                if (!rolesCoinciden)
                {
                    context.Fail(
                        "Los roles del usuario cambiaron. " +
                        "Debe iniciar sesión nuevamente.");

                    return;
                }
            }
        };
    });

// ==========================================
// 3.1 GOOGLE OPENID CONNECT
// ==========================================

// Añadir Google sin reemplazar JWT como
// esquema principal de autenticación.

builder.Services.AddAuthentication()
    .AddGoogleOpenIdConnect(googleOptions =>
    {
        // Credenciales guardadas en User Secrets
        googleOptions.ClientId =
            builder.Configuration["Google:ClientId"]
            ?? throw new InvalidOperationException(
                "No se configuró Google:ClientId.");

        googleOptions.ClientSecret =
            builder.Configuration["Google:ClientSecret"]
            ?? throw new InvalidOperationException(
                "No se configuró Google:ClientSecret.");

        // Cookie temporal externa de Identity
        googleOptions.SignInScheme =
            IdentityConstants.ExternalScheme;

        // URL registrada en Google Cloud:
        // https://localhost:7168/signin-google
        googleOptions.CallbackPath = "/signin-google";
    });

// ==========================================
// 4. CONTROLADORES Y SERVICIOS
// ==========================================

builder.Services.AddControllers();

// Servicio para generar tokens JWT
builder.Services.AddScoped<JwtService>();

// Servicio SMTP actual de Auth.Api
// Se conserva hasta completar la integración.
builder.Services.AddScoped<EmailService>();

// ==========================================
// 4.1 LIMITAR SOLICITUDES DE RECUPERACIÓN
// ==========================================

builder.Services.AddRateLimiter(options =>
{
    // Responder con HTTP 429 si se supera el límite
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    // ==========================================
    // POLÍTICA 1: SOLICITAR RECUPERACIÓN
    // 3 SOLICITUDES / 15 MINUTOS POR IP
    // ==========================================

    options.AddPolicy("recuperacion", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                context.Connection.RemoteIpAddress?
                    .ToString() ?? "ip-desconocida",

            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 3,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0,
                AutoReplenishment = true
            }
        )
    );

    // ==========================================
    // POLÍTICA 2: RESTABLECER CONTRASEÑA
    // 5 SOLICITUDES / 15 MINUTOS POR IP
    // ==========================================

    options.AddPolicy("restablecer", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                context.Connection.RemoteIpAddress?
                    .ToString() ?? "ip-desconocida",

            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0,
                AutoReplenishment = true
            }
        )
    );
});

// ==========================================
// 5. COMUNICACIÓN CON USUARIOS.API
// ==========================================

builder.Services.AddHttpClient("UsuariosApi", client =>
{
    client.BaseAddress = new Uri(
        "https://localhost:7092/");

    client.Timeout = TimeSpan.FromSeconds(5);
});

// ==========================================
// 5.1 COMUNICACIÓN CON NOTIFICACIONES.API
// ==========================================

// Nuevo cliente HTTP para enviar solicitudes
// desde Auth.Api hacia Notificaciones.Api.

builder.Services.AddHttpClient("NotificacionesApi", client =>
{
    client.BaseAddress = new Uri(
        "https://localhost:7271/");

    client.Timeout = TimeSpan.FromSeconds(5);
});

// ==========================================
// 6. OPENAPI
// ==========================================

builder.Services.AddOpenApi();

var app = builder.Build();

// ==========================================
// 7. MIDDLEWARE
// ==========================================

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Permitir servir archivos HTML, CSS y JavaScript desde wwwroot
app.UseStaticFiles();

// Identificar el endpoint solicitado
app.UseRouting();

// Aplicar políticas de limitación
app.UseRateLimiter();

// Mantener autenticación y autorización
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// ==========================================
// 8. ADMINISTRADOR INICIAL
// ==========================================

// Crear roles y administrador inicial
// Solo durante la configuración de desarrollo
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    await IdentitySeeder.InicializarAsync(
        scope.ServiceProvider);
}

app.Run();
