using QingTie.Models;

namespace QingTie.Services;

internal static class SnippetUsage
{
    /// <summary>
    /// Updates usage counters and promotes the selected snippet to the front.
    /// The same order is used by the library and the quick-pick palette, and
    /// is persisted with the rest of the snippet data.
    /// </summary>
    public static Snippet MarkUsed(
        IList<Snippet> snippets,
        Snippet snippet,
        DateTime? usedAtUtc = null)
    {
        var index = -1;
        var current = snippet;
        for (var i = 0; i < snippets.Count; i++)
        {
            if (ReferenceEquals(snippets[i], snippet) || snippets[i].Id == snippet.Id)
            {
                index = i;
                current = snippets[i];
                break;
            }
        }

        current.UseCount++;
        current.LastUsedAtUtc = usedAtUtc ?? DateTime.UtcNow;
        current.NotifyUsageChanged();

        if (index > 0)
        {
            snippets.RemoveAt(index);
            snippets.Insert(0, current);
        }

        return current;
    }
}
