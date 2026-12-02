using System.ComponentModel.DataAnnotations;

namespace ConecsIA.Application.DTOs;

public sealed class SolicitarRecuperacionDto
{
    [Required(ErrorMessage = "El correo electrónico es obligatorio."), MaxLength(320, ErrorMessage = "El correo electrónico es demasiado largo.")]
    [RegularExpression(@"^\s*[^@\s]+@[^@\s]+\.[^@\s]+\s*$", ErrorMessage = "Ingresa un correo electrónico con formato válido.")]
    public string Correo { get; set; } = string.Empty;
}

public sealed class ValidarEnlaceRecuperacionDto
{
    [Required(ErrorMessage = "El enlace de recuperación no es válido."), MaxLength(200)]
    public string Token { get; set; } = string.Empty;
}

public sealed class RestablecerContrasenaDto
{
    [Required(ErrorMessage = "El enlace de recuperación no es válido."), MaxLength(200)]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "La nueva contraseña es obligatoria."), MaxLength(128, ErrorMessage = "La contraseña no puede superar 128 caracteres.")]
    public string NuevaContrasena { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirma la nueva contraseña.")]
    public string ConfirmacionContrasena { get; set; } = string.Empty;
}
