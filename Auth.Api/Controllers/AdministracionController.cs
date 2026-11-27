
using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Administrador")]
    public class AdministracionController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public AdministracionController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _userManager = userManager;
            _roleManager = roleManager;
        }

        // ==========================================
        // GET: api/administracion/usuarios
        // LISTAR USUARIOS REGISTRADOS
        // ==========================================

        [HttpGet("usuarios")]
        public async Task<IActionResult> ListarUsuarios()
        {
            var usuarios = await _userManager.Users
                .AsNoTracking()
                .OrderBy(u => u.Email)
                .ToListAsync();

            var resultado = new List<object>();

            foreach (var usuario in usuarios)
            {
                var roles = await _userManager
                    .GetRolesAsync(usuario);

                resultado.Add(new
                {
                    usuario.Id,
                    usuario.NombreCompleto,
                    usuario.Email,
                    usuario.EstaHabilitado,
                    usuario.FechaRegistro,
                    Roles = roles
                });
            }

            return Ok(resultado);
        }

        // ==========================================
        // PUT: api/administracion/cambiar-rol
        // CAMBIAR ROL DE UN USUARIO
        // ==========================================

        [HttpPut("cambiar-rol")]
        public async Task<IActionResult> CambiarRol(
            [FromBody] CambiarRolDto dto)
        {
            string nuevoRol = dto.NuevoRol?.Trim()
                ?? string.Empty;

            if (nuevoRol != "Cliente" &&
                nuevoRol != "Administrador")
            {
                return BadRequest(new
                {
                    mensaje =
                        "El rol debe ser Cliente o Administrador."
                });
            }

            var usuario = await _userManager
                .FindByIdAsync(dto.UsuarioId);

            if (usuario == null)
            {
                return NotFound(new
                {
                    mensaje = "Usuario no encontrado."
                });
            }

            var rolesActuales = await _userManager
                .GetRolesAsync(usuario);

            if (rolesActuales.Count == 1 &&
                rolesActuales.Contains(nuevoRol))
            {
                return Ok(new
                {
                    mensaje =
                        "El usuario ya tiene el rol solicitado."
                });
            }

            // Proteger al último Administrador activo
            if (rolesActuales.Contains("Administrador") &&
                nuevoRol != "Administrador" &&
                usuario.EstaHabilitado)
            {
                var administradores = await _userManager
                    .GetUsersInRoleAsync("Administrador");

                int administradoresActivos =
                    administradores.Count(a => a.EstaHabilitado);

                if (administradoresActivos <= 1)
                {
                    return BadRequest(new
                    {
                        mensaje =
                            "No se puede cambiar el rol del último administrador activo."
                    });
                }
            }

            if (!await _roleManager.RoleExistsAsync(nuevoRol))
            {
                return BadRequest(new
                {
                    mensaje = "El rol solicitado no existe."
                });
            }

            // Retirar roles anteriores
            if (rolesActuales.Count > 0)
            {
                var quitar = await _userManager
                    .RemoveFromRolesAsync(usuario, rolesActuales);

                if (!quitar.Succeeded)
                {
                    return StatusCode(500, new
                    {
                        mensaje =
                            "No se pudieron actualizar los roles."
                    });
                }
            }

            // Asignar nuevo rol
            var asignar = await _userManager
                .AddToRoleAsync(usuario, nuevoRol);

            if (!asignar.Succeeded)
            {
                return StatusCode(500, new
                {
                    mensaje =
                        "No se pudo asignar el nuevo rol."
                });
            }

            return Ok(new
            {
                mensaje = "Rol actualizado correctamente.",
                usuarioId = usuario.Id,
                nuevoRol
            });
        }

        // ==========================================
        // PUT: api/administracion/cambiar-estado
        // HABILITAR O DESHABILITAR CUENTAS
        // ==========================================

        [HttpPut("cambiar-estado")]
        public async Task<IActionResult> CambiarEstado(
            [FromBody] CambiarEstadoDto dto)
        {
            // Validar identificador
            if (string.IsNullOrWhiteSpace(dto.UsuarioId))
            {
                return BadRequest(new
                {
                    mensaje =
                        "El identificador del usuario es obligatorio."
                });
            }

            // Validar que se haya enviado true o false
            if (!dto.EstaHabilitado.HasValue)
            {
                return BadRequest(new
                {
                    mensaje =
                        "Debes indicar true o false para el estado."
                });
            }

            // Buscar usuario en AuthDB
            var usuario = await _userManager
                .FindByIdAsync(dto.UsuarioId);

            if (usuario == null)
            {
                return NotFound(new
                {
                    mensaje = "Usuario no encontrado."
                });
            }

            bool nuevoEstado = dto.EstaHabilitado.Value;

            // Evitar modificaciones innecesarias
            if (usuario.EstaHabilitado == nuevoEstado)
            {
                return Ok(new
                {
                    mensaje =
                        "El usuario ya tiene el estado solicitado.",
                    usuarioId = usuario.Id,
                    estaHabilitado = usuario.EstaHabilitado
                });
            }

            // Impedir que el administrador
            // deshabilite su propia cuenta
            if (!nuevoEstado &&
                User.FindFirst("sub")?.Value == usuario.Id)
            {
                return BadRequest(new
                {
                    mensaje =
                        "No puedes deshabilitar tu propia cuenta."
                });
            }

            // ==========================================
            // PROTEGER AL ÚLTIMO ADMINISTRADOR ACTIVO
            // ==========================================

            if (!nuevoEstado &&
                await _userManager.IsInRoleAsync(
                    usuario, "Administrador"))
            {
                var administradores = await _userManager
                    .GetUsersInRoleAsync("Administrador");

                int administradoresActivos =
                    administradores.Count(a => a.EstaHabilitado);

                if (administradoresActivos <= 1)
                {
                    return BadRequest(new
                    {
                        mensaje =
                            "No se puede deshabilitar al último administrador activo."
                    });
                }
            }

            // Actualizar estado de la cuenta
            usuario.EstaHabilitado = nuevoEstado;

            var resultado = await _userManager
                .UpdateAsync(usuario);

            if (!resultado.Succeeded)
            {
                return StatusCode(500, new
                {
                    mensaje =
                        "No se pudo actualizar el estado del usuario."
                });
            }

            // Invalidar las sesiones de Identity
            // que utilicen el SecurityStamp
            var actualizarSello = await _userManager
                .UpdateSecurityStampAsync(usuario);

            if (!actualizarSello.Succeeded)
            {
                return StatusCode(500, new
                {
                    mensaje =
                        "El estado se guardó, pero no se pudo actualizar el sello de seguridad."
                });
            }

            return Ok(new
            {
                mensaje = nuevoEstado
                    ? "Usuario habilitado correctamente."
                    : "Usuario deshabilitado correctamente.",
                usuarioId = usuario.Id,
                estaHabilitado = usuario.EstaHabilitado
            });
        }
    }
}
