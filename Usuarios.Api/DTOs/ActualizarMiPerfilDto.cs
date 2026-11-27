
using System.ComponentModel.DataAnnotations;

namespace Usuarios.Api.DTOs
{
    public class ActualizarMiPerfilDto
    {
        [Required(ErrorMessage =
            "El nombre completo es obligatorio.")]
        [StringLength(100, MinimumLength = 2,
            ErrorMessage =
            "El nombre debe tener entre 2 y 100 caracteres.")]
        public string NombreCompleto { get; set; }
            = string.Empty;
    }
}
