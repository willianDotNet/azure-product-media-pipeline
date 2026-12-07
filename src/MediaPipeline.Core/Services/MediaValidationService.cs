namespace MediaPipeline.Core.Services;

public sealed record MediaValidationResult(bool IsValid, string? ErrorMessage = null)
{
    public static MediaValidationResult Success() => new(true);
    public static MediaValidationResult Failure(string error) => new(false, error);
}

/// <summary>
/// Validates uploaded product media for allowed MIME types, file size bounds, and basic magic-byte signatures.
/// </summary>
public sealed class MediaValidationService
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png",
        "image/jpeg",
        "image/webp",
        "image/svg+xml"
    };

    public MediaValidationResult ValidateUpload(string fileName, string contentType, byte[] content)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return MediaValidationResult.Failure("File name is required.");
        }

        if (content.Length == 0)
        {
            return MediaValidationResult.Failure("Uploaded file is empty (0 bytes).");
        }

        if (content.Length > MaxFileSizeBytes)
        {
            return MediaValidationResult.Failure(
                $"File size ({content.Length} bytes) exceeds maximum allowed limit of {MaxFileSizeBytes} bytes (10 MB).");
        }

        if (!AllowedContentTypes.Contains(contentType))
        {
            return MediaValidationResult.Failure(
                $"Unsupported content type '{contentType}'. Allowed types: {string.Join(", ", AllowedContentTypes)}.");
        }

        if (!HasValidSignature(contentType, content))
        {
            return MediaValidationResult.Failure(
                $"File content does not match declared MIME type '{contentType}'.");
        }

        return MediaValidationResult.Success();
    }

    private static bool HasValidSignature(string contentType, byte[] bytes)
    {
        if (contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
        {
            // PNG signature: 89 50 4E 47 0D 0A 1A 0A
            return bytes.Length >= 8
                && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
                && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A;
        }

        if (contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            // JPEG SOI: FF D8 FF
            return bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        }

        if (contentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase))
        {
            // RIFF....WEBP
            return bytes.Length >= 12
                && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F'
                && bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P';
        }

        if (contentType.Equals("image/svg+xml", StringComparison.OrdinalIgnoreCase))
        {
            var head = System.Text.Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 512));
            return head.Contains("<svg", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
}
