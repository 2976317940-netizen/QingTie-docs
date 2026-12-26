using System.Text.Json.Serialization;

namespace QingTie.Models;

public sealed class AppSettings
{
    public bool KeyboardEnabled { get; set; } = true;
    public bool MouseEnabled { get; set; }
    public string TriggerKey { get; set; } = TriggerKeys.Space;
    public string MouseTrigger { get; set; } = MouseTriggers.Middle;
    public string PopupPosition { get; set; } = PopupPositions.MouseBelow;
    public int DoubleTapWindowMs { get; set; } = 360;
    public bool AutoPaste { get; set; } = true;
    public bool LaunchAtStartup { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool ConfirmBeforeDelete { get; set; } = true;
    public bool PhoneRelayEnabled { get; set; }
    public string PhoneRelayKey { get; set; } = string.Empty;
    public int PhoneRelayPort { get; set; } = 48123;
    public bool EmailOtpEnabled { get; set; }
    public string EmailOtpAddress { get; set; } = string.Empty;
    public string EmailOtpProtectedSecret { get; set; } = string.Empty;
    public bool GuideSeen { get; set; }

    // Legacy v1.1.x single master switch. Only read while migrating old data;
    // new settings are written without this property.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsEnabled { get; set; }

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}

public sealed record TriggerOption(string Key, string Gesture, string ShortDescription, string Detail);

public static class TriggerKeys
{
    public const string Space = "Space";
    public const string RightCtrl = "RightCtrl";
    public const string RightAlt = "RightAlt";

    public static readonly TriggerOption[] All =
    {
        new(Space, "双击空格", "默认推荐", "自动擦除多余空格"),
        new(RightCtrl, "双击右 Ctrl", "不输入字符", "适合频繁触发"),
        new(RightAlt, "双击右 Alt", "不输入字符", "适合频繁触发")
    };

    public static TriggerOption Get(string? key) =>
        All.FirstOrDefault(option => option.Key == key) ?? All[0];

    public static bool IsKnown(string? key) => All.Any(option => option.Key == key);

    public static int ToVirtualKey(string? key) => key switch
    {
        RightCtrl => 0xA3, // VK_RCONTROL
        RightAlt => 0xA5,  // VK_RMENU
        _ => 0x20          // VK_SPACE
    };
}

public static class PopupPositions
{
    public const string MouseBelow = "MouseBelow";
    public const string Center = "Center";

    public static bool IsKnown(string? value) => value is MouseBelow or Center;

    // Older versions stored "BottomRight" as their default. Treat it (and any
    // unknown value) as MouseBelow so existing installs adopt the new default.
    public static string Normalize(string? value) =>
        value == Center ? Center : MouseBelow;
}

public static class MouseTriggers
{
    public const string Middle = "Middle";
    public const string Side = "Side";
    public const string LegacyOff = "Off";

    public static string Normalize(string? value) =>
        value == Side ? Side : Middle;

    public static string DisplayName(string? value) =>
        value == Side ? "双击侧键" : "双击中键";
}

public sealed class AppData
{
    public int Version { get; set; } = 1;
    public AppSettings Settings { get; set; } = new();
    public List<Snippet> Snippets { get; set; } = new();
}
