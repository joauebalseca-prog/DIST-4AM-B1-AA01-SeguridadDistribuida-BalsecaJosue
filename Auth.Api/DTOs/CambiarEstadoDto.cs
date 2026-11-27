
using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class CambiarEstadoDto
    {
        [Required(ErrorMessage = "El identificador del usuario es obligatorio.")]
        public string UsuarioId { get; set; } = string.Empty;

        [Required(ErrorMessage = "El estado es obligatorio.")]
        public bool? EstaHabilitado { get; set; }
    }
}
