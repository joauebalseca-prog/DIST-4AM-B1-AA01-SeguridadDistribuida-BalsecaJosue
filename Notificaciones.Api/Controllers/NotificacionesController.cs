
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Notificaciones.Api.Data;
using Notificaciones.Api.DTOs;
using Notificaciones.Api.Models;
using Notificaciones.Api.Services;

namespace Notificaciones.Api.Controllers
{
    [ApiController]
    [Route("api/notificaciones")]
    public class NotificacionesController : ControllerBase
    {
        private readonly NotificacionesDbContext _context;
        private readonly EmailService _emailService;
        private readonly IConfiguration _configuration;

        public NotificacionesController(
            NotificacionesDbContext context,
            EmailService emailService,
            IConfiguration configuration)
        {
            _context = context;
            _emailService = emailService;
            _configuration = configuration;
        }

        [HttpPost("enviar")]
        public async Task<IActionResult> EnviarCorreo(
            [FromBody] EnviarCorreoRequest solicitud)
        {
            // 1. Obtener clave interna configurada.
            string? claveEsperada =
                _configuration["SeguridadInterna:ApiKey"];

            if (string.IsNullOrWhiteSpace(claveEsperada))
            {
                return StatusCode(503, new
                {
                    mensaje = "Servicio interno no configurado."
                });
            }

            // 2. Verificar que la solicitud incluya
            //    la clave de comunicación entre APIs.
            if (!Request.Headers.TryGetValue(
                    "X-Service-Key", out var valoresClave))
            {
                return Unauthorized(new
                {
                    mensaje = "Solicitud no autorizada."
                });
            }

            string claveRecibida = valoresClave.ToString();

            bool claveValida =
                CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(claveRecibida),
                    Encoding.UTF8.GetBytes(claveEsperada));

            if (!claveValida)
            {
                return Unauthorized(new
                {
                    mensaje = "Solicitud no autorizada."
                });
            }

            // 3. Crear registro inicial.
            // No guardamos el cuerpo del mensaje ni tokens.
            var registro = new EnvioCorreo
            {
                Destinatario = solicitud.Destinatario,
                TipoCorreo = solicitud.TipoCorreo,
                Estado = "Pendiente",
                FechaEnvio = DateTime.UtcNow
            };

            _context.EnviosCorreo.Add(registro);
            await _context.SaveChangesAsync();

            // 4. Enviar correo mediante MailKit.
            try
            {
                await _emailService.EnviarCorreoAsync(
                    solicitud.Destinatario,
                    solicitud.Asunto,
                    solicitud.Mensaje);
            }
            catch (Exception)
            {
                // 5. Registrar el fallo.
                registro.Estado = "Error";
                registro.FechaEnvio = DateTime.UtcNow;

                // No almacenamos excepciones completas
                // para evitar registrar datos sensibles.
                registro.MensajeError =
                    "No se pudo completar el envío SMTP.";

                await _context.SaveChangesAsync();

                return StatusCode(503, new
                {
                    mensaje = "No fue posible enviar el correo.",
                    idEnvio = registro.IdEnvio
                });
            }

            // 6. Registrar el envío satisfactorio.
            registro.Estado = "Enviado";
            registro.FechaEnvio = DateTime.UtcNow;
            registro.MensajeError = null;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = "Correo aceptado por el servidor SMTP.",
                idEnvio = registro.IdEnvio,
                estado = registro.Estado
            });
        }
    }
}
