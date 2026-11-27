
using System.ComponentModel.DataAnnotations;

namespace Usuarios.Api.Models
{
    public class Perfil
    {
        [Key]
        public int IdPerfil { get; set; }

        [Required]
        public string UsuarioId { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string NombreCompleto { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(256)]
        public string Correo { get; set; } = string.Empty;

        [MaxLength(15)]
        public string? Telefono { get; set; }

        [MaxLength(200)]
        public string? Direccion { get; set; }

        public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    }
}
