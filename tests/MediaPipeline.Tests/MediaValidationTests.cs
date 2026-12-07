using System.Text;
using MediaPipeline.Core.Services;

namespace MediaPipeline.Tests;

public sealed class MediaValidationTests
{
    private readonly MediaValidationService _sut = new();

    [Fact]
    public void ValidateUpload_AcceptsValidSvg()
    {
        var svgBytes = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100\" height=\"100\"></svg>");
        var result = _sut.ValidateUpload("sneaker.svg", "image/svg+xml", svgBytes);

        Assert.True(result.IsValid);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public void ValidateUpload_AcceptsValidPngSignature()
    {
        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01 };
        var result = _sut.ValidateUpload("shoe.png", "image/png", pngBytes);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateUpload_RejectsEmptyFile()
    {
        var result = _sut.ValidateUpload("empty.png", "image/png", []);

        Assert.False(result.IsValid);
        Assert.Contains("empty", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateUpload_RejectsFileExceedingMaxSize()
    {
        var oversized = new byte[MediaValidationService.MaxFileSizeBytes + 1];
        var result = _sut.ValidateUpload("huge.png", "image/png", oversized);

        Assert.False(result.IsValid);
        Assert.Contains("exceeds", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateUpload_RejectsDisallowedMimeType()
    {
        var pdfBytes = Encoding.UTF8.GetBytes("%PDF-1.4");
        var result = _sut.ValidateUpload("catalog.pdf", "application/pdf", pdfBytes);

        Assert.False(result.IsValid);
        Assert.Contains("Unsupported content type", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateUpload_RejectsSpoofedMimeSignature()
    {
        var fakePng = Encoding.UTF8.GetBytes("not a real png");
        var result = _sut.ValidateUpload("fake.png", "image/png", fakePng);

        Assert.False(result.IsValid);
        Assert.Contains("MIME type", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }
}
