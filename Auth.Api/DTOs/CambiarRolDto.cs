
using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class CambiarRolDto
    {
        [Required(ErrorMessage = "El identificador es obligatorio.")]
        public string UsuarioId { get; set; } = string.Empty;

        [Required(ErrorMessage = "El rol es obligatorio.")]
        public string NuevoRol { get; set; } = string.Empty;
    }
}
