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
    }
}
