using Auth.Api.DTOs;
using Auth.Api.Models;
using Auth.Api.Services;
using Google.Apis.Auth.AspNetCore3;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;

namespace Auth.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly JwtService _jwtService;
        private readonly ILogger<AuthController> _logger;
        private const string RegistroGooglePendiente = "RegistroGooglePendiente";
        private const string RegistroLocalPendiente = "RegistroLocalPendiente";

        public AuthController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            SignInManager<ApplicationUser> signInManager,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            JwtService jwtService,
            ILogger<AuthController> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _signInManager = signInManager;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _jwtService = jwtService;
            _logger = logger;
        }

        // ==========================================
        // 1. REGISTRO DISTRIBUIDO DE USUARIOS
        // POST: api/auth/registro
        // ==========================================

        [HttpPost("registro")]
        public async Task<IActionResult> Registro(
            [FromBody] RegistroUsuarioDto dto)
        {
            string correo = dto.Correo.Trim();
            string nombre = dto.NombreCompleto.Trim();

            if (string.IsNullOrWhiteSpace(nombre))
            {
                return BadRequest(new
                {
                    mensaje = "El nombre es obligatorio."
                });
            }

            // Comprobar configuración ANTES de crear una cuenta en AuthDB.
            string? apiKey = _configuration["SeguridadInterna:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return StatusCode(503, new
                {
                    mensaje = "Servicio de registro no disponible."
                });
            }

            // Preparar el rol antes de crear un usuario.
            if (!await _roleManager.RoleExistsAsync("Cliente"))
            {
                var crearRol = await _roleManager.CreateAsync(
                    new IdentityRole("Cliente"));

                if (!crearRol.Succeeded &&
                    !await _roleManager.RoleExistsAsync("Cliente"))
                {
                    return StatusCode(500, new
                    {
                        mensaje = "No se pudo configurar el rol."
                    });
                }
            }

            // Si existe un registro local que quedó pendiente por una caída
            // de Usuarios.Api, permitimos reintentar solo con su contraseña
            // correcta y con un marcador específico de registro pendiente.
            // No se reintentan cuentas deshabilitadas sin ese marcador.
            var usuario = await _userManager.FindByEmailAsync(correo);

            if (usuario != null)
            {
                if (usuario.EstaHabilitado ||
                    await _userManager.IsLockedOutAsync(usuario))
                {
                    return Conflict(new
                    {
                        mensaje = "No se pudo completar el registro con ese correo."
                    });
                }

                var claims = await _userManager.GetClaimsAsync(usuario);
                bool esRegistroLocalPendiente = claims.Any(c =>
                    c.Type == RegistroLocalPendiente && c.Value == "true");

                if (!esRegistroLocalPendiente)
                {
                    return Conflict(new
                    {
                        mensaje = "No se pudo completar el registro con ese correo."
                    });
                }

                // Se verifica la contraseña del usuario existente.
                // Los fallos cuentan para el bloqueo de intentos.
                var validacion = await _signInManager.CheckPasswordSignInAsync(
                    usuario, dto.Password, lockoutOnFailure: true);

                if (!validacion.Succeeded)
                {
                    return Conflict(new
                    {
                        mensaje = "No se pudo completar el registro con ese correo."
                    });
                }

                // Conservar los datos originales del registro pendiente.
                correo = usuario.Email ?? correo;
                nombre = usuario.NombreCompleto ?? nombre;
            }
            else
            {
                // Una cuenta local nueva inicia deshabilitada.
                usuario = new ApplicationUser
                {
                    UserName = correo,
                    Email = correo,
                    NombreCompleto = nombre,
                    EstaHabilitado = false,
                    FechaRegistro = DateTime.UtcNow
                };

                var resultado = await _userManager.CreateAsync(
                    usuario, dto.Password);

                if (!resultado.Succeeded)
                {
                    return BadRequest(new
                    {
                        mensaje = "No se pudo crear la cuenta.",
                        errores = resultado.Errors.Select(e => e.Description)
                    });
                }

                // Dejar una marca persistente para recuperar el registro
                // si Usuarios.Api falla o se agota el tiempo de espera.
                var marcarPendiente = await _userManager.AddClaimAsync(
                    usuario, new Claim(RegistroLocalPendiente, "true"));

                if (!marcarPendiente.Succeeded)
                {
                    // Aún no se creó perfil, así que esta compensación es segura.
                    var eliminacion = await _userManager.DeleteAsync(usuario);
                    if (!eliminacion.Succeeded)
                    {
                        _logger.LogError(
                            "No fue posible eliminar la cuenta local sin marcador pendiente: {UsuarioId}",
                            usuario.Id);
                    }

                    return StatusCode(503, new
                    {
                        mensaje = "No se pudo preparar el registro."
                    });
                }
            }

            // No conceder acceso de registro a una cuenta con otros roles.
            var roles = await _userManager.GetRolesAsync(usuario);
            if (roles.Any(r => !string.Equals(
                    r, "Cliente", StringComparison.OrdinalIgnoreCase)))
            {
                return Conflict(new
                {
                    mensaje = "No se pudo completar el registro con ese correo."
                });
            }

            if (!roles.Contains("Cliente", StringComparer.OrdinalIgnoreCase))
            {
                var asignacion = await _userManager.AddToRoleAsync(
                    usuario, "Cliente");

                if (!asignacion.Succeeded)
                {
                    // Sigue deshabilitado y marcado como pendiente.
                    return StatusCode(503, new
                    {
                        mensaje = "No se pudo asignar el rol."
                    });
                }
            }

            try
            {
                // No se guardan cabeceras compartidas en el HttpClient.
                var cliente = _httpClientFactory.CreateClient("UsuariosApi");
                using var solicitud = new HttpRequestMessage(
                    HttpMethod.Post, "api/perfiles")
                {
                    Content = JsonContent.Create(new
                    {
                        UsuarioId = usuario.Id,
                        NombreCompleto = nombre,
                        Correo = correo
                    })
                };
                solicitud.Headers.Add("X-Service-Key", apiKey);

                using var respuesta = await cliente.SendAsync(solicitud);

                // No aceptar cualquier 409 como éxito: podría tratarse
                // de un correo que pertenece a un perfil diferente.
                // Para reconciliar un 409 legítimo se requeriría un
                // endpoint de consulta interna que valide el UsuarioId.
                if (respuesta.StatusCode != HttpStatusCode.Created)
                {
                    return StatusCode(503, new
                    {
                        mensaje = "No se pudo completar el registro del perfil."
                    });
                }

                // Primero quitar la marca; si la activación falla,
                // intentamos restaurarla para permitir otro reintento.
                var quitarPendiente = await _userManager.RemoveClaimAsync(
                    usuario, new Claim(RegistroLocalPendiente, "true"));

                if (!quitarPendiente.Succeeded)
                {
                    return StatusCode(503, new
                    {
                        mensaje = "La cuenta quedó pendiente de activación."
                    });
                }

                usuario.EstaHabilitado = true;
                var actualizacion = await _userManager.UpdateAsync(usuario);

                if (!actualizacion.Succeeded)
                {
                    usuario.EstaHabilitado = false;
                    var restauracion = await _userManager.AddClaimAsync(
                        usuario, new Claim(RegistroLocalPendiente, "true"));

                    if (!restauracion.Succeeded)
                    {
                        _logger.LogError(
                            "No se pudo restaurar el marcador del registro local: {UsuarioId}",
                            usuario.Id);
                    }

                    return StatusCode(500, new
                    {
                        mensaje = "La cuenta quedó pendiente de activación."
                    });
                }

                // El correo de bienvenida es opcional: no revierte
                // una cuenta ya registrada y habilitada.
                await EnviarCorreoBienvenidaAsync(correo, nombre);

                return StatusCode(201, new
                {
                    mensaje = "Usuario registrado correctamente.",
                    usuarioId = usuario.Id,
                    rol = "Cliente"
                });
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogWarning(ex,
                    "Tiempo de espera agotado al crear el perfil local: {UsuarioId}",
                    usuario.Id);

                return StatusCode(503, new
                {
                    mensaje = "El servicio de perfiles tardó demasiado en responder."
                });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex,
                    "Usuarios.Api no está disponible al registrar: {UsuarioId}",
                    usuario.Id);

                return StatusCode(503, new
                {
                    mensaje = "El servicio de perfiles no está disponible."
                });
            }
        }

        // ==========================================
        // 1.1 CORREO DE BIENVENIDA DISTRIBUIDO
        // NO bloquea el registro si Notificaciones.Api falla.
        // ==========================================

        private async Task EnviarCorreoBienvenidaAsync(
            string correo, string nombre)
        {
            try
            {
                string? apiKey =
                    _configuration["SeguridadInterna:ApiKey"];

                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    _logger.LogWarning(
                        "No se pudo solicitar el correo de bienvenida: " +
                        "falta la clave interna.");
                    return;
                }

                var cliente = _httpClientFactory
                    .CreateClient("NotificacionesApi");

                using var solicitud = new HttpRequestMessage(
                    HttpMethod.Post,
                    "api/notificaciones/enviar")
                {
                    Content = JsonContent.Create(new
                    {
                        destinatario = correo,
                        tipoCorreo = "Bienvenida",
                        asunto = "Bienvenido a AA01 - SeguridadDistribuida",
                        mensaje =
                            $"Hola {nombre},\n\n" +
                            "Tu cuenta se registró correctamente. " +
                            "Ya puedes iniciar sesión.\n\n" +
                            "AA01 - SeguridadDistribuida"
                    })
                };

                solicitud.Headers.Add("X-Service-Key", apiKey);

                using var respuesta =
                    await cliente.SendAsync(solicitud);

                if (!respuesta.IsSuccessStatusCode)
                {
                    // No registrar el contenido del mensaje ni credenciales.
                    _logger.LogWarning(
                        "Notificaciones.Api no pudo enviar la bienvenida. " +
                        "Código HTTP: {Codigo}",
                        (int)respuesta.StatusCode);
                }
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Se agotó el tiempo de espera de Notificaciones.Api " +
                    "al solicitar la bienvenida.");
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Notificaciones.Api no está disponible " +
                    "para enviar la bienvenida.");
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "No se pudo solicitar el correo de bienvenida.");
            }
        }

        // ==========================================
        // 2. INICIO DE SESIÓN CON JWT
        // POST: api/auth/login
        // ==========================================

        [HttpPost("login")]
        public async Task<IActionResult> Login(
            [FromBody] LoginDto dto)
        {
            string correo = dto.Correo.Trim();

            // Buscar usuario
            var usuario =
                await _userManager.FindByEmailAsync(correo);

            if (usuario == null)
            {
                return Unauthorized(new
                {
                    mensaje = "Credenciales incorrectas."
                });
            }

            // Comprobar que la cuenta esté habilitada
            if (!usuario.EstaHabilitado)
            {
                return Unauthorized(new
                {
                    mensaje = "No se pudo iniciar sesión."
                });
            }

            // Validar contraseña y controlar intentos fallidos
            var resultado =
                await _signInManager.CheckPasswordSignInAsync(
                    usuario,
                    dto.Password,
                    lockoutOnFailure: true
                );

            if (!resultado.Succeeded)
            {
                return Unauthorized(new
                {
                    mensaje =
                        "Credenciales incorrectas o cuenta bloqueada."
                });
            }

            // Generar token JWT firmado
            string token =
                await _jwtService.GenerarTokenAsync(usuario);

            int minutos = int.Parse(
                _configuration["Jwt:ExpirationMinutes"] ?? "60");

            return Ok(new
            {
                mensaje = "Inicio de sesión correcto.",
                token,
                tipoToken = "Bearer",
                expiresIn = minutos * 60
            });
        }

        // ==========================================
        // 3. GOOGLE OPENID CONNECT
        // GET: api/auth/google
        // ==========================================

        [AllowAnonymous]
        [HttpGet("google")]
        public IActionResult IniciarSesionGoogle()
        {
            // URL de retorno después de Google
            string urlRetorno =
                Url.Content("~/api/auth/google/callback");

            // Configurar autenticación externa
            var propiedades = _signInManager
                .ConfigureExternalAuthenticationProperties(
                    GoogleOpenIdConnectDefaults.AuthenticationScheme,
                    urlRetorno
                );

            // Redirigir al usuario hacia Google
            return Challenge(
                propiedades,
                GoogleOpenIdConnectDefaults.AuthenticationScheme
            );
        }

        // ==========================================
        // 3.1. RESPUESTA DE GOOGLE
        // GET: api/auth/google/callback
        // ==========================================

        [AllowAnonymous]
        [HttpGet("google/callback")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GoogleCallback()
        {
            // Identity recupera la identidad externa desde su cookie temporal.
            var info = await _signInManager.GetExternalLoginInfoAsync();

            if (info == null ||
                info.LoginProvider != GoogleOpenIdConnectDefaults.AuthenticationScheme)
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                return Unauthorized(new
                {
                    mensaje = "No se pudo validar la autenticación de Google."
                });
            }

            try
            {
                // Buscar mediante el ID único de Google, NUNCA por correo.
                var usuario = await _userManager.FindByLoginAsync(
                    info.LoginProvider, info.ProviderKey);

                if (usuario == null)
                {
                    // Solo para cuentas nuevas: comprobar correo verificado.
                    // Google OIDC proporciona 'email_verified' en sus claims.
                    string? correo = info.Principal.FindFirstValue(
                        ClaimTypes.Email) ?? info.Principal.FindFirstValue("email");

                    string? verificado = info.Principal
                        .FindFirst("email_verified")?.Value;

                    if (string.IsNullOrWhiteSpace(correo) ||
                        !string.Equals(verificado, "true",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return BadRequest(new
                        {
                            mensaje = "Google no proporcionó un correo verificado. " +
                                      "No se puede crear la cuenta."
                        });
                    }

                    correo = correo.Trim();

                    // No vincular automáticamente una cuenta local preexistente.
                    if (await _userManager.FindByEmailAsync(correo) != null)
                    {
                        return Conflict(new
                        {
                            mensaje = "Ya existe una cuenta con ese correo. " +
                                      "Inicia sesión con tu método actual; " +
                                      "la vinculación requiere un proceso separado."
                        });
                    }

                    if (!await _roleManager.RoleExistsAsync("Cliente") ||
                        string.IsNullOrWhiteSpace(
                            _configuration["SeguridadInterna:ApiKey"]))
                    {
                        return StatusCode(503, new
                        {
                            mensaje = "El registro de Google no está disponible."
                        });
                    }

                    string nombre = info.Principal.FindFirstValue(
                        ClaimTypes.Name) ?? correo.Split('@')[0];

                    if (string.IsNullOrWhiteSpace(nombre))
                    {
                        nombre = correo.Split('@')[0];
                    }

                    // Cuenta inicialmente deshabilitada hasta confirmar el
                    // perfil en Usuarios.Api. No se genera contraseña local.
                    usuario = new ApplicationUser
                    {
                        UserName = correo,
                        Email = correo,
                        EmailConfirmed = true,
                        NombreCompleto = nombre.Trim(),
                        EstaHabilitado = false,
                        FechaRegistro = DateTime.UtcNow
                    };

                    var creado = await _userManager.CreateAsync(usuario);
                    if (!creado.Succeeded)
                    {
                        return Conflict(new
                        {
                            mensaje = "No se pudo crear la cuenta de Google."
                        });
                    }

                    var vinculado = await _userManager.AddLoginAsync(usuario, info);
                    if (!vinculado.Succeeded)
                    {
                        await _userManager.DeleteAsync(usuario);
                        return Conflict(new
                        {
                            mensaje = "No se pudo vincular la identidad de Google."
                        });
                    }

                    var rol = await _userManager.AddToRoleAsync(usuario, "Cliente");
                    if (!rol.Succeeded)
                    {
                        await _userManager.DeleteAsync(usuario);
                        return StatusCode(503, new
                        {
                            mensaje = "No se pudo asignar el rol Cliente."
                        });
                    }

                    // Marcador persistente: permite reintentar el registro si
                    // Usuarios.Api no responde, sin reactivar cuentas que un
                    // administrador haya deshabilitado posteriormente.
                    var pendiente = await _userManager.AddClaimAsync(usuario,
                        new Claim(RegistroGooglePendiente, "true"));

                    if (!pendiente.Succeeded)
                    {
                        await _userManager.DeleteAsync(usuario);
                        return StatusCode(503, new
                        {
                            mensaje = "No se pudo preparar el registro con Google."
                        });
                    }
                }

                // No omitir el bloqueo de cuentas al utilizar Google.
                if (await _userManager.IsLockedOutAsync(usuario))
                {
                    return Unauthorized(new
                    {
                        mensaje = "La cuenta está bloqueada."
                    });
                }

                if (!usuario.EstaHabilitado)
                {
                    var claims = await _userManager.GetClaimsAsync(usuario);
                    bool registroPendiente = claims.Any(c =>
                        c.Type == RegistroGooglePendiente && c.Value == "true");

                    // Una cuenta que deshabilitó el administrador no tiene
                    // el marcador de registro pendiente.
                    if (!registroPendiente)
                    {
                        return Unauthorized(new
                        {
                            mensaje = "La cuenta está deshabilitada."
                        });
                    }

                    // Reintento seguro si la creación del perfil falló.
                    if (!await CompletarPerfilGoogleAsync(usuario))
                    {
                        return StatusCode(503, new
                        {
                            mensaje = "Registro pendiente: no se pudo confirmar " +
                                      "el perfil. Vuelve a intentarlo."
                        });
                    }
                }

                // JWT propio de Auth.Api, con rol actual de Identity.
                string token = await _jwtService.GenerarTokenAsync(usuario);

                int minutos = int.Parse(
                    _configuration["Jwt:ExpirationMinutes"] ?? "60");

                return Ok(new
                {
                    mensaje = "Inicio de sesión con Google correcto.",
                    token,
                    tipoToken = "Bearer",
                    expiresIn = minutos * 60
                });
            }
            finally
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            }
        }

        // ==========================================
        // 3.2. CONFIRMAR PERFIL DISTRIBUIDO DE GOOGLE
        // ==========================================

        private async Task<bool> CompletarPerfilGoogleAsync(
            ApplicationUser usuario)
        {
            string? apiKey = _configuration["SeguridadInterna:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return false;
            }

            try
            {
                var cliente = _httpClientFactory.CreateClient("UsuariosApi");
                using var solicitud = new HttpRequestMessage(
                    HttpMethod.Post, "api/perfiles")
                {
                    Content = JsonContent.Create(new
                    {
                        UsuarioId = usuario.Id,
                        NombreCompleto = usuario.NombreCompleto,
                        Correo = usuario.Email
                    })
                };

                solicitud.Headers.Add("X-Service-Key", apiKey);
                using var respuesta = await cliente.SendAsync(solicitud);

                // 201: creado; 409: ya existe para este UsuarioId
                // (útil tras una respuesta perdida y un reintento).
                if (respuesta.StatusCode != HttpStatusCode.Created &&
                    respuesta.StatusCode != HttpStatusCode.Conflict)
                {
                    return false;
                }
            }
            catch (HttpRequestException)
            {
                return false;
            }
            catch (OperationCanceledException)
            {
                return false;
            }

            // Quitar la marca antes de habilitar para no reactivar
            // posteriormente una cuenta deshabilitada por administración.
            var quitarPendiente = await _userManager.RemoveClaimAsync(
                usuario, new Claim(RegistroGooglePendiente, "true"));

            if (!quitarPendiente.Succeeded)
            {
                return false;
            }

            usuario.EstaHabilitado = true;
            var activado = await _userManager.UpdateAsync(usuario);

            if (!activado.Succeeded)
            {
                usuario.EstaHabilitado = false;
                // Restauración compensatoria en un fallo de activación.
                await _userManager.AddClaimAsync(usuario,
                    new Claim(RegistroGooglePendiente, "true"));
                return false;
            }

            // Se ejecuta solo al completar el registro pendiente de Google,
            // nunca en los inicios de sesión posteriores.
            if (!string.IsNullOrWhiteSpace(usuario.Email))
            {
                await EnviarCorreoBienvenidaAsync(
                    usuario.Email, usuario.NombreCompleto ?? "usuario");
            }

            return true;
        }

        // ==========================================
        // 4. INFORMACIÓN DEL USUARIO
        // GET: api/auth/mi-informacion
        // REQUIERE JWT VÁLIDO
        // ==========================================

        [Authorize]
        [HttpGet("mi-informacion")]
        public IActionResult MiInformacion()
        {
            string? usuarioId =
                User.FindFirstValue("sub");

            string? correo =
                User.FindFirstValue("email");

            var roles = User.FindAll("role")
                .Select(r => r.Value)
                .ToList();

            return Ok(new
            {
                mensaje = "Acceso autorizado mediante JWT.",
                usuarioId,
                correo,
                roles
            });
        }

        // ==========================================
        // 5. PRUEBA DE ADMINISTRADOR
        // GET: api/auth/admin/prueba
        // SOLO ROL ADMINISTRADOR
        // ==========================================

        [Authorize(Roles = "Administrador")]
        [HttpGet("admin/prueba")]
        public IActionResult PruebaAdministrador()
        {
            return Ok(new
            {
                mensaje =
                    "Acceso autorizado para Administrador."
            });
        }
    }
}
