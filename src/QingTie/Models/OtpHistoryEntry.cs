using System.Text.Json.Serialization;
using QingTie.Services;

namespace QingTie.Models;

public sealed class OtpHistoryEntry
{
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.Now;
    public string Channel { get; set; } = "phone";
    public string Sender { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int ValidForSeconds { get; set; } = OtpValidityParser.DefaultSeconds;

    [JsonIgnore]
    public string TimeText => ReceivedAt.ToLocalTime().ToString("MM-dd HH:mm:ss");

    [JsonIgnore]
    public string ChannelLabel => Channel == "email" ? "邮箱" : "手机";

    [JsonIgnore]
    public string SenderText => string.IsNullOrWhiteSpace(Sender) ? "未知来源" : Sender;

    [JsonIgnore]
    public string ValidityText => $"有效 {OtpValidityParser.Describe(ValidForSeconds)}";
}
