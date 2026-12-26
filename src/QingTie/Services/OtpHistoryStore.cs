using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using QingTie.Models;

namespace QingTie.Services;

/// <summary>Locally persisted OTP history. The user explicitly opted in to keeping codes.</summary>
public sealed class OtpHistoryStore
{
    public const int MaxEntries = 200;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _gate = new();
    private readonly string _filePath;
    private List<OtpHistoryEntry> _entries = new();

    public OtpHistoryStore(string directoryPath)
    {
        _filePath = Path.Combine(directoryPath, "otp-history.json");
        Load();
    }

    public string FilePath => _filePath;
    public event Action? Changed;

    public IReadOnlyList<OtpHistoryEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToList();
            }
        }
    }

    public void Add(OtpHistoryEntry entry)
    {
        lock (_gate)
        {
            _entries.Insert(0, entry);
            _entries = _entries.OrderByDescending(item => item.ReceivedAt).ToList();
            if (_entries.Count > MaxEntries)
            {
                _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
            }

            SaveLocked();
        }

        Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            SaveLocked();
        }

        Changed?.Invoke();
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return;
            }

            var json = File.ReadAllText(_filePath, Encoding.UTF8);
            var loaded = JsonSerializer.Deserialize<List<OtpHistoryEntry>>(json, JsonOptions);
            if (loaded is not null)
            {
                _entries = loaded
                    .OrderByDescending(entry => entry.ReceivedAt)
                    .Take(MaxEntries)
                    .ToList();
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _entries = new List<OtpHistoryEntry>();
        }
    }

    private void SaveLocked()
    {
        try
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(_entries, JsonOptions);
            var tempPath = _filePath + ".tmp";
            File.WriteAllText(tempPath, json, new UTF8Encoding(false));
            File.Move(tempPath, _filePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            AppLog.Warn("保存验证码记录失败：" + ex.Message);
        }
    }
}
