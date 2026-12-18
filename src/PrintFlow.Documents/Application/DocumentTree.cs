using System.Globalization;
using System.Text;

namespace PrintFlow.Documents.Application;

/// <summary>Visitor (spec section 6, pattern 15): an independent traversal over the document tree.</summary>
public interface IDocumentVisitor
{
    void EnterSection(DocumentSection section);
    void LeaveSection(DocumentSection section);
    void Visit(DocumentText text);
    void Visit(DocumentTable table);
}

/// <summary>Composite (spec section 6, pattern 14): component of the confirmation document tree.</summary>
public abstract class DocumentNode
{
    public abstract void Accept(IDocumentVisitor visitor);
}

public sealed class DocumentSection(string title) : DocumentNode
{
    private readonly List<DocumentNode> _children = [];

    public string Title { get; } = title;
    public IReadOnlyList<DocumentNode> Children => _children;

    public DocumentSection Add(DocumentNode child)
    {
        _children.Add(child);
        return this;
    }

    public override void Accept(IDocumentVisitor visitor)
    {
        visitor.EnterSection(this);
        foreach (var child in _children)
        {
            child.Accept(visitor);
        }

        visitor.LeaveSection(this);
    }
}

public sealed class DocumentText(string label, string? value, bool required = false) : DocumentNode
{
    public string Label { get; } = label;
    public string? Value { get; } = value;
    public bool Required { get; } = required;

    public override void Accept(IDocumentVisitor visitor) => visitor.Visit(this);
}

public sealed class DocumentTable(
    string name,
    IReadOnlyList<string> headers,
    IReadOnlyList<IReadOnlyList<string>> rows,
    bool required = false) : DocumentNode
{
    public string Name { get; } = name;
    public IReadOnlyList<string> Headers { get; } = headers;
    public IReadOnlyList<IReadOnlyList<string>> Rows { get; } = rows;
    public bool Required { get; } = required;

    public override void Accept(IDocumentVisitor visitor) => visitor.Visit(this);
}

/// <summary>Builds the document tree from the fixed order snapshot model.</summary>
public static class DocumentTreeBuilder
{
    public static DocumentSection Build(OrderDocumentModel model)
    {
        var culture = CultureInfo.InvariantCulture;
        string Money(decimal amount) => $"{amount.ToString("0.00", culture)} {model.Currency}";

        var root = new DocumentSection("Order confirmation")
            .Add(new DocumentText("Number", model.Number, required: true))
            .Add(new DocumentText("Status", model.Status, required: true))
            .Add(new DocumentText("Currency", model.Currency, required: true))
            .Add(new DocumentText("Submitted", model.SubmittedAt?.ToString("u", culture), required: true));

        var rows = model.Items
            .Select(i => (IReadOnlyList<string>)
            [
                i.ProductName,
                i.MaterialCode,
                i.FormatCode,
                i.PrintMode,
                i.Quantity.ToString(culture),
                i.FoldCount?.ToString(culture) ?? "-",
                string.Join(", ", i.Services),
                Money(i.Total)
            ])
            .ToArray();

        root.Add(new DocumentSection("Items").Add(new DocumentTable(
            "Items",
            ["Product", "Material", "Format", "Print mode", "Quantity", "Folds", "Services", "Total"],
            rows,
            required: true)));

        root.Add(new DocumentSection("Totals")
            .Add(new DocumentText("Subtotal", Money(model.Subtotal), required: true))
            .Add(new DocumentText("Discount", Money(-model.Discount), required: true))
            .Add(new DocumentText("Urgency fee", Money(model.UrgencyFee), required: true))
            .Add(new DocumentText("Delivery fee", Money(model.DeliveryFee), required: true))
            .Add(new DocumentText("Total", Money(model.Total), required: true)));

        return root;
    }
}

/// <summary>Visitor 1: lists required fields that are empty, as section paths.</summary>
public sealed class RequiredFieldsVisitor : IDocumentVisitor
{
    private readonly Stack<string> _path = new();
    private readonly List<string> _missing = [];

    public IReadOnlyList<string> MissingFields => _missing;

    public void EnterSection(DocumentSection section) => _path.Push(section.Title);

    public void LeaveSection(DocumentSection section) => _path.Pop();

    public void Visit(DocumentText text)
    {
        if (text.Required && string.IsNullOrWhiteSpace(text.Value))
        {
            _missing.Add(PathTo(text.Label));
        }
    }

    public void Visit(DocumentTable table)
    {
        if (table.Required && table.Rows.Count == 0)
        {
            _missing.Add(PathTo(table.Name));
        }
    }

    private string PathTo(string name) => string.Join(" / ", _path.Reverse().Append(name));
}

/// <summary>Visitor 2: extracts the document as indented plain text.</summary>
public sealed class TextExtractionVisitor : IDocumentVisitor
{
    private readonly StringBuilder _text = new();
    private int _depth;

    public string Text => _text.ToString();

    public void EnterSection(DocumentSection section)
    {
        _text.Append(Indent()).AppendLine(section.Title);
        _depth++;
    }

    public void LeaveSection(DocumentSection section) => _depth--;

    public void Visit(DocumentText text) =>
        _text.Append(Indent()).Append(text.Label).Append(": ").AppendLine(text.Value ?? "");

    public void Visit(DocumentTable table)
    {
        _text.Append(Indent()).AppendLine(string.Join(" | ", table.Headers));
        foreach (var row in table.Rows)
        {
            _text.Append(Indent()).AppendLine(string.Join(" | ", row));
        }
    }

    private string Indent() => new(' ', _depth * 2);
}

/// <summary>Plain-text renderer: the tree traversed by <see cref="TextExtractionVisitor"/>.</summary>
public sealed class TextDocumentRenderer : IDocumentRenderer
{
    public string ContentType => "text/plain; charset=utf-8";
    public string FileExtension => "txt";

    public Task<byte[]> RenderAsync(OrderDocumentModel model, CancellationToken ct = default)
    {
        var visitor = new TextExtractionVisitor();
        DocumentTreeBuilder.Build(model).Accept(visitor);
        return Task.FromResult(Encoding.UTF8.GetBytes(visitor.Text));
    }
}

/// <summary>Factory Method subclass (pattern 2) selecting the plain-text renderer.</summary>
public sealed class TextDocumentExportService : DocumentExportService
{
    protected override IDocumentRenderer CreateRenderer() => new TextDocumentRenderer();
}
