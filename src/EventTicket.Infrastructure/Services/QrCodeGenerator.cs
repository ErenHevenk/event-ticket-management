using EventTicket.Application.Common.Interfaces;
using QRCoder;

namespace EventTicket.Infrastructure.Services;

/// <summary>
/// Renders a QR payload to PNG bytes. PngByteQRCode is used rather than the bitmap
/// renderers so nothing here depends on System.Drawing or on a Windows-only graphics stack.
/// </summary>
public sealed class QrCodeGenerator : IQrCodeGenerator
{
    /// <summary>
    /// Error correction level Q recovers about 25% of the symbol, which is what makes a code
    /// still scan off a phone screen at an angle in a badly lit corridor.
    /// </summary>
    private const QRCodeGenerator.ECCLevel CorrectionLevel = QRCoder.QRCodeGenerator.ECCLevel.Q;

    private const int PixelsPerModule = 10;

    public string ToPngDataUri(string payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);

        using var generator = new QRCoder.QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, CorrectionLevel);

        var png = new PngByteQRCode(data).GetGraphic(PixelsPerModule);

        return $"data:image/png;base64,{Convert.ToBase64String(png)}";
    }
}
