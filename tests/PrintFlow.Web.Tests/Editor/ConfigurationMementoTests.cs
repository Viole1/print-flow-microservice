using PrintFlow.Services;

namespace PrintFlow.Web.Tests.Editor;

public sealed class ConfigurationMementoTests
{
    private static readonly Guid VariantA = Guid.NewGuid();
    private static readonly Guid VariantB = Guid.NewGuid();
    private static readonly Guid Lamination = Guid.NewGuid();

    private static (ItemConfigurationEditor Editor, ConfigurationHistory History) Start()
    {
        var editor = new ItemConfigurationEditor { VariantId = VariantA, Quantity = 100 };
        var history = new ConfigurationHistory();
        history.Reset(editor);
        return (editor, history);
    }

    [Fact]
    public void Undo_RestoresPreviousQuantity()
    {
        var (editor, history) = Start();

        editor.Quantity = 500;
        history.Commit(editor);
        var undone = history.Undo(editor);

        Assert.True(undone);
        Assert.Equal(100, editor.Quantity);
    }

    [Fact]
    public void Memento_IsNotAffectedByLaterEditorChanges()
    {
        var (editor, _) = Start();
        var memento = editor.CreateMemento();

        editor.ServiceIds.Add(Lamination);

        Assert.Empty(memento.ServiceIds);
    }

    [Fact]
    public void Undo_RestoresRemovedServices()
    {
        var (editor, history) = Start();
        editor.ServiceIds.Add(Lamination);
        history.Commit(editor);

        editor.ServiceIds.Clear();
        history.Commit(editor);
        history.Undo(editor);

        Assert.Contains(Lamination, editor.ServiceIds);
    }

    [Fact]
    public void Undo_StepsBackThroughSeveralEdits()
    {
        var (editor, history) = Start();

        editor.Quantity = 200;
        history.Commit(editor);
        editor.VariantId = VariantB;
        history.Commit(editor);

        history.Undo(editor);
        Assert.Equal(VariantA, editor.VariantId);
        Assert.Equal(200, editor.Quantity);

        history.Undo(editor);
        Assert.Equal(100, editor.Quantity);
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void Commit_WithoutChange_DoesNotAddUndoStep()
    {
        var (editor, history) = Start();

        history.Commit(editor);

        Assert.False(history.CanUndo);
        Assert.False(history.Undo(editor));
    }

    [Fact]
    public void Reset_DiscardsEarlierHistory()
    {
        var (editor, history) = Start();
        editor.Quantity = 300;
        history.Commit(editor);

        history.Reset(editor);

        Assert.False(history.CanUndo);
    }
}
