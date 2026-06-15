using Leaf.Core;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Leaf.Core.Services;

public static class CaptureSerializer
{
    private static readonly string _dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LEAF", "captures");

    private static string TodayPath =>
        Path.Combine(_dir, $"{DateTime.UtcNow:yyyy-MM-dd}.jsonl");

    private static readonly JsonSerializerOptions _opts = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static void Append(Capture c)
    {
        Directory.CreateDirectory(_dir);
        File.AppendAllText(TodayPath, JsonSerializer.Serialize(c, _opts) + "\n");
    }

    public static IEnumerable<Capture> LoadAll()
    {
        if (!Directory.Exists(_dir)) yield break;
        foreach (var file in Directory.GetFiles(_dir, "*.jsonl").Order())
            foreach (var line in File.ReadLines(file))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                Capture? c = null;
                try { c = JsonSerializer.Deserialize<Capture>(line, _opts); } catch { }
                if (c is not null) yield return c;
            }
    }
}
