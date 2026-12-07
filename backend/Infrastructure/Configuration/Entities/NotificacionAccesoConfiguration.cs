using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConecsIA.Infrastructure.Configuration.Entities;

public sealed class NotificacionAccesoConfiguration : EntityConfigurationBase<NotificacionAcceso>, IEntityTypeConfiguration<NotificacionAcceso>
{
    public void Configure(EntityTypeBuilder<NotificacionAcceso> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdNotificacionAcceso);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdAutorizacion, x.CreadoEn });
        // RF-12: a quién va el correo (las invitaciones también avisan al responsable y a quien registró).
        builder.Property(x => x.RolDestinatario).HasMaxLength(20);
        builder.ToTable(t => t.HasCheckConstraint("ck_notificacion_acceso_rol", "rol_destinatario IS NULL OR rol_destinatario IN ('Visitante','Responsable','Solicitante')"));
    }
}
