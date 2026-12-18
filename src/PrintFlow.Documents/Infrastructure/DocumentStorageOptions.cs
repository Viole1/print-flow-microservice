namespace PrintFlow.Documents.Infrastructure;

public sealed class DocumentStorageOptions
{
    public const string SectionName = "DocumentStorage";

    /// <summary>Root directory for rendered order documents; not under any public web root (spec NFR-07).</summary>
    public string RootPath { get; set; } = "documents";
}

