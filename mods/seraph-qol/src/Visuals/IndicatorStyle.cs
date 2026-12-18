using SystemUI;

namespace SeraphQoL.Visuals;

internal static class IndicatorStyle
{
    public const float SlotOpacity = 0.88f;
    public const double PulsePeriodMs = 1200;
    public const double PulseAmplitude = 0.28;
    public const double HealthTextSize = 12.5;
    public const double HealthPadding = 3.5;
    public static readonly UiTint White = new(1, 1, 1, 1);
    public static readonly UiTint BadgeFill = new(0.18, 0.14, 0.10, 0.94);
    public static readonly UiTint BadgeOutline = new(0.06, 0.045, 0.035, 0.96);
    public static readonly UiTint BadgeTrim = new(0.66, 0.54, 0.39, 0.96);
    public static readonly UiTint BadgeInset = new(0.08, 0.06, 0.045, 0.60);
    public static readonly UiTint BadgeShadow = new(0.05, 0.03, 0.02, 0.90);
    public static readonly UiTint HealthTrack = new(0.09, 0.07, 0.05, 0.96);
    public static readonly UiTint HealthShadow = new(0.04, 0.03, 0.02, 0.95);

    public static UiTint Badge(AnimalSquareKind kind) => kind switch
    {
        AnimalSquareKind.SexMale => new(0.44, 0.80, 1, 1),
        AnimalSquareKind.SexFemale => new(0.98, 0.56, 0.76, 1),
        AnimalSquareKind.Pregnant => new(1, 0.84, 0.36, 1),
        _ => White
    };

    public static double BadgeSize(AnimalSquareBadge item) => item.Kind == AnimalSquareKind.Generation
        ? item.Text.Length switch { >= 3 => 13.5, 2 => 16, _ => 18 }
        : 21;

    private const float Good = 0.55f;
    private const float Caution = 0.25f;

    public static (double R, double G, double B) Health(float ratio) => ratio switch
    {
        >= Good => (0.28, 0.74, 0.34),
        >= Caution => (0.86, 0.64, 0.20),
        _ => (0.84, 0.24, 0.20)
    };

    public static (float R, float G, float B) Slot(SlotIndicatorResult result) => result.Kind switch
    {
        SlotIndicatorKind.Freshness => result.FillRatio switch
        {
            >= Good => (0.608f, 0.675f, 0.498f),
            >= Caution => (0.85f, 0.60f, 0.28f),
            _ => (0.75f, 0.28f, 0.24f)
        },
        SlotIndicatorKind.Durability => result.FillRatio switch
        {
            >= Good => (0.33f, 0.84f, 0.38f),
            >= Caution => (0.92f, 0.72f, 0.25f),
            _ => (0.92f, 0.29f, 0.23f)
        },
        SlotIndicatorKind.Preparation => (0.84f, 0.66f, 0.34f),
        SlotIndicatorKind.LiquidVolume => (0.24f, 0.55f, 0.82f),
        SlotIndicatorKind.CrucibleContent => result.IsMolten ? (1f, 0.54f, 0.16f) : (0.78f, 0.69f, 0.45f),
        SlotIndicatorKind.FoodContainer => (0.88f, 0.76f, 0.36f),
        SlotIndicatorKind.NightVisionFuel => (0.28f, 0.88f, 0.76f),
        _ => (0.80f, 0.80f, 0.80f)
    };
}
