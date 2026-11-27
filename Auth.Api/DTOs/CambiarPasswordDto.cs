
using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class CambiarPasswordDto
    {
        [Required(ErrorMessage =
            "La contraseña actual es obligatoria.")]
        public string PasswordActual { get; set; }
            = string.Empty;

        [Required(ErrorMessage =
            "La nueva contraseña es obligatoria.")]
        [MinLength(8, ErrorMessage =
            "La nueva contraseña debe tener al menos 8 caracteres.")]
        public string NuevaPassword { get; set; }
            = string.Empty;

        [Required(ErrorMessage =
            "Debe confirmar la nueva contraseña.")]
        [Compare(nameof(NuevaPassword),
            ErrorMessage =
            "Las contraseñas nuevas no coinciden.")]
        public string ConfirmarNuevaPassword { get; set; }
            = string.Empty;
    }
}
