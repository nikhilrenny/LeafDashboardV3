namespace Leaf.Core;

public sealed record ChannelMeta(
    ChannelId Id,
    string Name,
    Source Source,
    Kind Kind,
    int? WavelengthNm);   // null for Clear, NIR broadband, F0, Fm

public static class ChannelRegistry
{
    public static readonly IReadOnlyList<ChannelMeta> All = new[]
    {
        new ChannelMeta(ChannelId.AS7343_F1_405,  "F1",    Source.AS7343,       Kind.Reflectance,  405),
        new ChannelMeta(ChannelId.AS7343_F2_425,  "F2",    Source.AS7343,       Kind.Reflectance,  425),
        new ChannelMeta(ChannelId.AS7343_FZ_450,  "FZ",    Source.AS7343,       Kind.Reflectance,  450),
        new ChannelMeta(ChannelId.AS7343_F3_475,  "F3",    Source.AS7343,       Kind.Reflectance,  475),
        new ChannelMeta(ChannelId.AS7343_F4_515,  "F4",    Source.AS7343,       Kind.Reflectance,  515),
        new ChannelMeta(ChannelId.AS7343_F5_550,  "F5",    Source.AS7343,       Kind.Reflectance,  550),
        new ChannelMeta(ChannelId.AS7343_FY_555,  "FY",    Source.AS7343,       Kind.Reflectance,  555),
        new ChannelMeta(ChannelId.AS7343_F6_600,  "F6",    Source.AS7343,       Kind.Reflectance,  600),
        new ChannelMeta(ChannelId.AS7343_FXL_640, "FXL",   Source.AS7343,       Kind.Reflectance,  640),
        new ChannelMeta(ChannelId.AS7343_F7_690,  "F7",    Source.AS7343,       Kind.Reflectance,  690),
        new ChannelMeta(ChannelId.AS7343_F8_745,  "F8",    Source.AS7343,       Kind.Reflectance,  745),
        new ChannelMeta(ChannelId.AS7343_NIR_855, "NIR",   Source.AS7343,       Kind.Reflectance,  855),
        new ChannelMeta(ChannelId.AS7343_Clear,   "Clear", Source.AS7343,       Kind.Reflectance,  null),
        new ChannelMeta(ChannelId.AS7343_NIR,     "NIR_b", Source.AS7343,       Kind.Reflectance,  null),
        new ChannelMeta(ChannelId.AS7263_R_610,   "R",     Source.AS7263,       Kind.Reflectance,  610),
        new ChannelMeta(ChannelId.AS7263_S_680,   "S",     Source.AS7263,       Kind.Reflectance,  680),
        new ChannelMeta(ChannelId.AS7263_T_730,   "T",     Source.AS7263,       Kind.Reflectance,  730),
        new ChannelMeta(ChannelId.AS7263_U_760,   "U",     Source.AS7263,       Kind.Reflectance,  760),
        new ChannelMeta(ChannelId.AS7263_V_810,   "V",     Source.AS7263,       Kind.Reflectance,  810),
        new ChannelMeta(ChannelId.AS7263_W_860,   "W",     Source.AS7263,       Kind.Reflectance,  860),
        new ChannelMeta(ChannelId.Fluor_F0,       "F0",    Source.Fluorescence, Kind.Fluorescence, null),
        new ChannelMeta(ChannelId.Fluor_Fm,       "Fm",    Source.Fluorescence, Kind.Fluorescence, null),
    };

    public static readonly IReadOnlyDictionary<ChannelId, ChannelMeta> ById =
        All.ToDictionary(m => m.Id);
}