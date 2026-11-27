
using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.Models
{
    public class EnvioCorreo
    {
        [Key]
        public int IdEnvio { get; set; }

        [Required]
        [EmailAddress]
        [MaxLength(256)]
        public string Destinatario { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string TipoCorreo { get; set; } = string.Empty;

        [Required]
        [MaxLength(30)]
        public string Estado { get; set; } = "Pendiente";

        public DateTime FechaEnvio { get; set; } = DateTime.UtcNow;

        [MaxLength(500)]
        public string? MensajeError { get; set; }
    }
}
