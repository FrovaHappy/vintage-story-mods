namespace SeraphQoL.Visuals;

/// <summary>
/// Tope de altura y envelope ascendente compartido por las partículas de cofres arruinados,
/// vasijas de loot y suelo con huesos. El peor caso (offset + velocidad × vida + tamaño)
/// no debe superar los 1,5 bloques sobre el bloque emisor.
/// </summary>
public static class ResourceParticleRiseCap
{
    public const float MaxRiseBlocks = 1.5f;

    public const float PosOffsetY = 0.20f;
    public const float PosOffsetYVariance = 0.03f;
    public const float VelocityY = 0.90f;
    public const float VelocityYVariance = 0.10f;
    public const float LifeLength = 0.65f;
    public const float LifeLengthVariance = 0.05f;

    public static float WorstCaseRise(
        float posOffsetY,
        float posOffsetYVariance,
        float velocityY,
        float velocityYVariance,
        float lifeLength,
        float lifeLengthVariance,
        float size,
        float sizeVariance)
    {
        return (posOffsetY + Math.Abs(posOffsetYVariance))
            + (velocityY + Math.Abs(velocityYVariance)) * (lifeLength + Math.Abs(lifeLengthVariance))
            + (size + Math.Abs(sizeVariance));
    }

    public static float WorstCaseEnvelopeRise(float size, float sizeVariance)
    {
        return WorstCaseRise(
            PosOffsetY, PosOffsetYVariance,
            VelocityY, VelocityYVariance,
            LifeLength, LifeLengthVariance,
            size, sizeVariance);
    }

    public static bool IsWithinCap(float worstCaseRise) => worstCaseRise <= MaxRiseBlocks;
}
