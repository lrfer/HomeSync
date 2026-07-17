using System;

namespace HomeSync.Api.Helpers;

/// <summary>
/// Validação por assinatura (magic bytes) dos uploads de imagem para OCR — R19-B3:
/// os endpoints aceitavam qualquer arquivo (≤10MB) e o encaminhavam ao Gemini como
/// image/jpeg. Content-Type é declarado pelo cliente e não é confiável; a assinatura
/// binária é a única verificação barata e robusta.
/// </summary>
public static class ImageFileValidator
{
    /// <summary>Formatos aceitos: JPEG, PNG e WebP.</summary>
    public static bool IsSupportedImage(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12) return false;

        // JPEG: FF D8 FF
        if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return true;

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
            bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A) return true;

        // WebP: "RIFF" .... "WEBP"
        if (bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F' &&
            bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P') return true;

        return false;
    }
}
