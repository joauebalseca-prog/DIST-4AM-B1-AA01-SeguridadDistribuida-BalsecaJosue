
using Auth.Api.Models;
using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Services
{
    public static class IdentitySeeder
    {
        public static async Task InicializarAsync(
            IServiceProvider services)
        {
            var userManager =
                services.GetRequiredService<UserManager<ApplicationUser>>();

            var roleManager =
                services.GetRequiredService<RoleManager<IdentityRole>>();

            var configuration =
                services.GetRequiredService<IConfiguration>();

            // Crear roles iniciales si no existen
            string[] roles = { "Cliente", "Administrador" };

            foreach (var rol in roles)
            {
                if (!await roleManager.RoleExistsAsync(rol))
                {
                    var resultado = await roleManager.CreateAsync(
                        new IdentityRole(rol));

                    if (!resultado.Succeeded)
                    {
                        throw new InvalidOperationException(
                            $"No se pudo crear el rol {rol}.");
                    }
                }
            }

            // Obtener credenciales desde User Secrets
            string? correo =
                configuration["AdministradorInicial:Correo"];

            string? password =
                configuration["AdministradorInicial:Password"];

            if (string.IsNullOrWhiteSpace(correo) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    "Faltan las credenciales del administrador inicial.");
            }

            // Buscar administrador existente
            var administrador =
                await userManager.FindByEmailAsync(correo);



            if (administrador != null &&
                !await userManager.IsInRoleAsync(
                    administrador, "Administrador"))
            {
                throw new InvalidOperationException(
                    "El correo del administrador inicial ya pertenece " +
                    "a una cuenta que no tiene el rol Administrador.");
            }

            if (administrador == null)
            {
                // Crear administrador inicial
                administrador = new ApplicationUser
                {
                    UserName = correo,
                    Email = correo,
                    NombreCompleto = "Administrador del Sistema",
                    EstaHabilitado = true,
                    FechaRegistro = DateTime.UtcNow
                };

                var resultado = await userManager.CreateAsync(
                    administrador, password);

                if (!resultado.Succeeded)
                {
                    throw new InvalidOperationException(
                        "No se pudo crear el administrador inicial: " +
                        string.Join("; ", resultado.Errors.Select(
                            e => e.Description)));
                }
            }

            // Asignar rol Administrador si corresponde
            if (!await userManager.IsInRoleAsync(
                administrador, "Administrador"))
            {
                var resultado = await userManager.AddToRoleAsync(
                    administrador, "Administrador");

                if (!resultado.Succeeded)
                {
                    throw new InvalidOperationException(
                        "No se pudo asignar el rol Administrador.");
                }
            }
        }
    }
}
