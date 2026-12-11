using SkiaSharp;

namespace GestaoStocksLojaApi.Services;

public class ImagemWatermarkService
{
    private readonly IWebHostEnvironment _env;

    public ImagemWatermarkService(IWebHostEnvironment env)
    {
        _env = env;
    }

    public async Task<string> GuardarComMarcaAguaAsync(IFormFile ficheiro, string subpasta, CancellationToken ct = default)
    {
        if (ficheiro is null || ficheiro.Length == 0)
            throw new ArgumentException("Selecione uma imagem válida.");

        if (ficheiro.Length > 10 * 1024 * 1024)
            throw new ArgumentException("A imagem não pode exceder 10 MB.");

        var extensoesPermitidas = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var ext = Path.GetExtension(ficheiro.FileName).ToLowerInvariant();
        if (!extensoesPermitidas.Contains(ext))
            throw new ArgumentException("Formato inválido. Use JPG, PNG ou WEBP.");

        var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        var pastaDestino = Path.Combine(webRoot, "uploads", subpasta);
        Directory.CreateDirectory(pastaDestino);

        var nomeFicheiro = $"{Guid.NewGuid():N}.jpg";
        var caminhoCompleto = Path.Combine(pastaDestino, nomeFicheiro);

        using var memoryStream = new MemoryStream();
        await ficheiro.CopyToAsync(memoryStream, ct);
        memoryStream.Position = 0;

        using var original = SKBitmap.Decode(memoryStream)
            ?? throw new ArgumentException("Não foi possível descodificar a imagem enviada.");

        // Redimensionar se ultrapassar 1400px mantendo a proporção
        SKBitmap bitmapFinal = original;
        bool foiRedimensionado = false;

        if (original.Width > 1400 || original.Height > 1400)
        {
            float escala = Math.Min(1400f / original.Width, 1400f / original.Height);
            int novaLargura = (int)Math.Round(original.Width * escala);
            int novaAltura = (int)Math.Round(original.Height * escala);

            var info = new SKImageInfo(novaLargura, novaAltura);
            bitmapFinal = original.Resize(info, SKSamplingOptions.Default) ?? original;
            foiRedimensionado = !ReferenceEquals(bitmapFinal, original);
        }

        try
        {
            AplicarMarcaAgua(bitmapFinal);

            using var image = SKImage.FromBitmap(bitmapFinal);
            using var data = image.Encode(SKEncodedImageFormat.Jpeg, 88);
            await using var fileStream = File.OpenWrite(caminhoCompleto);
            data.SaveTo(fileStream);
        }
        finally
        {
            if (foiRedimensionado)
            {
                bitmapFinal.Dispose();
            }
        }

        return $"/uploads/{subpasta}/{nomeFicheiro}";
    }

    private static void AplicarMarcaAgua(SKBitmap bitmap)
    {
        using var canvas = new SKCanvas(bitmap);
        const string textoMarca = "© Liliana & Rui Atelier";

        using var typeface = SKTypeface.FromFamilyName("DejaVu Sans", SKFontStyle.Bold)
                             ?? SKTypeface.Default;

        float tamanhoCentral = Math.Max(22f, bitmap.Width / 16f);
        float tamanhoRodape = Math.Max(14f, bitmap.Width / 34f);

        using var fontCentral = new SKFont(typeface, tamanhoCentral);
        using var fontRodape = new SKFont(typeface, tamanhoRodape);

        // 1. Marca d'água central com sombra suave
        using var paintSombraCentral = new SKPaint
        {
            Color = new SKColor(0, 0, 0, 75),
            IsAntialias = true
        };
        using var paintTextoCentral = new SKPaint
        {
            Color = new SKColor(255, 255, 255, 115),
            IsAntialias = true
        };

        float centroX = bitmap.Width / 2f;
        float centroY = bitmap.Height / 2f;

        canvas.DrawText(textoMarca, centroX + 2f, centroY + 2f, SKTextAlign.Center, fontCentral, paintSombraCentral);
        canvas.DrawText(textoMarca, centroX, centroY, SKTextAlign.Center, fontCentral, paintTextoCentral);

        // 2. Assinatura no canto inferior direito
        using var paintSombraRodape = new SKPaint
        {
            Color = new SKColor(0, 0, 0, 145),
            IsAntialias = true
        };
        using var paintTextoRodape = new SKPaint
        {
            Color = new SKColor(255, 255, 255, 220),
            IsAntialias = true
        };

        float cantoX = bitmap.Width - 18f;
        float cantoY = bitmap.Height - 16f;

        canvas.DrawText(textoMarca, cantoX + 1.5f, cantoY + 1.5f, SKTextAlign.Right, fontRodape, paintSombraRodape);
        canvas.DrawText(textoMarca, cantoX, cantoY, SKTextAlign.Right, fontRodape, paintTextoRodape);
    }
}