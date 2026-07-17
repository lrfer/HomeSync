using FluentAssertions;
using HomeSync.Api.Helpers;

namespace HomeSync.Api.Tests.Helpers;

// R19-B3: os endpoints de OCR validam a assinatura binária (magic bytes) do upload antes
// de encaminhar ao Gemini — Content-Type é declarado pelo cliente e não é confiável.
public class ImageFileValidatorTests
{
    private static byte[] ComCabecalho(byte[] cabecalho)
    {
        var bytes = new byte[16];
        cabecalho.CopyTo(bytes, 0);
        return bytes;
    }

    [Fact]
    public void Jpeg_EhAceito()
    {
        var jpeg = ComCabecalho(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 });
        ImageFileValidator.IsSupportedImage(jpeg).Should().BeTrue();
    }

    [Fact]
    public void Png_EhAceito()
    {
        var png = ComCabecalho(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        ImageFileValidator.IsSupportedImage(png).Should().BeTrue();
    }

    [Fact]
    public void Webp_EhAceito()
    {
        var webp = ComCabecalho(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x10, 0x00, 0x00, 0x00, (byte)'W', (byte)'E', (byte)'B', (byte)'P' });
        ImageFileValidator.IsSupportedImage(webp).Should().BeTrue();
    }

    [Fact]
    public void Pdf_EhRejeitado()
    {
        var pdf = ComCabecalho(new byte[] { (byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-' });
        ImageFileValidator.IsSupportedImage(pdf).Should().BeFalse();
    }

    [Fact]
    public void ExecutavelWindows_EhRejeitado()
    {
        var exe = ComCabecalho(new byte[] { (byte)'M', (byte)'Z' });
        ImageFileValidator.IsSupportedImage(exe).Should().BeFalse();
    }

    [Fact]
    public void ArquivoMuitoCurto_EhRejeitado()
    {
        ImageFileValidator.IsSupportedImage(new byte[] { 0xFF, 0xD8, 0xFF }).Should().BeFalse();
    }

    [Fact]
    public void ArquivoVazio_EhRejeitado()
    {
        ImageFileValidator.IsSupportedImage(System.Array.Empty<byte>()).Should().BeFalse();
    }
}
