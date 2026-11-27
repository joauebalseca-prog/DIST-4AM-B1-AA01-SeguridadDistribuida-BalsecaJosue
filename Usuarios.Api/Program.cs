
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Net;
using System.Net.Http.Headers;
using Usuarios.Api.Data;

var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. BASE DE DATOS USUARIOSDB
// ==========================================

builder.Services.AddDbContext<UsuariosDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

// ==========================================
// 2. CONFIGURACIÓN JWT
// ==========================================

// Utilizar los mismos valores JWT de Auth.Api.
// Las claves están almacenadas en User Secrets.

string jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "No se configuró Jwt:Key.");

string jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "No se configuró Jwt:Issuer.");

string jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "No se configuró Jwt:Audience.");

// Convertir la clave Base64 a bytes.
byte[] keyBytes = Convert.FromBase64String(jwtKey);

// Comprobar longitud mínima de la clave.
if (keyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "La clave JWT debe tener al menos 32 bytes.");
}

// ==========================================
// 3. AUTENTICACIÓN JWT BEARER
// ==========================================

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Mantener los nombres originales de los claims.
        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                // Validar el emisor del JWT.
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,

                // Validar el destinatario del JWT.
                ValidateAudience = true,
                ValidAudience = jwtAudience,

                // Rechazar tokens vencidos.
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,

                // Validar la firma digital.
                ValidateIssuerSigningKey = true,
                IssuerSigningKey =
                    new SymmetricSecurityKey(keyBytes),

                // Claims utilizados por Auth.Api.
                RoleClaimType = "role",
                NameClaimType = "sub"
            };

        // ==========================================
        // 3.1 VALIDACIÓN ADICIONAL CON AUTH.API
        // ==========================================

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                // La firma y la vigencia del JWT ya
                // fueron comprobadas por JwtBearer.

                // Obtener la cabecera Authorization.
                string autorizacion = context.HttpContext
                    .Request.Headers.Authorization.ToString();

                // Verificar que contiene un Bearer Token.
                if (!autorizacion.StartsWith(
                    "Bearer ",
                    StringComparison.OrdinalIgnoreCase))
                {
                    context.Fail(
                        "No se recibió un token Bearer válido.");

                    return;
                }

                // Recuperar el JWT original.
                string token = autorizacion
                    .Substring("Bearer ".Length)
                    .Trim();

                if (string.IsNullOrWhiteSpace(token))
                {
                    context.Fail("El token está vacío.");
                    return;
                }

                try
                {
                    // ==========================================
                    // OBTENER CLIENTE HTTP DE AUTH.API
                    // ==========================================

                    var fabrica = context.HttpContext
                        .RequestServices
                        .GetRequiredService<IHttpClientFactory>();

                    var cliente =
                        fabrica.CreateClient("AuthApi");

                    // ==========================================
                    // PREPARAR SOLICITUD DE VALIDACIÓN
                    // ==========================================

                    using var solicitud =
                        new HttpRequestMessage(
                            HttpMethod.Get,
                            "api/auth/mi-informacion");

                    // Enviar el JWT recibido para que
                    // Auth.Api compruebe su estado actual.
                    solicitud.Headers.Authorization =
                        new AuthenticationHeaderValue(
                            "Bearer",
                            token);

                    // ==========================================
                    // CONSULTAR AUTH.API
                    // ==========================================

                    using var respuesta =
                        await cliente.SendAsync(
                            solicitud,
                            HttpCompletionOption.ResponseHeadersRead,
                            context.HttpContext.RequestAborted
                        );

                    // Auth.Api comprueba:
                    //
                    // 1. Firma y caducidad del JWT.
                    // 2. Que el usuario exista.
                    // 3. Que la cuenta esté habilitada.
                    // 4. Que el Security Stamp coincida.
                    // 5. Que los roles no hayan cambiado.

                    if (respuesta.StatusCode != HttpStatusCode.OK)
                    {
                        // Si Auth.Api rechaza el JWT,
                        // Usuarios.Api también lo rechaza.
                        context.Fail(
                            "Auth.Api no autorizó este token.");

                        return;
                    }

                    // ==========================================
                    // TOKEN AUTORIZADO
                    // ==========================================

                    // Auth.Api respondió 200 OK.
                    // Permitir que continúe la solicitud.
                }
                catch (HttpRequestException)
                {
                    // Auth.Api no está disponible
                    // o ocurrió un fallo de conexión.

                    // Rechazar por seguridad.
                    context.Fail(
                        "No fue posible comprobar el token " +
                        "con Auth.Api.");
                }
                catch (OperationCanceledException)
                {
                    // Se canceló la solicitud o
                    // se agotó el tiempo de espera.

                    // No permitir acceso sin validación.
                    context.Fail(
                        "La validación del token " +
                        "no pudo completarse.");
                }
            }
        };
    });

// ==========================================
// 4. AUTORIZACIÓN
// ==========================================

builder.Services.AddAuthorization();

// ==========================================
// 4.1 COMUNICACIÓN CON AUTH.API
// ==========================================

// Permite que Usuarios.Api consulte a Auth.Api
// sin acceder directamente a AuthDB.

builder.Services.AddHttpClient("AuthApi", client =>
{
    client.BaseAddress = new Uri(
        "https://localhost:7168/");

    client.Timeout = TimeSpan.FromSeconds(5);
});

// ==========================================
// 5. CONTROLADORES
// ==========================================

builder.Services.AddControllers();

// ==========================================
// 6. OPENAPI
// ==========================================

builder.Services.AddOpenApi();

// ==========================================
// 7. CONSTRUIR APLICACIÓN
// ==========================================

var app = builder.Build();

// ==========================================
// 8. MIDDLEWARE
// ==========================================

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Forzar HTTPS.
app.UseHttpsRedirection();

// Autenticar mediante JWT.
app.UseAuthentication();

// Comprobar permisos de acceso.
app.UseAuthorization();

// Habilitar controladores.
app.MapControllers();

// ==========================================
// 9. EJECUTAR APLICACIÓN
// ==========================================

app.Run();
