
using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.DTOs
{
    public class EnviarCorreoRequest
    {
        [Required]
        [EmailAddress]
        [MaxLength(256)]
        public string Destinatario { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string TipoCorreo { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string Asunto { get; set; } = string.Empty;

        [Required]
        [MaxLength(10000)]
        public string Mensaje { get; set; } = string.Empty;
    }
}
