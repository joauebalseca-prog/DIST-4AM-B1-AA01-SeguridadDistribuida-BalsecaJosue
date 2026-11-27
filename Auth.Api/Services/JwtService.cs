
using Auth.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Auth.Api.Services
{
    public class JwtService
    {
        private readonly IConfiguration _configuration;
        private readonly UserManager<ApplicationUser> _userManager;

        public JwtService(
            IConfiguration configuration,
            UserManager<ApplicationUser> userManager)
        {
            _configuration = configuration;
            _userManager = userManager;
        }

        // ==========================================
        // GENERAR TOKEN JWT
        // ==========================================

        public async Task<string> GenerarTokenAsync(
            ApplicationUser usuario)
        {
            string key = _configuration["Jwt:Key"]
                ?? throw new InvalidOperationException(
                    "No se configuró Jwt:Key.");

            string issuer = _configuration["Jwt:Issuer"]
                ?? throw new InvalidOperationException(
                    "No se configuró Jwt:Issuer.");

            string audience = _configuration["Jwt:Audience"]
                ?? throw new InvalidOperationException(
                    "No se configuró Jwt:Audience.");

            int minutos = int.Parse(
                _configuration["Jwt:ExpirationMinutes"] ?? "60");

            // ==========================================
            // CONSULTAR ROLES ACTUALES
            // ==========================================

            var roles = await _userManager
                .GetRolesAsync(usuario);

            // ==========================================
            // OBTENER SELLO DE SEGURIDAD
            // ==========================================

            // Permite identificar si el usuario
            // cambió o restableció su contraseña.

            string securityStamp = await _userManager
                .GetSecurityStampAsync(usuario);

            // ==========================================
            // CREAR CLAIMS DEL JWT
            // ==========================================

            var claims = new List<Claim>
            {
                new Claim(
                    JwtRegisteredClaimNames.Sub,
                    usuario.Id),

                new Claim(
                    JwtRegisteredClaimNames.Email,
                    usuario.Email ?? string.Empty),

                new Claim(
                    JwtRegisteredClaimNames.Jti,
                    Guid.NewGuid().ToString()),

                // Nuevo: sello de seguridad de Identity
                new Claim(
                    "security_stamp",
                    securityStamp)
            };

            // ==========================================
            // AGREGAR ROLES
            // ==========================================

            foreach (var rol in roles)
            {
                claims.Add(new Claim("role", rol));
            }

            // ==========================================
            // CONFIGURAR FIRMA JWT
            // ==========================================

            byte[] keyBytes = Convert.FromBase64String(key);

            var credentials = new SigningCredentials(
                new SymmetricSecurityKey(keyBytes),
                SecurityAlgorithms.HmacSha256);

            // ==========================================
            // CREAR TOKEN
            // ==========================================

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(minutos),
                signingCredentials: credentials
            );

            return new JwtSecurityTokenHandler()
                .WriteToken(token);
        }
    }
}
