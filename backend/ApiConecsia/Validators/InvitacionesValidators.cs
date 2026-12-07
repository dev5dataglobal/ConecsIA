using ApiConecsia.Services;
using ConecsIA.Application.DTOs;
using FluentValidation;

namespace ApiConecsia.Validators;

/// <summary>
/// Validaciones estructurales de las invitaciones (RF-12). Estado, vigencia, alcance y permisos los valida el servidor en el
/// controlador y en <see cref="ReglasInvitacion"/>.
/// </summary>
public sealed class RechazoInvitacionValidator : AbstractValidator<RechazoInvitacionEntrada>
{
    public RechazoInvitacionValidator() => RuleFor(x => x.Motivo).MaximumLength(500).WithMessage("El motivo admite máximo 500 caracteres.");
}

public sealed class ReporteInconsistenciasValidator : AbstractValidator<ReporteInconsistenciasEntrada>
{
    public ReporteInconsistenciasValidator()
    {
        RuleFor(x => x.Items).NotEmpty().WithMessage("Selecciona al menos un dato que no corresponda.");
        RuleFor(x => x.Items).Must(i => i.Count <= ReglasInvitacion.Campos.Length).WithMessage("Hay más datos reportados que campos en la invitación.");
        RuleFor(x => x.Items).Must(i => i.Select(x => x.Campo).Distinct().Count() == i.Count).WithMessage("Cada dato se reporta una sola vez.");
        RuleForEach(x => x.Items).ChildRules(i =>
        {
            i.RuleFor(x => x.Campo).Must(c => c is not null && ReglasInvitacion.Campos.Contains(c)).WithMessage("El dato reportado no es válido.");
            i.RuleFor(x => x.ValorCorrecto).NotEmpty().WithMessage("Indica el dato correcto o una observación para cada dato reportado.")
                .MaximumLength(500).WithMessage("Cada dato correcto u observación admite máximo 500 caracteres.");
        });
        RuleFor(x => x.Comentario).MaximumLength(1000).WithMessage("El comentario admite máximo 1000 caracteres.");
    }
}

public sealed class CorreccionInvitacionValidator : AbstractValidator<CorreccionInvitacionEntrada>
{
    public CorreccionInvitacionValidator()
    {
        RuleFor(x => x.Motivo).MaximumLength(500);
        RuleFor(x => x.Observacion).MaximumLength(1000);
        RuleFor(x => x.HoraFin).GreaterThan(x => x.HoraInicio).When(x => x.HoraInicio is not null && x.HoraFin is not null)
            .WithMessage("La hora de finalización debe ser posterior a la de inicio.");
        RuleFor(x => x.IdSede).GreaterThan(0).When(x => x.IdSede is not null);
        RuleFor(x => x.IdArea).GreaterThan(0).When(x => x.IdArea is not null);
        RuleFor(x => x.IdMembresiaResponsable).GreaterThan(0).When(x => x.IdMembresiaResponsable is not null);
    }
}

public sealed class ObservacionInvitacionValidator : AbstractValidator<ObservacionInvitacionEntrada>
{
    public ObservacionInvitacionValidator() => RuleFor(x => x.Observacion).MaximumLength(1000);
}
