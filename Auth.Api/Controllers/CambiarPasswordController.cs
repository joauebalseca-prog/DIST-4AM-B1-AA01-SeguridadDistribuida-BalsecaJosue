
using Auth.Api.DTOs;
using Auth.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Auth.Api.Controllers
{
    [Route("api/cuenta")]
    [ApiController]
    [Authorize]
    public class CambiarPasswordController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public CambiarPasswordController(
            UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        // ==========================================
        // 1. CAMBIAR CONTRASEÑA
        // POST: api/cuenta/cambiar-password
        // REQUIERE JWT VÁLIDO
        // ==========================================

        [HttpPost("cambiar-password")]
        public async Task<IActionResult> CambiarPassword(
            [FromBody] CambiarPasswordDto dto)
        {
            // ==========================================
            // 1.1 OBTENER USUARIO DESDE EL JWT
            // ==========================================

            string? usuarioId =
                User.FindFirst("sub")?.Value;

            if (string.IsNullOrWhiteSpace(usuarioId))
            {
                return Unauthorized(new
                {
                    mensaje = "Token de usuario inválido."
                });
            }

            // ==========================================
            // 1.2 BUSCAR USUARIO EN AUTHDB
            // ==========================================

            var usuario = await _userManager
                .FindByIdAsync(usuarioId);

            if (usuario == null || !usuario.EstaHabilitado)
            {
                return Unauthorized(new
                {
                    mensaje = "Cuenta no disponible."
                });
            }

            // ==========================================
            // 1.3 COMPROBAR CONTRASEÑA LOCAL
            // ==========================================

            // Las cuentas exclusivamente de Google
            // no tienen contraseña local para cambiar.
            bool tienePassword =
                await _userManager.HasPasswordAsync(usuario);

            if (!tienePassword)
            {
                return BadRequest(new
                {
                    mensaje =
                        "Esta cuenta no tiene una " +
                        "contraseña local configurada."
                });
            }

            // ==========================================
            // 1.4 VALIDAR NUEVA CONTRASEÑA
            // ==========================================

            if (dto.NuevaPassword !=
                dto.ConfirmarNuevaPassword)
            {
                return BadRequest(new
                {
                    mensaje =
                        "Las contraseñas nuevas no coinciden."
                });
            }

            // ==========================================
            // 1.5 CAMBIAR CONTRASEÑA CON IDENTITY
            // ==========================================

            // Identity comprueba la contraseña actual,
            // valida las reglas de seguridad y actualiza
            // el hash almacenado en AuthDB.
            var resultado =
                await _userManager.ChangePasswordAsync(
                    usuario,
                    dto.PasswordActual,
                    dto.NuevaPassword
                );

            // ==========================================
            // 1.6 CONTROLAR ERRORES
            // ==========================================

            if (!resultado.Succeeded)
            {
                return BadRequest(new
                {
                    mensaje =
                        "No se pudo cambiar la contraseña. " +
                        "Verifica tu contraseña actual y " +
                        "los requisitos de la nueva contraseña."
                });
            }

            // ==========================================
            // 1.7 CAMBIO COMPLETADO
            // ==========================================

            // Identity también actualiza el Security Stamp.
            // Auth.Api utiliza ese valor para invalidar
            // los JWT emitidos antes del cambio.

            return Ok(new
            {
                mensaje =
                    "Contraseña cambiada correctamente. " +
                    "Inicia sesión nuevamente."
            });
        }
    }
}
