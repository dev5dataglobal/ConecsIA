using QRCoder;

namespace ApiConecsia.Services;

/// <summary>Genera el QR como PNG en el servidor (sin System.Drawing: funciona en Linux/Docker). Corrección de error nivel Q.</summary>
public static class GeneradorQr
{
    public static byte[] Png(string contenido, int pixelesPorModulo = 10)
    {
        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(contenido, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(datos).GetGraphic(pixelesPorModulo);
    }
}
