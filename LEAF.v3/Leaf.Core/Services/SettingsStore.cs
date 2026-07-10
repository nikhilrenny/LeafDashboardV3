
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Leaf.Core.Services;

public static class SettingsStore
{
    private static readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LEAF", "settings.json");

    private static readonly JsonSerializerOptions _opts = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), _opts) ?? new AppSettings();
                if (s.As7343Gain == 0)          s.As7343Gain = 4;
                if (s.As7343IntegrationMs == 0)  s.As7343IntegrationMs = 50;
                // AS7263 gain: real register is a 2-bit code {0=1x,1=3.7x,2=16x,3=64x},
                // not the friendly {4,16,64} set previously stored here (4x doesn't
                // exist on this chip). Migrate exact matches, default everything else
                // (including the old fictional 4) to code 0 = 1x, a safe low gain.
                s.As7263Gain = s.As7263Gain switch
                {
                    0 or 1 or 2 or 3 => s.As7263Gain,
                    16 => 2,
                    64 => 3,
                    _ => 0,
                };
                if (s.FluorPulseCurrentMa == 0)  s.FluorPulseCurrentMa = 700;
                if (s.FluorPulseDurationMs == 0) s.FluorPulseDurationMs = 500;
                if (s.CcmCalibrationTarget == 0) s.CcmCalibrationTarget = 20;
                if (s.CcmStalenessMinutes == 0)  s.CcmStalenessMinutes = 30;
                return s;
            }
        }
        catch { }
        return new AppSettings();
    }

    public static void Save(AppSettings s)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(s, _opts));
    }
}
