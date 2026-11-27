
using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class RestablecerPasswordDto
    {
        [Required(ErrorMessage = "El correo es obligatorio.")]
        [EmailAddress(ErrorMessage = "El correo no es válido.")]
        public string Correo { get; set; } = string.Empty;

        [Required(ErrorMessage = "El token es obligatorio.")]
        public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "La nueva contraseña es obligatoria.")]
        public string NuevaPassword { get; set; } = string.Empty;
    }
}
