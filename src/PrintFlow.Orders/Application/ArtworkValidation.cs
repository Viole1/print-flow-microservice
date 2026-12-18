namespace PrintFlow.Orders.Application;

public static class ArtworkValidation
{
    public const long MaxSizeBytes = 10 * 1024 * 1024; // 10 MiB
    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();

    public static bool HasPdfExtension(string fileName) =>
        fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

    public static bool HasPdfContentType(string? contentType) =>
        string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase);

    public static bool HasPdfSignature(ReadOnlySpan<byte> header) =>
        header.Length >= PdfSignature.Length && header[..PdfSignature.Length].SequenceEqual(PdfSignature);
}
