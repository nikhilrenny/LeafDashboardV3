namespace Leaf.ViewModels;

/// <summary>
/// Best-effort snapshot of last-known device state, kept in sync by
/// MeasureViewModel whenever it refreshes registers or toggles an LED.
/// Firmware has no GET for LED state, so Led343On/Led263On reflect "what
/// this session last commanded," not verified device truth (same caveat
/// as MeasureViewModel's own LED pills). Used by CaptureLogViewModel to
/// annotate each capture with the settings that were most recently known
/// to be active when it was taken — not a live query at capture time, to
/// avoid adding extra round-trips to every capture.
/// </summary>
public static class DeviceStateSnapshot
{
    public static string As7343GainRaw = "";
    public static string As7343Atime = "";
    public static string As7343Astep = "";
    public static string As7263GainRaw = "";
    public static string As7263Int = "";
    public static bool Led343On;
    public static bool Led263On;
}
