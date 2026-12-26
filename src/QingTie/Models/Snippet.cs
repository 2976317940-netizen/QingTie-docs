using System.ComponentModel;
using System.Text.Json.Serialization;

namespace QingTie.Models;

public sealed class Snippet : INotifyPropertyChanged
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string AccentHex { get; set; } = "#F26A4B";
    public int UseCount { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastUsedAtUtc { get; set; }

    [JsonIgnore]
    public string PreviewText =>
        Content.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();

    [JsonIgnore]
    public string UsageText => UseCount <= 0 ? "尚未使用" : $"已使用 {UseCount} 次";

    public event PropertyChangedEventHandler? PropertyChanged;

    public Snippet Clone() => (Snippet)MemberwiseClone();

    public void NotifyUsageChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UseCount)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UsageText)));
    }
}
