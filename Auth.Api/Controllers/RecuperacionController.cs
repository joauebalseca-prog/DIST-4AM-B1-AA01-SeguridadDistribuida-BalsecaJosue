
using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using System.Net.Http.Json;
using System.Text;

namespace Auth.Api.Controllers
{
    [Route("api/recuperacion")]
    [ApiController]
    public class RecuperacionController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<RecuperacionController> _logger;

        public RecuperacionController(
            UserManager<ApplicationUser> userManager,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<RecuperacionController> logger)
        {
            _userManager = userManager;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
        }

        // ==========================================
        // 1. SOLICITAR RECUPERACIÓN DE CONTRASEÑA
        // POST: api/recuperacion/solicitar
        // ==========================================

        [AllowAnonymous]
        [HttpPost("solicitar")]
        [EnableRateLimiting("recuperacion")]
        public async Task<IActionResult> SolicitarRecuperacion(
            [FromBody] SolicitarRecuperacionDto dto)
        {
            // Respuesta genérica para evitar revelar
            // si el correo está registrado.
            const string mensajeGeneral =
                "Si el correo está registrado y permite " +
                "recuperación, recibirás las instrucciones.";

            string correo = dto.Correo.Trim();

            // Buscar usuario mediante Identity.
            var usuario = await _userManager
                .FindByEmailAsync(correo);

            // No permitir recuperación para cuentas
            // inexistentes o deshabilitadas.
            if (usuario == null || !usuario.EstaHabilitado)
            {
                return Ok(new
                {
                    mensaje = mensajeGeneral
                });
            }

            // Las cuentas creadas solamente con Google
            // no tienen contraseña local que recuperar.
            if (!await _userManager.HasPasswordAsync(usuario))
            {
                return Ok(new
                {
                    mensaje = mensajeGeneral
                });
            }

            try
            {
                // ==========================================
                // 1.1 GENERAR TOKEN DE RECUPERACIÓN
                // ==========================================

                string token = await _userManager
                    .GeneratePasswordResetTokenAsync(usuario);

                string tokenCodificado =
                    WebEncoders.Base64UrlEncode(
                        Encoding.UTF8.GetBytes(token));

                // ==========================================
                // 1.2 PREPARAR CORREO CON ENLACE
                // ==========================================

                string asunto =
                    "Recuperación de contraseña - AA01";

                // Crear enlace para la página HTML de Auth.Api.
                // Funciona en el equipo donde se ejecuta localhost:7168.
                string enlaceRecuperacion =
                    "https://localhost:7168/restablecer.html" +
                    "?correo=" + Uri.EscapeDataString(correo) +
                    "&token=" + Uri.EscapeDataString(tokenCodificado);

                // Enviar enlace en vez de exigir copiar el token.
                string mensaje =
                    "Hola,\n\n" +
                    "Recibimos una solicitud para restablecer " +
                    "la contraseña de tu cuenta.\n\n" +
                    "Para crear una nueva contraseña, abre el siguiente enlace:\n\n" +
                    enlaceRecuperacion +
                    "\n\n" +
                    "Este enlace es válido durante 15 minutos.\n\n" +
                    "Si no solicitaste este cambio, " +
                    "puedes ignorar este correo.\n\n" +
                    "AA01 - SeguridadDistribuida";

                // ==========================================
                // 1.3 OBTENER CLAVE INTERNA
                // ==========================================

                string? claveInterna =
                    _configuration["SeguridadInterna:ApiKey"];

                if (string.IsNullOrWhiteSpace(claveInterna))
                {
                    _logger.LogError(
                        "No se configuró la clave interna " +
                        "para Notificaciones.Api.");

                    return Ok(new
                    {
                        mensaje = mensajeGeneral
                    });
                }

                // ==========================================
                // 1.4 PREPARAR SOLICITUD HTTP
                // ==========================================

                var cliente = _httpClientFactory
                    .CreateClient("NotificacionesApi");

                var contenido = new
                {
                    destinatario = correo,
                    tipoCorreo = "Recuperacion",
                    asunto = asunto,
                    mensaje = mensaje
                };

                using var solicitudHttp =
                    new HttpRequestMessage(
                        HttpMethod.Post,
                        "api/notificaciones/enviar");

                solicitudHttp.Headers.Add(
                    "X-Service-Key",
                    claveInterna);

                solicitudHttp.Content =
                    JsonContent.Create(contenido);

                // ==========================================
                // 1.5 LLAMAR A NOTIFICACIONES.API
                // ==========================================

                using var respuesta =
                    await cliente.SendAsync(solicitudHttp);

                if (!respuesta.IsSuccessStatusCode)
                {
                    // No registrar el token ni el contenido
                    // del mensaje en los logs.
                    _logger.LogWarning(
                        "Notificaciones.Api rechazó el envío. " +
                        "Código HTTP: {Codigo}",
                        (int)respuesta.StatusCode);
                }
            }
            catch (HttpRequestException ex)
            {
                // Error de conexión con Notificaciones.Api.
                _logger.LogError(
                    ex,
                    "No fue posible conectar con " +
                    "Notificaciones.Api.");
            }
            catch (OperationCanceledException ex)
            {
                // Tiempo de espera agotado.
                _logger.LogWarning(
                    ex,
                    "La solicitud a Notificaciones.Api " +
                    "excedió el tiempo de espera.");
            }
            catch (Exception ex)
            {
                // No mostrar errores internos ni tokens
                // al usuario.
                _logger.LogError(
                    ex,
                    "No se pudo completar la solicitud " +
                    "de recuperación.");
            }

            return Ok(new
            {
                mensaje = mensajeGeneral
            });
        }

        // ==========================================
        // 2. RESTABLECER CONTRASEÑA CON TOKEN
        // POST: api/recuperacion/restablecer
        // ==========================================

        [AllowAnonymous]
        [HttpPost("restablecer")]
        [EnableRateLimiting("restablecer")]
        public async Task<IActionResult> RestablecerPassword(
            [FromBody] RestablecerPasswordDto dto)
        {
            const string mensajeError =
                "No se pudo restablecer la contraseña. " +
                "Verifica el token y los requisitos de seguridad.";

            // Buscar cuenta en Identity.
            var usuario = await _userManager
                .FindByEmailAsync(dto.Correo.Trim());

            // Verificar que la cuenta exista
            // y esté habilitada.
            if (usuario == null ||
                !usuario.EstaHabilitado)
            {
                return BadRequest(new
                {
                    mensaje = mensajeError
                });
            }

            // No permitir restablecimiento para cuentas
            // que utilizan exclusivamente Google.
            if (!await _userManager.HasPasswordAsync(usuario))
            {
                return BadRequest(new
                {
                    mensaje = mensajeError
                });
            }

            // ==========================================
            // DECODIFICAR TOKEN RECIBIDO
            // ==========================================

            string token;

            try
            {
                byte[] tokenBytes =
                    WebEncoders.Base64UrlDecode(
                        dto.Token.Trim());

                token = Encoding.UTF8.GetString(
                    tokenBytes);
            }
            catch (FormatException)
            {
                return BadRequest(new
                {
                    mensaje = mensajeError
                });
            }
            catch (ArgumentException)
            {
                return BadRequest(new
                {
                    mensaje = mensajeError
                });
            }

            // ==========================================
            // VALIDAR TOKEN Y CAMBIAR CONTRASEÑA
            // ==========================================

            var resultado = await _userManager
                .ResetPasswordAsync(
                    usuario,
                    token,
                    dto.NuevaPassword);

            // Token inválido, vencido o contraseña
            // que no cumple las reglas de Identity.
            if (!resultado.Succeeded)
            {
                return BadRequest(new
                {
                    mensaje = mensajeError
                });
            }

            // ==========================================
            // CONTRASEÑA RESTABLECIDA
            // ==========================================

            return Ok(new
            {
                mensaje =
                    "Contraseña restablecida correctamente."
            });
        }
    }
}
