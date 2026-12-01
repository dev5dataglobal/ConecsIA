using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConecsIA.Infrastructure.Configuration.Entities;

public sealed class MarcaOrganizacionConfiguration : EntityConfigurationBase<MarcaOrganizacion>, IEntityTypeConfiguration<MarcaOrganizacion>
{
    public void Configure(EntityTypeBuilder<MarcaOrganizacion> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdOrganizacion);
        builder.Property(x => x.IdOrganizacion).ValueGeneratedNever();
        builder.Property(x => x.ColorPrimario).HasMaxLength(7);
        builder.Property(x => x.ColorSecundario).HasMaxLength(7);
        builder.Property(x => x.Idioma).HasMaxLength(10);
        builder.Property(x => x.NombreComercial).HasMaxLength(150);
        builder.Property(x => x.RemitenteNombre).HasMaxLength(150);
        builder.Property(x => x.RemitenteCorreo).HasMaxLength(254);
        builder.Property(x => x.PiePagina).HasMaxLength(1000);
        builder.Property(x => x.TextoBienvenida).HasMaxLength(1000);
        builder.Property(x => x.TextoInstrucciones).HasMaxLength(1000);
    }
}
