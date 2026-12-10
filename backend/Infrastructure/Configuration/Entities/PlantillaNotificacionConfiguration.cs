using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConecsIA.Infrastructure.Configuration.Entities;

/// <summary>Plantilla de correo por organización y evento; contenido versionado en <see cref="PlantillaNotificacionVersion"/>.</summary>
public sealed class PlantillaNotificacionConfiguration : EntityConfigurationBase<PlantillaNotificacion>, IEntityTypeConfiguration<PlantillaNotificacion>
{
    public void Configure(EntityTypeBuilder<PlantillaNotificacion> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdPlantilla);
        builder.Property(x => x.Nombre).HasMaxLength(120);
        builder.Property(x => x.Evento).HasMaxLength(80);
        builder.Property(x => x.Canal).HasMaxLength(20);
        builder.Property(x => x.Asunto).HasMaxLength(200);
        builder.Property(x => x.Cuerpo).HasMaxLength(10000);
        builder.Property(x => x.VersionActual).IsConcurrencyToken();
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdPlantilla }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.Evento });
        builder.ToTable(t => t.HasCheckConstraint("ck_plantilla_notificacion_canal", "canal IN ('Correo')"));
        builder.HasOne<EventoCatalogo>().WithMany().HasForeignKey(x => x.Evento).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Versiones de plantilla: solo inserción (trigger tr_plantilla_notificacion_version_inmutable).</summary>
public sealed class PlantillaNotificacionVersionConfiguration : EntityConfigurationBase<PlantillaNotificacionVersion>, IEntityTypeConfiguration<PlantillaNotificacionVersion>
{
    public void Configure(EntityTypeBuilder<PlantillaNotificacionVersion> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdVersion);
        builder.Property(x => x.Asunto).HasMaxLength(200);
        builder.Property(x => x.Cuerpo).HasMaxLength(10000);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdPlantilla, x.Version }).IsUnique();
        builder.HasOne<PlantillaNotificacion>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdPlantilla }).HasForeignKey(x => new { x.IdOrganizacion, x.IdPlantilla }).OnDelete(DeleteBehavior.Restrict);
    }
}
