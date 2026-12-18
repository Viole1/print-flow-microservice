using PrintFlow.Documents.Application;

namespace PrintFlow.Documents.Tests;

public sealed class DocumentTreeTests
{
    private static OrderDocumentModel Model(string number = "PF-000001", DateTimeOffset? submittedAt = null, int items = 1) => new(
        number,
        "Submitted",
        submittedAt ?? new DateTimeOffset(2026, 10, 22, 12, 0, 0, TimeSpan.Zero),
        "EUR",
        Enumerable.Range(0, items)
            .Select(_ => new OrderDocumentItemModel("Business Card", "Standard", "Card90X50", "SingleSided", 100, null, ["Lamination"], 25.50m))
            .ToArray(),
        25.50m, 0m, 0m, 0m, 25.50m);

    [Fact]
    public void Tree_ContainsNestedSections()
    {
        var root = DocumentTreeBuilder.Build(Model());

        var sections = root.Children.OfType<DocumentSection>().Select(s => s.Title).ToArray();
        Assert.Equal(["Items", "Totals"], sections);
        Assert.Contains(root.Children.OfType<DocumentSection>().First().Children, c => c is DocumentTable);
    }

    [Fact]
    public void TextExtraction_ListsEveryNodeInOrderWithIndentation()
    {
        var visitor = new TextExtractionVisitor();

        DocumentTreeBuilder.Build(Model()).Accept(visitor);

        var lines = visitor.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();
        Assert.Equal("Order confirmation", lines[0]);
        Assert.Equal("  Number: PF-000001", lines[1]);
        Assert.Contains("  Items", lines);
        Assert.Contains("    Business Card | Standard | Card90X50 | SingleSided | 100 | - | Lamination | 25.50 EUR", lines);
        Assert.Equal("    Total: 25.50 EUR", lines[^1]);
    }

    [Fact]
    public void RequiredFields_CompleteDocument_HasNoMissingFields()
    {
        var visitor = new RequiredFieldsVisitor();

        DocumentTreeBuilder.Build(Model()).Accept(visitor);

        Assert.Empty(visitor.MissingFields);
    }

    [Fact]
    public void RequiredFields_ReportsEmptyFieldsWithSectionPath()
    {
        var visitor = new RequiredFieldsVisitor();

        DocumentTreeBuilder.Build(Model() with { Number = "", SubmittedAt = null, Items = [] }).Accept(visitor);

        Assert.Equal(
            ["Order confirmation / Number", "Order confirmation / Submitted", "Order confirmation / Items / Items"],
            visitor.MissingFields);
    }

    [Fact]
    public async Task TextRenderer_ProducesPlainTextBytes()
    {
        var renderer = new TextDocumentRenderer();

        var bytes = await renderer.RenderAsync(Model());

        Assert.Equal("txt", renderer.FileExtension);
        Assert.StartsWith("Order confirmation", System.Text.Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public async Task TextExportService_FactoryMethodSelectsTextRenderer()
    {
        var rendered = await new TextDocumentExportService().ExportAsync(Model());

        Assert.StartsWith("text/plain", rendered.ContentType);
        Assert.Equal("txt", rendered.FileExtension);
    }
}
