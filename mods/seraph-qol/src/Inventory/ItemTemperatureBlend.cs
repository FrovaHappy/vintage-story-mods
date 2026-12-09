namespace SeraphQoL.Inventory;

/// <summary>
/// Blends the temperatures of two stacks that collapse during sorting, mirroring vanilla's
/// quantity-weighted average so hot and cold metal stack without losing heat or cooling.
/// </summary>
internal static class ItemTemperatureBlend
{
    internal static float Average(float currentTemp, int currentQty, float addedTemp, int addedQty)
    {
        int currentWeight = Math.Max(1, currentQty);
        int addedWeight = Math.Max(0, addedQty);
        return ((currentTemp * currentWeight) + (addedTemp * addedWeight)) / (currentWeight + addedWeight);
    }
}
