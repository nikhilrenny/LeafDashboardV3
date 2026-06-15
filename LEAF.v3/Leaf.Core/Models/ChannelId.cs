namespace Leaf.Core;

public enum ChannelId
{
    // AS7343 — visible (14)
    AS7343_F1_405 = 1,
    AS7343_F2_425 = 2,
    AS7343_FZ_450 = 3,
    AS7343_F3_475 = 4,
    AS7343_F4_515 = 5,
    AS7343_F5_550 = 6,
    AS7343_FY_555 = 7,
    AS7343_F6_600 = 8,
    AS7343_FXL_640 = 9,
    AS7343_F7_690 = 10,
    AS7343_F8_745 = 11,
    AS7343_NIR_855 = 12,
    AS7343_Clear = 13,
    AS7343_NIR = 14,

    // AS7263 — NIR (6)
    AS7263_R_610 = 20,
    AS7263_S_680 = 21,
    AS7263_T_730 = 22,
    AS7263_U_760 = 23,
    AS7263_V_810 = 24,
    AS7263_W_860 = 25,

    // Fluorescence (2)
    Fluor_F0 = 30,
    Fluor_Fm = 31,
}