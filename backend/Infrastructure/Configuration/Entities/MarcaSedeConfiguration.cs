using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConecsIA.Infrastructure.Configuration.Entities;

/// <summary>Personalización de marca por sede. La FK compuesta impide asociarla a una sede de otra organización.</summary>
public sealed class MarcaSedeConfiguration : EntityConfigurationBase<MarcaSede>, IEntityTypeConfiguration<MarcaSede>
{
    public void Configure(EntityTypeBuilder<MarcaSede> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdSede);
        builder.Property(x => x.IdSede).ValueGeneratedNever();
        builder.Property(x => x.NombreComercial).HasMaxLength(150);
        builder.Property(x => x.ColorPrimario).HasMaxLength(7);
        builder.Property(x => x.ColorSecundario).HasMaxLength(7);
        builder.Property(x => x.RemitenteNombre).HasMaxLength(150);
        builder.Property(x => x.RemitenteCorreo).HasMaxLength(254);
        builder.Property(x => x.PiePagina).HasMaxLength(1000);
        builder.Property(x => x.TextoBienvenida).HasMaxLength(1000);
        builder.Property(x => x.TextoInstrucciones).HasMaxLength(1000);
        builder.Property(x => x.TerminologiaDestino).HasMaxLength(40);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdSede }).IsUnique();
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_marca_sede_color_primario", "color_primario IS NULL OR color_primario ~ '^#[0-9A-Fa-f]{6}$'");
            t.HasCheckConstraint("ck_marca_sede_color_secundario", "color_secundario IS NULL OR color_secundario ~ '^#[0-9A-Fa-f]{6}$'");
        });
        builder.HasOne<Sede>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdSede })
            .HasForeignKey(x => new { x.IdOrganizacion, x.IdSede }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Archivo>().WithMany().HasForeignKey(x => x.IdArchivoLogo).OnDelete(DeleteBehavior.Restrict);
    }
}
