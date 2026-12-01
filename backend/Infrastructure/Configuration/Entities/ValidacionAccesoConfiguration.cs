using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConecsIA.Infrastructure.Configuration.Entities;

public sealed class ValidacionAccesoConfiguration : EntityConfigurationBase<ValidacionAcceso>, IEntityTypeConfiguration<ValidacionAcceso>
{
    public void Configure(EntityTypeBuilder<ValidacionAcceso> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdValidacionAcceso);
        builder.Property(x => x.Dispositivo).HasMaxLength(300);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdAutorizacion, x.EscaneadoEn });
        builder.HasIndex(x => new { x.IdOrganizacion, x.EscaneadoEn });
    }
}
