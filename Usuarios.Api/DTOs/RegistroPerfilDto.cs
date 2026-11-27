
using System.ComponentModel.DataAnnotations;

namespace Usuarios.Api.DTOs
{
    public class RegistroPerfilDto
    {
        [Required]
        public string UsuarioId { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string NombreCompleto { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(256)]
        public string Correo { get; set; } = string.Empty;
    }
}
