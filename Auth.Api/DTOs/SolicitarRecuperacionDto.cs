
using System.ComponentModel.DataAnnotations;

namespace Auth.Api.DTOs
{
    public class SolicitarRecuperacionDto
    {
        [Required(ErrorMessage = "El correo es obligatorio.")]
        [EmailAddress(ErrorMessage = "El correo no es válido.")]
        public string Correo { get; set; } = string.Empty;
    }
}
