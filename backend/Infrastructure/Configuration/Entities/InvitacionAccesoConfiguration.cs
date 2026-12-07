using ConecsIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ConecsIA.Infrastructure.Configuration.Entities;

/// <summary>
/// Invitación de preautorización (RF-12): una por registro de acceso (índice único), hash del token único global, estados por
/// CHECK y FKs compuestas con la organización para impedir mezclar filas de organizaciones distintas.
/// </summary>
public sealed class InvitacionAccesoConfiguration : EntityConfigurationBase<InvitacionAcceso>, IEntityTypeConfiguration<InvitacionAcceso>
{
    public const string Estados = "'PendienteEnvio','PendienteConfirmacion','Aceptada','Rechazada','ConInconsistencias','EnCorreccion','Vencida','Cancelada','IngresoRegistrado'";

    public void Configure(EntityTypeBuilder<InvitacionAcceso> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdInvitacion);
        builder.Property(x => x.Estado).HasMaxLength(30);
        builder.Property(x => x.TokenHash).HasMaxLength(64);
        builder.Property(x => x.CorreoDestino).HasMaxLength(320);
        builder.Property(x => x.TelefonoDestino).HasMaxLength(40);
        builder.Property(x => x.DatosEnviados).HasColumnType("jsonb");
        builder.Property(x => x.Respuesta).HasMaxLength(20);
        builder.Property(x => x.MotivoRechazo).HasMaxLength(500);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdInvitacion }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdAutorizacion }).IsUnique();
        builder.HasIndex(x => new { x.IdOrganizacion, x.Estado });
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_invitacion_acceso_estado", $"estado IN ({Estados})");
            t.HasCheckConstraint("ck_invitacion_acceso_respuesta", "respuesta IS NULL OR respuesta IN ('Aceptada','Rechazada','Inconsistencia')");
            t.HasCheckConstraint("ck_invitacion_acceso_envios", "envios >= 0");
        });
        builder.HasOne<Autorizacion>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdAutorizacion }).HasForeignKey(x => new { x.IdOrganizacion, x.IdAutorizacion }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.IdUsuarioCrea).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvitacionAccesoTransicionConfiguration : EntityConfigurationBase<InvitacionAccesoTransicion>, IEntityTypeConfiguration<InvitacionAccesoTransicion>
{
    public void Configure(EntityTypeBuilder<InvitacionAccesoTransicion> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdTransicion);
        builder.Property(x => x.EstadoAnterior).HasMaxLength(30);
        builder.Property(x => x.EstadoNuevo).HasMaxLength(30);
        builder.Property(x => x.ActorTipo).HasMaxLength(20);
        builder.Property(x => x.Observacion).HasMaxLength(1000);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdInvitacion, x.OcurridoEn });
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_invitacion_acceso_transicion_estado", $"estado_nuevo IN ({InvitacionAccesoConfiguration.Estados})");
            t.HasCheckConstraint("ck_invitacion_acceso_transicion_actor", "actor_tipo IN ('Usuario','Visitante','Sistema')");
        });
        builder.HasOne<InvitacionAcceso>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdInvitacion }).HasForeignKey(x => new { x.IdOrganizacion, x.IdInvitacion }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.IdUsuarioActor).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvitacionInconsistenciaConfiguration : EntityConfigurationBase<InvitacionInconsistencia>, IEntityTypeConfiguration<InvitacionInconsistencia>
{
    public void Configure(EntityTypeBuilder<InvitacionInconsistencia> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdInconsistencia);
        builder.Property(x => x.Campo).HasMaxLength(30);
        builder.Property(x => x.ValorRegistrado).HasMaxLength(500);
        builder.Property(x => x.ValorSugerido).HasMaxLength(500);
        builder.Property(x => x.Comentario).HasMaxLength(1000);
        builder.Property(x => x.Estado).HasMaxLength(20);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdInvitacion, x.Estado });
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_invitacion_inconsistencia_campo",
                "campo IN ('Nombre','Identificacion','Fecha','Horario','Ubicacion','Unidad','Responsable','Motivo')");
            t.HasCheckConstraint("ck_invitacion_inconsistencia_estado", "estado IN ('Pendiente','Resuelta')");
            t.HasCheckConstraint("ck_invitacion_inconsistencia_resuelta",
                "(estado = 'Pendiente' AND resuelta_en IS NULL) OR (estado = 'Resuelta' AND resuelta_en IS NOT NULL)");
        });
        builder.HasOne<InvitacionAcceso>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdInvitacion }).HasForeignKey(x => new { x.IdOrganizacion, x.IdInvitacion }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InvitacionCorreccion>().WithMany().HasForeignKey(x => x.IdCorreccion).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.IdUsuarioResuelve).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class InvitacionCorreccionConfiguration : EntityConfigurationBase<InvitacionCorreccion>, IEntityTypeConfiguration<InvitacionCorreccion>
{
    public void Configure(EntityTypeBuilder<InvitacionCorreccion> builder)
    {
        ConfigureDefaults(builder);
        builder.HasKey(x => x.IdCorreccion);
        builder.Property(x => x.ValoresAnteriores).HasColumnType("jsonb");
        builder.Property(x => x.ValoresNuevos).HasColumnType("jsonb");
        builder.Property(x => x.Observacion).HasMaxLength(1000);
        builder.HasIndex(x => new { x.IdOrganizacion, x.IdInvitacion, x.CorregidaEn });
        builder.HasOne<InvitacionAcceso>().WithMany().HasPrincipalKey(x => new { x.IdOrganizacion, x.IdInvitacion }).HasForeignKey(x => new { x.IdOrganizacion, x.IdInvitacion }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(x => x.IdUsuario).OnDelete(DeleteBehavior.Restrict);
    }
}
