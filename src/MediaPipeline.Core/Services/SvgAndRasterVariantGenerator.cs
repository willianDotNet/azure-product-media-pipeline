using System.Text;
using System.Text.RegularExpressions;
using MediaPipeline.Core.Abstractions;
using MediaPipeline.Core.Domain;

namespace MediaPipeline.Core.Services;

/// <summary>
/// Pure-.NET variant generator that produces Thumbnail (200x200), Catalog (800x800),
/// and Storefront (1600x1600) variants without native OS imaging dependencies.
/// </summary>
public sealed partial class SvgAndRasterVariantGenerator : IMediaVariantGenerator
{
    private static readonly (MediaVariantType Type, int Width, int Height)[] VariantSpecs =
    [
        (MediaVariantType.Thumbnail, 200, 200),
        (MediaVariantType.Catalog, 800, 800),
        (MediaVariantType.Storefront, 1600, 1600)
    ];

    public Task<IReadOnlyList<GeneratedVariantContent>> GenerateVariantsAsync(
        byte[] originalBytes,
        string contentType,
        string originalFileName,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var results = new List<GeneratedVariantContent>(VariantSpecs.Length);

        foreach (var (variantType, width, height) in VariantSpecs)
        {
            byte[] variantBytes;
            string variantContentType;
            string extension;

            if (contentType.Equals("image/svg+xml", StringComparison.OrdinalIgnoreCase))
            {
                var svgText = Encoding.UTF8.GetString(originalBytes);
                var scaledSvg = ScaleSvg(svgText, width, height, variantType);
                variantBytes = Encoding.UTF8.GetBytes(scaledSvg);
                variantContentType = "image/svg+xml";
                extension = "svg";
            }
            else
            {
                var base64 = Convert.ToBase64String(originalBytes);
                var wrappedSvg = $"""
                    <svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">
                      <rect width="{width}" height="{height}" fill="#f8fafc"/>
                      <image href="data:{contentType};base64,{base64}" width="{width}" height="{height}" preserveAspectRatio="xMidYMid meet"/>
                      <text x="12" y="{height - 12}" font-family="sans-serif" font-size="14" fill="#64748b">{variantType} {width}x{height}</text>
                    </svg>
                    """;
                variantBytes = Encoding.UTF8.GetBytes(wrappedSvg);
                variantContentType = "image/svg+xml";
                extension = "svg";
            }

            results.Add(new GeneratedVariantContent(
                variantType,
                width,
                height,
                variantContentType,
                extension,
                variantBytes));
        }

        return Task.FromResult<IReadOnlyList<GeneratedVariantContent>>(results);
    }

    private static string ScaleSvg(string svgText, int width, int height, MediaVariantType variantType)
    {
        var updated = WidthAttrRegex().Replace(svgText, $"width=\"{width}\"", 1);
        updated = HeightAttrRegex().Replace(updated, $"height=\"{height}\"", 1);

        if (!updated.Contains("data-variant=", StringComparison.OrdinalIgnoreCase))
        {
            updated = updated.Replace("<svg", $"<svg data-variant=\"{variantType.ToString().ToLowerInvariant()}\"", StringComparison.OrdinalIgnoreCase);
        }

        return updated;
    }

    [GeneratedRegex(@"width\s*=\s*""[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex WidthAttrRegex();

    [GeneratedRegex(@"height\s*=\s*""[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex HeightAttrRegex();
}
