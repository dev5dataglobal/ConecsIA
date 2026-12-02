using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConecsIA.Infrastructure.Configuration.Entities;

public sealed class RecuperacionContrasenaConfiguration : EntityConfigurationBase<RecuperacionContrasena>, IEntityTypeConfiguration<RecuperacionContrasena>
{
    public void Configure(EntityTypeBuilder<RecuperacionContrasena> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdRecuperacionContrasena);
        builder.Property(x => x.TokenHash).HasMaxLength(64);
        builder.Property(x => x.Estado).HasMaxLength(20).HasDefaultValue(RecuperacionContrasena.EstadoPendiente);
        builder.HasIndex(x => x.TokenHash).IsUnique();
        // Anular pendientes y contar solicitudes recientes del mismo usuario (límite por cuenta).
        builder.HasIndex(x => new { x.IdUsuario, x.CreadoEn });
        builder.ToTable(t => t.HasCheckConstraint("ck_recuperacion_contrasena_estado",
            "estado IN ('Pendiente', 'Utilizada', 'Anulada')"));
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.IdUsuario).OnDelete(DeleteBehavior.Restrict);
    }
}
