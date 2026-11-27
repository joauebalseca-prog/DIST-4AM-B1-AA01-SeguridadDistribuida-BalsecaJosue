
using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string NombreCompleto { get; set; } = string.Empty;

        public bool EstaHabilitado { get; set; } = false;

        public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
    }
}
