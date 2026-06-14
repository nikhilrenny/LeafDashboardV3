namespace Leaf.Services;

public class AppSettings
{
    // Device
    public DeviceMode DeviceMode { get; set; } = DeviceMode.Simulator;
    public string? SerialPort { get; set; }
    public int As7343IntegrationMs { get; set; } = 50;
    public int As7343Gain { get; set; } = 4;
    public int As7263Gain { get; set; } = 4;
    public int FluorPulseCurrentMa { get; set; } = 700;
    public int FluorPulseDurationMs { get; set; } = 500;

    // Simulator sliders
    public double SimChlorophyllHealth { get; set; } = 0.85;
    public double SimWaterStress { get; set; } = 0.10;
    public double SimPsiiEfficiency { get; set; } = 0.83;
    public double SimNoiseLevel { get; set; } = 0.02;

    // CCM cross-validation
    public string? DefaultSpecies { get; set; }
    public int CcmCalibrationTarget { get; set; } = 20;
    public int CcmStalenessMinutes { get; set; } = 30;

    // Matrix
    public MatrixFormula MatrixFormula { get; set; } = MatrixFormula.Ndi;
    public MatrixAxisOrder MatrixOrder { get; set; } = MatrixAxisOrder.Wavelength;

    // Disabled channels (Clear + NIR broadband off by default)
    public HashSet<ChannelId> DisabledChannels { get; set; } =
        [ChannelId.AS7343_Clear, ChannelId.AS7343_NIR];
}

public enum DeviceMode { Simulator, Serial }
public enum MatrixFormula { Ndi, Ratio, Difference }
public enum MatrixAxisOrder { Wavelength, Source }