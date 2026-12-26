using System.Text.Json.Serialization;

namespace QingTie.Models;

public sealed class PaletteItem
{
    public PaletteItem(Snippet snippet, int index)
    {
        Snippet = snippet;
        Index = index;
    }

    public Snippet Snippet { get; }
    public int Index { get; }
    public string IndexLabel => Index.ToString();
    public string Title => Snippet.Title;
    public string Preview => Snippet.PreviewText;
}
