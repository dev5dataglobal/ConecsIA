using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConecsIA.Infrastructure.Configuration.Entities;

/// <summary>Catálogo global de eventos (clave = código estable).</summary>
public sealed class EventoCatalogoConfiguration : EntityConfigurationBase<EventoCatalogo>, IEntityTypeConfiguration<EventoCatalogo>
{
    public void Configure(EntityTypeBuilder<EventoCatalogo> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.Codigo);
        builder.Property(x => x.Codigo).HasMaxLength(80);
        builder.Property(x => x.Categoria).HasMaxLength(30);
        builder.Property(x => x.Nombre).HasMaxLength(120);
        builder.Property(x => x.PrioridadDefecto).HasMaxLength(10);
        builder.Property(x => x.ReglasDefecto).HasColumnType("jsonb");
        builder.Property(x => x.AsuntoDefecto).HasMaxLength(200);
        builder.Property(x => x.CuerpoDefecto).HasMaxLength(10000);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_evento_catalogo_categoria", "categoria IN ('Autorizaciones','Visitas','Objetos','Seguridad')");
            t.HasCheckConstraint("ck_evento_catalogo_prioridad", $"prioridad_defecto IN ({AlertaConfiguration.Prioridades})");
        });
    }
}

/// <summary>Configuración por organización y evento (PK compuesta: una por evento).</summary>
public sealed class EventoConfiguracionConfiguration : EntityConfigurationBase<EventoConfiguracion>, IEntityTypeConfiguration<EventoConfiguracion>
{
    public void Configure(EntityTypeBuilder<EventoConfiguracion> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => new { x.IdOrganizacion, x.CodigoEvento });
        builder.Property(x => x.CodigoEvento).HasMaxLength(80);
        builder.Property(x => x.Prioridad).HasMaxLength(10);
        builder.Property(x => x.Reglas).HasColumnType("jsonb");
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_evento_configuracion_prioridad", $"prioridad IN ({AlertaConfiguration.Prioridades})");
            t.HasCheckConstraint("ck_evento_configuracion_minutos",
                "(umbral_minutos IS NULL OR umbral_minutos > 0) AND (recordatorio_minutos IS NULL OR recordatorio_minutos >= 5) AND (agrupar_minutos IS NULL OR agrupar_minutos >= 0) AND (maximo_recordatorios IS NULL OR maximo_recordatorios BETWEEN 1 AND 20)");
        });
        builder.HasOne<EventoCatalogo>().WithMany().HasForeignKey(x => x.CodigoEvento).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PlantillaNotificacion>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdPlantilla }).HasForeignKey(x => new { x.IdOrganizacion, x.IdPlantilla }).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Evento publicado: deduplicado por (organización, código, clave).</summary>
public sealed class EventoNotificacionConfiguration : EntityConfigurationBase<EventoNotificacion>, IEntityTypeConfiguration<EventoNotificacion>
{
    public void Configure(EntityTypeBuilder<EventoNotificacion> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdEvento);
        builder.Property(x => x.CodigoEvento).HasMaxLength(80);
        builder.Property(x => x.ClaveDeduplicacion).HasMaxLength(200);
        builder.Property(x => x.Entidad).HasMaxLength(40);
        builder.Property(x => x.IdEntidad).HasMaxLength(40);
        builder.Property(x => x.Datos).HasColumnType("jsonb");
        builder.Property(x => x.Estado).HasMaxLength(20);
        builder.Property(x => x.Resultado).HasMaxLength(500);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdEvento }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.CodigoEvento, x.ClaveDeduplicacion }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.OcurridoEn });
        builder.HasIndex(x => new { x.IdOrganizacion, x.Entidad, x.IdEntidad });
        builder.ToTable(t => t.HasCheckConstraint("ck_evento_notificacion_estado", "estado IN ('Pendiente','Procesado','Omitido','Error')"));
        builder.HasOne<EventoCatalogo>().WithMany().HasForeignKey(x => x.CodigoEvento).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Vínculo entrega↔evento: el índice único impide duplicar la comunicación de un evento por canal y usuario.</summary>
public sealed class NotificacionEventoConfiguration : EntityConfigurationBase<NotificacionEvento>, IEntityTypeConfiguration<NotificacionEvento>
{
    public void Configure(EntityTypeBuilder<NotificacionEvento> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdVinculo);
        builder.Property(x => x.Canal).HasMaxLength(20);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdEvento, x.Canal, x.IdUsuario, x.Secuencia }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdNotificacion });
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdEnvio });
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_notificacion_evento_canal", "canal IN ('Interna','Correo')");
            t.HasCheckConstraint("ck_notificacion_evento_entrega", "(canal = 'Interna' AND id_notificacion IS NOT NULL) OR (canal = 'Correo' AND id_envio IS NOT NULL)");
        });
        builder.HasOne<EventoNotificacion>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdEvento }).HasForeignKey(x => new { x.IdOrganizacion, x.IdEvento }).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Correo por destinatario con su estado de envío.</summary>
public sealed class EnvioCorreoConfiguration : EntityConfigurationBase<EnvioCorreo>, IEntityTypeConfiguration<EnvioCorreo>
{
    public void Configure(EntityTypeBuilder<EnvioCorreo> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdEnvio);
        builder.Property(x => x.Destino).HasMaxLength(320);
        builder.Property(x => x.CodigoEvento).HasMaxLength(80);
        builder.Property(x => x.ClaveGrupo).HasMaxLength(200);
        builder.Property(x => x.Estado).HasMaxLength(20);
        builder.Property(x => x.Asunto).HasMaxLength(200);
        builder.Property(x => x.RespuestaProveedor).HasMaxLength(500);
        builder.Property(x => x.UltimoError).HasMaxLength(500);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdEnvio }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.Estado, x.CreadoEn });
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdUsuario, x.ClaveGrupo, x.Estado });
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_envio_correo_estado", "estado IN ('Pendiente','EnProceso','Enviado','Reintentando','Error','Omitido')");
            t.HasCheckConstraint("ck_envio_correo_conteo", "conteo >= 1 AND intentos >= 0");
        });
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.IdUsuario).OnDelete(DeleteBehavior.Restrict);
    }
}

/// <summary>Historial de intentos: solo inserción (trigger tr_envio_correo_intento_inmutable).</summary>
public sealed class EnvioCorreoIntentoConfiguration : EntityConfigurationBase<EnvioCorreoIntento>, IEntityTypeConfiguration<EnvioCorreoIntento>
{
    public void Configure(EntityTypeBuilder<EnvioCorreoIntento> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdIntento);
        builder.Property(x => x.Resultado).HasMaxLength(20);
        builder.Property(x => x.RespuestaProveedor).HasMaxLength(500);
        builder.Property(x => x.Error).HasMaxLength(500);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdEnvio, x.Intento }).IsUnique();
        builder.HasOne<EnvioCorreo>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdEnvio }).HasForeignKey(x => new { x.IdOrganizacion, x.IdEnvio }).OnDelete(DeleteBehavior.Restrict);
    }
}
