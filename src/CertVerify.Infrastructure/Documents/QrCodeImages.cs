using CertVerify.Application.Certificates.Documents;
using QRCoder;

namespace CertVerify.Infrastructure.Documents;

internal sealed class QrCodeImages : IQrCodeImages
{
    public byte[] Png(string content, int minSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minSize, 1);

        using var data = QRCodeGenerator.GenerateQrCode(content, QRCodeGenerator.ECCLevel.M);
        // The module matrix already holds the 4-module quiet zone on each side that scanners need.
        var modules = data.ModuleMatrix.Count;
        var pixelsPerModule = (minSize + modules - 1) / modules;
        return new PngByteQRCode(data).GetGraphic(pixelsPerModule);
    }
}
