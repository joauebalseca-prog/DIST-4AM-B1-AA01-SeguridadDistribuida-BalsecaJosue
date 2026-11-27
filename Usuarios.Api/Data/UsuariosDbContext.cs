
using Microsoft.EntityFrameworkCore;
using System.Reflection.Emit;
using Usuarios.Api.Models;

namespace Usuarios.Api.Data
{
    public class UsuariosDbContext : DbContext
    {
        public UsuariosDbContext(
            DbContextOptions<UsuariosDbContext> options)
            : base(options)
        {
        }

        public DbSet<Perfil> Perfiles { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Perfil>()
                .HasIndex(p => p.UsuarioId)
                .IsUnique();
        }
    }
}
