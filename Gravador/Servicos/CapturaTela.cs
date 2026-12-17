using System.Runtime.InteropServices;
using Windows.Graphics;

namespace Gravador.Servicos;

internal sealed record FotoTela(byte[] Pixels, int Largura, int Altura);

// Foto estática do monitor (BGRA, de cima para baixo) usada como fundo congelado na seleção da área.
internal static class CapturaTela
{
    public static FotoTela Capturar(RectInt32 area)
    {
        var telaDc = NativeMethods.GetDC(0);
        var memoriaDc = NativeMethods.CreateCompatibleDC(telaDc);
        var cabecalho = new NativeMethods.BITMAPINFOHEADER
        {
            biSize = (uint)Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
            biWidth = area.Width,
            biHeight = -area.Height, // negativo = linhas de cima para baixo, como o WriteableBitmap espera
            biPlanes = 1,
            biBitCount = 32,
        };
        var bitmap = NativeMethods.CreateDIBSection(memoriaDc, ref cabecalho, 0, out var bits, 0, 0);
        var anterior = NativeMethods.SelectObject(memoriaDc, bitmap);
        try
        {
            NativeMethods.BitBlt(memoriaDc, 0, 0, area.Width, area.Height, telaDc, area.X, area.Y,
                NativeMethods.SRCCOPY | NativeMethods.CAPTUREBLT);

            var pixels = new byte[area.Width * area.Height * 4];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            // O BitBlt deixa o canal alfa zerado: a imagem ficaria transparente.
            for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
            return new FotoTela(pixels, area.Width, area.Height);
        }
        finally
        {
            NativeMethods.SelectObject(memoriaDc, anterior);
            NativeMethods.DeleteObject(bitmap);
            NativeMethods.DeleteDC(memoriaDc);
            NativeMethods.ReleaseDC(0, telaDc);
        }
    }
}
