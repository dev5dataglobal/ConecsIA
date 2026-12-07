using ApiConecsia.Services;
using ConecsIA.Application.DTOs;
using FluentValidation;

namespace ApiConecsia.Validators;

/// <summary>Valida la marca de la organización. Los colores solo admiten #RRGGBB: se incrustan en CSS del correo y del carnet.</summary>
public sealed class MarcaOrganizacionValidator : AbstractValidator<MarcaOrganizacionDto>
{
    public static readonly string[] Idiomas = ["es-CO"];

    public MarcaOrganizacionValidator()
    {
        RuleFor(x => x.ColorPrimario).Must(MarcaService.ColorValido).WithMessage("El color primario debe tener el formato #RRGGBB.");
        RuleFor(x => x.ColorSecundario).Must(MarcaService.ColorValido).WithMessage("El color secundario debe tener el formato #RRGGBB.");
        RuleFor(x => x.NombreComercial).MaximumLength(150).WithMessage("El nombre comercial admite hasta 150 caracteres.");
        RuleFor(x => x.RemitenteNombre).MaximumLength(150).WithMessage("El nombre del remitente admite hasta 150 caracteres.");
        RuleFor(x => x.RemitenteCorreo).EmailAddress().MaximumLength(254).When(x => !string.IsNullOrWhiteSpace(x.RemitenteCorreo))
            .WithMessage("El correo del remitente no es válido.");
        RuleFor(x => x.PiePagina).MaximumLength(1000).WithMessage("El pie admite hasta 1000 caracteres.");
        RuleFor(x => x.TextoBienvenida).MaximumLength(1000).WithMessage("El texto de bienvenida admite hasta 1000 caracteres.");
        RuleFor(x => x.TextoInstrucciones).MaximumLength(1000).WithMessage("Las instrucciones admiten hasta 1000 caracteres.");
        RuleFor(x => x.Idioma).Must(i => Idiomas.Contains(i)).WithMessage("El idioma no está disponible.");
        RuleFor(x => x.TerminologiaDestino).NotEmpty().MaximumLength(40).WithMessage("Indique cómo se llama el destino (p. ej. Apartamento, Oficina), hasta 40 caracteres.");
        RuleFor(x => x.NotificarCambios).Must(v => v is MarcaService.NotificarNinguno or MarcaService.NotificarReenviar).WithMessage("La opción de notificar cambios no es válida.");
    }
}

/// <summary>Valida la personalización de una sede: mismos límites que la general; los campos vacíos heredan.</summary>
public sealed class MarcaSedeEntradaValidator : AbstractValidator<MarcaSedeEntrada>
{
    public MarcaSedeEntradaValidator()
    {
        RuleFor(x => x.ColorPrimario).Must(MarcaService.ColorValido).When(x => !string.IsNullOrWhiteSpace(x.ColorPrimario))
            .WithMessage("El color primario debe tener el formato #RRGGBB.");
        RuleFor(x => x.ColorSecundario).Must(MarcaService.ColorValido).When(x => !string.IsNullOrWhiteSpace(x.ColorSecundario))
            .WithMessage("El color secundario debe tener el formato #RRGGBB.");
        RuleFor(x => x.NombreComercial).MaximumLength(150).WithMessage("El nombre comercial admite hasta 150 caracteres.");
        RuleFor(x => x.RemitenteNombre).MaximumLength(150).WithMessage("El nombre del remitente admite hasta 150 caracteres.");
        RuleFor(x => x.RemitenteCorreo).EmailAddress().MaximumLength(254).When(x => !string.IsNullOrWhiteSpace(x.RemitenteCorreo))
            .WithMessage("El correo del remitente no es válido.");
        RuleFor(x => x.PiePagina).MaximumLength(1000).WithMessage("El pie admite hasta 1000 caracteres.");
        RuleFor(x => x.TextoBienvenida).MaximumLength(1000).WithMessage("El texto de bienvenida admite hasta 1000 caracteres.");
        RuleFor(x => x.TextoInstrucciones).MaximumLength(1000).WithMessage("Las instrucciones admiten hasta 1000 caracteres.");
        RuleFor(x => x.TerminologiaDestino).MaximumLength(40).WithMessage("El nombre del destino admite hasta 40 caracteres.");
    }
}
