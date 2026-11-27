
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using Usuarios.Api.Data;
using Usuarios.Api.DTOs;
using Usuarios.Api.Models;

namespace Usuarios.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PerfilesController : ControllerBase
    {
        private readonly UsuariosDbContext _context;
        private readonly IConfiguration _configuration;

        public PerfilesController(
            UsuariosDbContext context,
            IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // ==========================================
        // 1. CREAR PERFIL DESDE AUTH.API
        // POST: api/perfiles
        // ==========================================

        [HttpPost]
        public async Task<IActionResult> CrearPerfil(
            [FromBody] RegistroPerfilDto dto)
        {
            // Verificar la clave interna.
            string? claveConfigurada =
                _configuration["SeguridadInterna:ApiKey"];

            string? claveRecibida =
                Request.Headers["X-Service-Key"].FirstOrDefault();

            if (string.IsNullOrWhiteSpace(claveConfigurada) ||
                string.IsNullOrWhiteSpace(claveRecibida))
            {
                return Unauthorized(new
                {
                    mensaje = "Servicio no autorizado."
                });
            }

            byte[] esperada =
                Encoding.UTF8.GetBytes(claveConfigurada);

            byte[] recibida =
                Encoding.UTF8.GetBytes(claveRecibida);

            if (!CryptographicOperations.FixedTimeEquals(
                esperada, recibida))
            {
                return Unauthorized(new
                {
                    mensaje = "Servicio no autorizado."
                });
            }

            // ==========================================
            // 1.1 VERIFICAR SI EL PERFIL YA EXISTE
            // ==========================================

            bool existe = await _context.Perfiles
                .AnyAsync(p => p.UsuarioId == dto.UsuarioId);

            if (existe)
            {
                return Conflict(new
                {
                    mensaje = "Ya existe un perfil para este usuario."
                });
            }

            // ==========================================
            // 1.2 CREAR EL PERFIL
            // ==========================================

            var perfil = new Perfil
            {
                UsuarioId = dto.UsuarioId,
                NombreCompleto = dto.NombreCompleto,
                Correo = dto.Correo
            };

            _context.Perfiles.Add(perfil);

            await _context.SaveChangesAsync();

            // ==========================================
            // 1.3 RESPONDER
            // ==========================================

            return StatusCode(201, new
            {
                mensaje = "Perfil creado correctamente.",
                perfil.IdPerfil,
                perfil.UsuarioId
            });
        }

        // ==========================================
        // 2. CONSULTAR MI PROPIO PERFIL
        // GET: api/perfiles/mi-perfil
        // REQUIERE JWT VÁLIDO
        // ==========================================

        [Authorize]
        [HttpGet("mi-perfil")]
        public async Task<IActionResult> MiPerfil()
        {
            // ==========================================
            // 2.1 IDENTIFICAR AL USUARIO
            // ==========================================

            // Obtener el identificador desde el JWT.
            string? usuarioId =
                User.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized(new
                {
                    mensaje =
                        "Token sin identificador de usuario."
                });
            }

            // ==========================================
            // 2.2 CONSULTAR EL PERFIL PROPIO
            // ==========================================

            var perfil = await _context.Perfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.UsuarioId == usuarioId);

            if (perfil == null)
            {
                return NotFound(new
                {
                    mensaje =
                        "No se encontró el perfil del usuario."
                });
            }

            // ==========================================
            // 2.3 RESPONDER
            // ==========================================

            return Ok(new
            {
                mensaje = "Perfil consultado correctamente.",
                perfil.IdPerfil,
                perfil.UsuarioId,
                perfil.NombreCompleto,
                perfil.Correo
            });
        }

        // ==========================================
        // 3. ACTUALIZAR MI PROPIO PERFIL
        // PUT: api/perfiles/mi-perfil
        // REQUIERE JWT VÁLIDO
        // ==========================================

        [Authorize]
        [HttpPut("mi-perfil")]
        public async Task<IActionResult> ActualizarMiPerfil(
            [FromBody] ActualizarMiPerfilDto dto)
        {
            // ==========================================
            // 3.1 IDENTIFICAR AL USUARIO
            // ==========================================

            // El ID se obtiene del JWT.
            // No se recibe desde el Body.
            string? usuarioId =
                User.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized(new
                {
                    mensaje =
                        "Token sin identificador de usuario."
                });
            }

            // ==========================================
            // 3.2 VALIDAR EL NUEVO NOMBRE
            // ==========================================

            string nuevoNombre =
                dto.NombreCompleto.Trim();

            if (nuevoNombre.Length < 2 ||
                nuevoNombre.Length > 100)
            {
                return BadRequest(new
                {
                    mensaje =
                        "El nombre debe tener entre " +
                        "2 y 100 caracteres."
                });
            }

            // ==========================================
            // 3.3 BUSCAR EL PERFIL PROPIO
            // ==========================================

            var perfil = await _context.Perfiles
                .FirstOrDefaultAsync(
                    p => p.UsuarioId == usuarioId);

            if (perfil == null)
            {
                return NotFound(new
                {
                    mensaje =
                        "No se encontró el perfil del usuario."
                });
            }

            // ==========================================
            // 3.4 ACTUALIZAR SOLO EL NOMBRE
            // ==========================================

            perfil.NombreCompleto = nuevoNombre;

            // No modificar UsuarioId ni Correo.
            await _context.SaveChangesAsync();

            // ==========================================
            // 3.5 RESPONDER
            // ==========================================

            return Ok(new
            {
                mensaje =
                    "Perfil actualizado correctamente.",
                perfil.IdPerfil,
                perfil.UsuarioId,
                perfil.NombreCompleto,
                perfil.Correo
            });
        }
    }
}
