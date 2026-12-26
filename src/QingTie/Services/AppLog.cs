using System.IO;
using System.Text;

namespace QingTie.Services;

/// <summary>Small local text log that can be viewed in the app without a console.</summary>
public static class AppLog
{
    private static readonly object Gate = new();
    private static string _directory = string.Empty;
    private static string _filePath = string.Empty;

    public static string DirectoryPath => _directory;
    public static string FilePath => _filePath;

    public static void Initialize(string dataDirectory)
    {
        lock (Gate)
        {
            _directory = Path.Combine(dataDirectory, "logs");
            _filePath = Path.Combine(_directory, "qingtie.log");
            try
            {
                Directory.CreateDirectory(_directory);
            }
            catch
            {
            }
        }
    }

    public static void Info(string message) => Write("信息", message);
    public static void Warn(string message) => Write("警告", message);
    public static void Error(string message) => Write("错误", message);

    public static string ReadText(int maxChars = 120000)
    {
        lock (Gate)
        {
            if (string.IsNullOrEmpty(_filePath) || !File.Exists(_filePath))
            {
                return string.Empty;
            }

            try
            {
                using var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                var text = reader.ReadToEnd();
                return text.Length <= maxChars ? text : text[^maxChars..];
            }
            catch
            {
                return string.Empty;
            }
        }
    }

    public static void Clear()
    {
        lock (Gate)
        {
            try
            {
                if (!string.IsNullOrEmpty(_filePath) && File.Exists(_filePath))
                {
                    File.Delete(_filePath);
                }
            }
            catch
            {
            }
        }
    }

    private static void Write(string level, string message)
    {
        lock (Gate)
        {
            if (string.IsNullOrEmpty(_filePath))
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(_directory);
                var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message.ReplaceLineEndings(" ")}\n";
                File.AppendAllText(_filePath, line, new UTF8Encoding(false));
            }
            catch
            {
            }
        }
    }
}
