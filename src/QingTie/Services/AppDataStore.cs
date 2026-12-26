using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using QingTie.Models;

namespace QingTie.Services;

public sealed class AppDataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public AppDataStore(string directoryPath)
    {
        DirectoryPath = directoryPath;
        FilePath = Path.Combine(directoryPath, "data.json");
        Load();
    }

    public string DirectoryPath { get; }
    public string FilePath { get; }
    public AppData Data { get; private set; } = new();
    public bool HadLoadError { get; private set; }
    public string? LoadErrorMessage { get; private set; }
    public string? BackupPath { get; private set; }

    public void Load()
    {
        HadLoadError = false;
        LoadErrorMessage = null;
        BackupPath = null;

        if (!File.Exists(FilePath))
        {
            Data = new AppData();
            return;
        }

        try
        {
            var json = File.ReadAllText(FilePath, Encoding.UTF8);
            Data = JsonSerializer.Deserialize<AppData>(json, JsonOptions) ?? new AppData();
            MigrateLegacySettings(json);
            Normalize();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            HadLoadError = true;
            LoadErrorMessage = ex.Message;
            try
            {
                var backupName = $"data.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json";
                BackupPath = Path.Combine(DirectoryPath, backupName);
                File.Copy(FilePath, BackupPath, overwrite: true);
            }
            catch
            {
                BackupPath = null;
            }

            Data = new AppData();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(DirectoryPath);
        var json = JsonSerializer.Serialize(Data, JsonOptions);
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, FilePath, overwrite: true);
    }

    private void Normalize()
    {
        Data.Settings ??= new AppSettings();
        Data.Snippets ??= new List<Snippet>();

        if (!TriggerKeys.IsKnown(Data.Settings.TriggerKey))
        {
            Data.Settings.TriggerKey = TriggerKeys.Space;
        }

        Data.Settings.PopupPosition = PopupPositions.Normalize(Data.Settings.PopupPosition);
        Data.Settings.MouseTrigger = MouseTriggers.Normalize(Data.Settings.MouseTrigger);
        Data.Settings.IsEnabled = null;
        Data.Settings.DoubleTapWindowMs = Math.Clamp(Data.Settings.DoubleTapWindowMs, 200, 600);
        if (!PhoneRelayProtocol.IsValidKey(Data.Settings.PhoneRelayKey))
        {
            Data.Settings.PhoneRelayKey = string.Empty;
        }

        if (Data.Settings.PhoneRelayPort is < 1024 or > 65535)
        {
            Data.Settings.PhoneRelayPort = PhoneRelayProtocol.DefaultPort;
        }

        Data.Settings.EmailOtpAddress = (Data.Settings.EmailOtpAddress ?? string.Empty).Trim();
        Data.Settings.EmailOtpProtectedSecret ??= string.Empty;
        Data.Snippets ??= new List<Snippet>();
        Data.Snippets = Data.Snippets
            .Where(snippet => snippet is not null &&
                              !string.IsNullOrWhiteSpace(snippet.Title) &&
                              !string.IsNullOrEmpty(snippet.Content))
            .ToList();

        foreach (var snippet in Data.Snippets)
        {
            snippet.Content = snippet.Content.Replace("\0", string.Empty);
            snippet.Title = snippet.Title.Trim();
            if (string.IsNullOrWhiteSpace(snippet.AccentHex))
            {
                snippet.AccentHex = "#F26A4B";
            }
        }
    }

    /// <summary>
    /// Versions up to 1.1.2 used one master "IsEnabled" flag and stored the
    /// mouse trigger kind as Off/Middle/Side. Migrate those files to separate
    /// keyboard and mouse switches while keeping the user's old state.
    /// </summary>
    private void MigrateLegacySettings(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !TryGetPropertyIgnoreCase(document.RootElement, "Settings", out var settings) ||
            settings.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (TryGetPropertyIgnoreCase(settings, "KeyboardEnabled", out _) ||
            TryGetPropertyIgnoreCase(settings, "MouseEnabled", out _))
        {
            return;
        }

        var legacyEnabled = true;
        if (TryGetPropertyIgnoreCase(settings, "IsEnabled", out var enabledElement) &&
            enabledElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            legacyEnabled = enabledElement.GetBoolean();
        }

        var legacyMouse = MouseTriggers.LegacyOff;
        if (TryGetPropertyIgnoreCase(settings, "MouseTrigger", out var mouseElement) &&
            mouseElement.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(mouseElement.GetString()))
        {
            legacyMouse = mouseElement.GetString()!;
        }

        var wasSide = string.Equals(legacyMouse, MouseTriggers.Side, StringComparison.OrdinalIgnoreCase);
        var wasMiddle = string.Equals(legacyMouse, MouseTriggers.Middle, StringComparison.OrdinalIgnoreCase);
        Data.Settings.KeyboardEnabled = legacyEnabled;
        Data.Settings.MouseEnabled = legacyEnabled && (wasMiddle || wasSide);
        Data.Settings.MouseTrigger = wasSide ? MouseTriggers.Side : MouseTriggers.Middle;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
