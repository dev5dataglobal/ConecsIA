using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConecsIA.Infrastructure.Configuration.Entities;

/// <summary>Alerta interna (RF-21, ADR-038): una por evento (deduplicación única), estado por CHECK y versión optimista.</summary>
public sealed class AlertaConfiguration : EntityConfigurationBase<Alerta>, IEntityTypeConfiguration<Alerta>
{
    public const string Prioridades = "'Baja','Media','Alta','Critica'";

    public void Configure(EntityTypeBuilder<Alerta> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdAlerta);
        builder.Property(x => x.TipoAlerta).HasMaxLength(80);
        builder.Property(x => x.Prioridad).HasMaxLength(10);
        builder.Property(x => x.Titulo).HasMaxLength(200);
        builder.Property(x => x.Estado).HasMaxLength(20);
        builder.Property(x => x.Entidad).HasMaxLength(40);
        builder.Property(x => x.IdEntidad).HasMaxLength(40);
        builder.Property(x => x.Enlace).HasMaxLength(300);
        builder.Property(x => x.ClaveDeduplicacion).HasMaxLength(200);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdAlerta }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.ClaveDeduplicacion }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.Estado, x.GeneradaEn });
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdEvento });
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_alerta_estado", "estado IN ('Nueva','Revisada','Cerrada')");
            t.HasCheckConstraint("ck_alerta_prioridad", $"prioridad IN ({Prioridades})");
        });
    }
}

/// <summary>Seguimiento de la alerta: solo inserción (trigger tr_alerta_transicion_inmutable).</summary>
public sealed class AlertaTransicionConfiguration : EntityConfigurationBase<AlertaTransicion>, IEntityTypeConfiguration<AlertaTransicion>
{
    public void Configure(EntityTypeBuilder<AlertaTransicion> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdTransicion);
        builder.Property(x => x.EstadoAnterior).HasMaxLength(20);
        builder.Property(x => x.EstadoNuevo).HasMaxLength(20);
        builder.Property(x => x.Observacion).HasMaxLength(1000);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdAlerta, x.OcurridoEn });
        builder.HasOne<Alerta>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdAlerta }).HasForeignKey(x => new { x.IdOrganizacion, x.IdAlerta }).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Centro de notificaciones por usuario: lectura propia de cada destinatario.</summary>
public sealed class NotificacionConfiguration : EntityConfigurationBase<Notificacion>, IEntityTypeConfiguration<Notificacion>
{
    public void Configure(EntityTypeBuilder<Notificacion> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdNotificacion);
        builder.Property(x => x.CodigoEvento).HasMaxLength(80);
        builder.Property(x => x.ClaveGrupo).HasMaxLength(200);
        builder.Property(x => x.Prioridad).HasMaxLength(10);
        builder.Property(x => x.Titulo).HasMaxLength(200);
        builder.Property(x => x.Mensaje).HasMaxLength(1000);
        builder.Property(x => x.Enlace).HasMaxLength(300);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdNotificacion }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdUsuario, x.LeidaEn, x.UltimoEventoEn });
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdUsuario, x.ClaveGrupo });
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_notificacion_prioridad", $"prioridad IN ({AlertaConfiguration.Prioridades})");
            t.HasCheckConstraint("ck_notificacion_conteo", "conteo >= 1");
        });
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.IdUsuario).OnDelete(DeleteBehavior.Restrict);
    }
}
