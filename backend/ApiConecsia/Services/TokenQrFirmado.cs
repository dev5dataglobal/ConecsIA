using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ApiConecsia.Helpers;
using Microsoft.Extensions.Options;

namespace ApiConecsia.Services;

/// <summary>Sección «Qr». <see cref="ClaveMaestra"/> (≥ 32 caracteres) de la que se deriva la clave de cada organización.</summary>
public sealed class QrOptions
{
    public string ClaveMaestra { get; set; } = string.Empty;
}

/// <summary>
/// Token QR firmado (ADR-010, propuesta): <c>base64url(carga).base64url(HMAC-SHA256)</c>. La carga lleva solo identificadores
/// (accessId, tenantId, jti, emisión), nunca datos personales. La clave de cada organización se deriva con HKDF de la clave
/// maestra, así que un token firmado para una organización no verifica con la de otra. La firma sola no basta: el servidor
/// además exige que el hash del token esté activo en <c>token_qr</c> (así se revoca).
/// </summary>
public sealed class TokenQrFirmado
{
    public sealed record Carga(int IdAutorizacion, int IdOrganizacion, Guid Jti, DateTime EmitidoEn);

    private readonly byte[] _maestra;

    public TokenQrFirmado(IOptions<QrOptions> opciones, IConfiguration configuracion, IHostEnvironment entorno)
    {
        var clave = opciones.Value.ClaveMaestra;
        if (string.IsNullOrWhiteSpace(clave))
        {
            // Solo en desarrollo y pruebas se deriva de la clave JWT; en cualquier otro entorno es obligatoria.
            if (!entorno.IsDevelopment())
                throw new InvalidOperationException("Qr:ClaveMaestra no está configurada (mínimo 32 caracteres).");
            clave = "qr-desarrollo|" + configuracion["JWT:Key"];
        }
        if (clave.Length < 32) throw new InvalidOperationException("Qr:ClaveMaestra debe tener al menos 32 caracteres.");
        _maestra = Encoding.UTF8.GetBytes(clave);
    }

    private byte[] ClaveDe(int idOrganizacion) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, _maestra, 32, salt: null, info: Encoding.UTF8.GetBytes($"conecsia-qr-v1:{idOrganizacion}"));

    public string Firmar(Carga carga)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["a"] = carga.IdAutorizacion, ["t"] = carga.IdOrganizacion, ["j"] = carga.Jti.ToString("N"),
            ["i"] = new DateTimeOffset(DateTime.SpecifyKind(carga.EmitidoEn, DateTimeKind.Utc)).ToUnixTimeSeconds(),
        });
        var cuerpo = Base64Url(json);
        return $"{cuerpo}.{Base64Url(HMACSHA256.HashData(ClaveDe(carga.IdOrganizacion), Encoding.ASCII.GetBytes(cuerpo)))}";
    }

    /// <summary>Verifica formato y firma. Devuelve null ante cualquier defecto (sin detallar cuál).</summary>
    public Carga? Verificar(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 512) return null;
        var partes = token.Split('.');
        if (partes.Length != 2) return null;
        try
        {
            using var doc = JsonDocument.Parse(DeBase64Url(partes[0]));
            var raiz = doc.RootElement;
            var carga = new Carga(
                raiz.GetProperty("a").GetInt32(), raiz.GetProperty("t").GetInt32(),
                Guid.ParseExact(raiz.GetProperty("j").GetString()!, "N"),
                DateTimeOffset.FromUnixTimeSeconds(raiz.GetProperty("i").GetInt64()).UtcDateTime);
            var esperada = HMACSHA256.HashData(ClaveDe(carga.IdOrganizacion), Encoding.ASCII.GetBytes(partes[0]));
            return CryptographicOperations.FixedTimeEquals(esperada, DeBase64Url(partes[1])) ? carga : null;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    public static string Hash(string token) => TokensSeguros.Hash(token);

    private static string Base64Url(byte[] datos) => Convert.ToBase64String(datos).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] DeBase64Url(string texto)
    {
        var s = texto.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}
