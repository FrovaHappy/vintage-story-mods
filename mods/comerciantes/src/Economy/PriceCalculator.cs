using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Comerciantes;

public sealed record ItemValuationResult(
    double BaseValue,
    double AffinityMod,
    double DemandMod,
    double SaturationMod,
    double ConditionMod,
    int MinLotSize,
    int LotGearPayout,
    double DeltaPct,
    bool IsTradeable,
    bool IsOverstocked = false,
    bool IsVolumeCapped = false,
    bool IsUnitCapped = false);

/// <summary>
/// Calcula el precio final, lote minimo entero y tendencia de variacion de un item.
/// </summary>
public sealed class PriceCalculator
{
    private readonly ItemValuationRegistry _valuations;
    private readonly TraderAffinityMatrix _affinities;
    private readonly WorldSaturationRegistry _saturation;
    private readonly SaturationGroupRegistry _groups;
    private readonly SaturationCapRegistry _caps;
    private readonly SaturationCapLedger _capLedger;

    public PriceCalculator(
        ItemValuationRegistry valuations,
        TraderAffinityMatrix affinities,
        WorldSaturationRegistry saturation,
        SaturationGroupRegistry? groups = null,
        SaturationCapRegistry? caps = null,
        SaturationCapLedger? capLedger = null)
    {
        _valuations = valuations;
        _affinities = affinities;
        _saturation = saturation;
        _groups = groups ?? SaturationGroupRegistry.Empty;
        _caps = caps ?? new SaturationCapRegistry();
        _capLedger = capLedger ?? new SaturationCapLedger();
    }

    public static int GetEffectiveBuyPrice(int rawPrice, ComerciantesConfig config) =>
        Math.Max(1, (int)Math.Round(rawPrice * config.GetBuyPriceMultiplier(), MidpointRounding.AwayFromZero));

    public static int ApplySellPayoutMultiplier(int basePayout, ComerciantesConfig config)
    {
        if (basePayout <= 0) return 0;
        return Math.Max(1, (int)Math.Round(basePayout * config.GetSellPayoutMultiplier(), MidpointRounding.AwayFromZero));
    }

    private static double ComputeMaxGev(SaturationCapLimits limits, double baseValue, ComerciantesConfig config)
    {
        if (limits.HasExplicitVolumeCap) return Math.Max(0.0, limits.MaxVolumeGev);
        if (limits.MaxUnits <= 0) return 0.0;
        return Math.Max(0.0, baseValue * limits.MaxUnits * config.GetSellPayoutMultiplier());
    }

    private static double GetMaxFinalUnitPayout(double rawUnitRetail, ComerciantesConfig config)
    {
        if (rawUnitRetail <= 0.0) return double.MaxValue;
        return rawUnitRetail * config.GetBuyPriceMultiplier() * config.AntiArbitrageCapFactor;
    }

    public static double ComputeTraderDemandBonusPct(long traderEntityId, double nextRefreshTargetDays, ComerciantesConfig config)
    {
        double minPct = Math.Min(config.DailyDemandMinPct, config.DailyDemandMaxPct);
        double maxPct = Math.Max(config.DailyDemandMinPct, config.DailyDemandMaxPct);
        if (Math.Abs(maxPct - minPct) < 0.01) return Math.Round(minPct, 0);

        long cycleSeed = (long)Math.Floor(nextRefreshTargetDays / 7.0);
        unchecked
        {
            ulong hash = (ulong)traderEntityId * 6364136223846793005UL + (ulong)cycleSeed * 1442695040888963407UL + 0x9E3779B97F4A7C15UL;
            hash ^= hash >> 30;
            hash *= 0xBF58476D1CE4E5B9UL;
            hash ^= hash >> 27;
            double t = (hash & 0xFFFFUL) / 65535.0;
            return Math.Round(minPct + t * (maxPct - minPct), 0);
        }
    }

    public ItemValuationResult Evaluate(
        ItemStack stack,
        long traderEntityId,
        string traderArchetype,
        BlockPos traderPos,
        double currentTotalDays,
        ISet<string> dailyWantedCodes,
        IReadOnlyDictionary<string, double> traderSellingPrices,
        ComerciantesConfig config,
        double traderDemandMultiplier = 1.40)
    {
        double baseValue = _valuations.GetBaseValue(stack);
        double conditionMod = _valuations.GetConditionMultiplier(stack, config);
        if (baseValue <= 0.0 || conditionMod <= 0.0)
        {
            return new ItemValuationResult(0, 1, 1, 1, conditionMod, 0, 0, 0, false);
        }

        string itemCode = stack.Collectible.Code.ToString();
        string saturationKey = _groups.Resolve(itemCode);
        double affinityMod = _affinities.GetAffinityMultiplier(traderArchetype, stack.Collectible);
        double demandMod = dailyWantedCodes.Contains(itemCode) ? traderDemandMultiplier : 1.0;

        double satVolume = _saturation.GetCurrentVolume(traderEntityId, traderPos, currentTotalDays, saturationKey, config);
        double saturationMod = _saturation.EvaluateMultiplier(satVolume, config);

        SaturationCapLimits limits = _caps.Resolve(itemCode, config);
        double maxGev = ComputeMaxGev(limits, baseValue, config);
        int currentUnits = _capLedger.GetUnits(traderEntityId, saturationKey, currentTotalDays, config.SaturationCapWindowDays);
        double currentGev = _capLedger.GetGev(saturationKey, currentTotalDays, config.SaturationCapWindowDays);
        bool unitCapped = limits.MaxUnits > 0 && currentUnits >= limits.MaxUnits;
        bool gevCapped = maxGev > 0.0 && currentGev >= maxGev;
        if (unitCapped || gevCapped)
        {
            return new ItemValuationResult(
                baseValue,
                affinityMod,
                demandMod,
                saturationMod,
                conditionMod,
                0,
                0,
                -100,
                false,
                true,
                gevCapped,
                unitCapped);
        }

        double unitPrice = baseValue * affinityMod * demandMod * saturationMod * conditionMod;

        if (!TryComputeStandardizedLot(unitPrice, stack.Collectible.MaxStackSize, out int minLotSize, out int baseLotPayout))
        {
            bool isOverstocked = saturationMod < 0.999;
            return new ItemValuationResult(baseValue, affinityMod, demandMod, saturationMod, conditionMod, minLotSize, 0, -100, false, isOverstocked);
        }

        int lotGearPayout = ApplySellPayoutMultiplier(baseLotPayout, config);
        if (traderSellingPrices.TryGetValue(itemCode, out double rawUnitRetail))
        {
            double maxFinalUnit = GetMaxFinalUnitPayout(rawUnitRetail, config);
            if (maxFinalUnit < double.MaxValue)
            {
                double maxLotPayout = Math.Floor(maxFinalUnit * minLotSize);
                if (maxLotPayout >= 1.0)
                {
                    lotGearPayout = Math.Min(lotGearPayout, (int)Math.Min(int.MaxValue, maxLotPayout));
                }
            }
        }

        double effectiveUnit = (double)lotGearPayout / minLotSize;
        double deltaPct = ((effectiveUnit - baseValue) / baseValue) * 100.0;

        return new ItemValuationResult(
            baseValue,
            affinityMod,
            demandMod,
            saturationMod,
            conditionMod,
            minLotSize,
            lotGearPayout,
            deltaPct,
            true);
    }

    public static bool TryComputeStandardizedLot(
        double unitPrice,
        int maxStackSize,
        out int lotSize,
        out int lotGearPayout)
    {
        lotSize = 0;
        lotGearPayout = 0;
        if (unitPrice <= 0.0) return false;

        if (maxStackSize <= 1)
        {
            if (unitPrice < 0.5)
            {
                lotSize = 1;
                return false;
            }
            lotSize = 1;
            lotGearPayout = Math.Max(1, (int)Math.Round(unitPrice, MidpointRounding.AwayFromZero));
            return true;
        }

        if (unitPrice >= 1.0)
        {
            lotSize = 1;
            lotGearPayout = Math.Max(1, (int)Math.Round(unitPrice, MidpointRounding.AwayFromZero));
            return true;
        }

        int maxAllowedLot = Math.Min(64, maxStackSize);
        int rawUnits = Math.Max(1, (int)Math.Ceiling((1.0 / unitPrice) - 1e-6));
        lotSize = Math.Max(4, ((rawUnits + 3) / 4) * 4);
        if (lotSize > maxAllowedLot)
        {
            return false;
        }

        lotGearPayout = Math.Max(1, (int)Math.Floor((lotSize * unitPrice) + 1e-6));
        return true;
    }

    public SellSlotValuationEntry EvaluateSellSlot(
        int sellSlotIndex,
        ItemStack stack,
        long traderEntityId,
        string traderArchetype,
        BlockPos traderPos,
        double currentTotalDays,
        ISet<string> dailyWantedCodes,
        IReadOnlyDictionary<string, double> traderSellingPrices,
        ComerciantesConfig config,
        double traderDemandMultiplier = 1.40,
        IDictionary<string, double>? simulatedAddedGev = null,
        SaturationCapSimulation? capSimulation = null)
    {
        ItemValuationResult firstEval = Evaluate(
            stack,
            traderEntityId,
            traderArchetype,
            traderPos,
            currentTotalDays,
            dailyWantedCodes,
            traderSellingPrices,
            config,
            traderDemandMultiplier);

        string itemCode = stack.Collectible.Code.ToString();
        string saturationKey = _groups.Resolve(itemCode);
        string displayName = stack.GetName();

        SaturationCapLimits limits = _caps.Resolve(itemCode, config);
        double maxGev = ComputeMaxGev(limits, firstEval.BaseValue, config);
        int simulatedUnits = capSimulation != null && capSimulation.UnitsAdded.TryGetValue(saturationKey, out int simUnits)
            ? simUnits
            : 0;
        double simulatedGev = capSimulation != null && capSimulation.GevAdded.TryGetValue(saturationKey, out double simGev)
            ? simGev
            : 0.0;

        int currentUnits = _capLedger.GetUnits(traderEntityId, saturationKey, currentTotalDays, config.SaturationCapWindowDays) + simulatedUnits;
        double currentGev = _capLedger.GetGev(saturationKey, currentTotalDays, config.SaturationCapWindowDays) + simulatedGev;
        bool unitCapped = limits.MaxUnits > 0 && currentUnits >= limits.MaxUnits;
        bool gevCapped = maxGev > 0.0 && currentGev >= maxGev;

        double baseSat = _saturation.GetCurrentVolume(traderEntityId, traderPos, currentTotalDays, saturationKey, config);
        double extraSat = simulatedAddedGev != null && simulatedAddedGev.TryGetValue(saturationKey, out double curExtra)
            ? curExtra
            : 0.0;

        SellSlotValuationEntry CreateBlockedEntry(bool volumeCapped, bool unitCap, bool overstocked = false, int lotSize = 0, int lotPayout = 0) =>
            new()
            {
                SellSlotIndex = sellSlotIndex,
                ItemCode = itemCode,
                DisplayName = displayName,
                QuantityInSlot = stack.StackSize,
                IsTradeable = false,
                IsOverstocked = volumeCapped || unitCap || overstocked || firstEval.IsOverstocked,
                IsVolumeCapped = volumeCapped,
                IsUnitCapped = unitCap,
                SaturationKey = saturationKey,
                SaturationVolumeGev = currentGev,
                VolumeCapGev = maxGev,
                SaturationUnits = currentUnits,
                MaxUnits = limits.MaxUnits,
                CapWindowDays = config.SaturationCapWindowDays,
                CurrentLotSize = lotSize,
                LotGearPayout = lotPayout,
                BaseValue = firstEval.BaseValue,
                AffinityMod = firstEval.AffinityMod,
                DemandMod = firstEval.DemandMod,
                SaturationMod = _saturation.EvaluateMultiplier(baseSat + extraSat, config),
                ConsumedUnits = 0,
                ConsumedLots = 0,
                TotalPayoutGears = 0,
                DeltaPct = -100
            };

        if (!firstEval.IsTradeable)
        {
            return CreateBlockedEntry(firstEval.IsVolumeCapped, firstEval.IsUnitCapped);
        }

        double startSatMod = _saturation.EvaluateMultiplier(baseSat + extraSat, config);
        double startUnitPrice = firstEval.BaseValue * firstEval.AffinityMod * firstEval.DemandMod * startSatMod * firstEval.ConditionMod;
        int maxStackSize = stack.Collectible.MaxStackSize;

        if (!TryComputeStandardizedLot(startUnitPrice, maxStackSize, out int currentLotSize, out int startBaseLotPayout))
        {
            return CreateBlockedEntry(false, false, overstocked: true);
        }

        int displayLotPayout = ApplySellPayoutMultiplier(startBaseLotPayout, config);
        if (traderSellingPrices.TryGetValue(itemCode, out double rawUnitRetail))
        {
            double maxFinalUnit = GetMaxFinalUnitPayout(rawUnitRetail, config);
            if (maxFinalUnit < double.MaxValue)
            {
                double maxLotPayout = Math.Floor(maxFinalUnit * currentLotSize);
                if (maxLotPayout >= 1.0)
                {
                    displayLotPayout = Math.Min(displayLotPayout, (int)Math.Min(int.MaxValue, maxLotPayout));
                }
            }
        }

        if (unitCapped || gevCapped)
        {
            return CreateBlockedEntry(gevCapped, unitCapped, overstocked: false, currentLotSize, displayLotPayout);
        }

        int totalBaseGears = 0;
        int consumedUnits = 0;
        int consumedLots = 0;
        int remaining = stack.StackSize;
        int units = currentUnits;
        double gev = currentGev;
        double simulatedSat = extraSat;

        while (remaining > 0)
        {
            if (limits.MaxUnits > 0 && units >= limits.MaxUnits)
            {
                unitCapped = true;
                break;
            }
            if (maxGev > 0.0 && gev >= maxGev)
            {
                gevCapped = true;
                break;
            }

            double satMod = _saturation.EvaluateMultiplier(baseSat + simulatedSat, config);
            double unitPrice = firstEval.BaseValue * firstEval.AffinityMod * firstEval.DemandMod * satMod * firstEval.ConditionMod;
            if (!TryComputeStandardizedLot(unitPrice, maxStackSize, out int lotSize, out int lotPayout) || remaining < lotSize)
            {
                break;
            }

            totalBaseGears += lotPayout;
            consumedUnits += lotSize;
            consumedLots++;
            remaining -= lotSize;
            simulatedSat += firstEval.BaseValue * lotSize;

            units += lotSize;
            gev += firstEval.BaseValue * lotSize;

            if (limits.MaxUnits > 0 && units > limits.MaxUnits) unitCapped = true;
            if (maxGev > 0.0 && gev > maxGev) gevCapped = true;
            if (unitCapped || gevCapped)
            {
                break;
            }
        }

        int totalPayoutGears = ApplySellPayoutMultiplier(totalBaseGears, config);
        if (consumedUnits > 0 && traderSellingPrices.TryGetValue(itemCode, out double capRawUnit))
        {
            double maxFinalUnit = GetMaxFinalUnitPayout(capRawUnit, config);
            if (maxFinalUnit < double.MaxValue)
            {
                double maxTotal = Math.Floor(maxFinalUnit * consumedUnits);
                if (maxTotal >= 1.0)
                {
                    totalPayoutGears = Math.Min(totalPayoutGears, (int)Math.Min(int.MaxValue, maxTotal));
                }
            }
        }

        if (simulatedAddedGev != null)
        {
            simulatedAddedGev[saturationKey] = simulatedSat;
        }

        if (capSimulation != null)
        {
            capSimulation.UnitsAdded[saturationKey] = simulatedUnits + consumedUnits;
            capSimulation.GevAdded[saturationKey] = simulatedGev + firstEval.BaseValue * consumedUnits;
        }

        double effectiveUnit = consumedUnits > 0
            ? (double)totalPayoutGears / consumedUnits
            : (double)displayLotPayout / currentLotSize;
        double effectiveDeltaPct = ((effectiveUnit - firstEval.BaseValue) / firstEval.BaseValue) * 100.0;

        return new SellSlotValuationEntry
        {
            SellSlotIndex = sellSlotIndex,
            ItemCode = itemCode,
            DisplayName = displayName,
            QuantityInSlot = stack.StackSize,
            MinLotSize = firstEval.MinLotSize,
            LotGearPayout = displayLotPayout,
            ConsumedLots = consumedLots,
            TotalPayoutGears = totalPayoutGears,
            DeltaPct = effectiveDeltaPct,
            IsTradeable = true,
            BaseValue = firstEval.BaseValue,
            AffinityMod = firstEval.AffinityMod,
            DemandMod = firstEval.DemandMod,
            SaturationMod = startSatMod,
            ConsumedUnits = consumedUnits,
            CurrentLotSize = currentLotSize,
            IsVolumeCapped = gevCapped,
            IsUnitCapped = unitCapped,
            SaturationKey = saturationKey,
            SaturationVolumeGev = currentGev + firstEval.BaseValue * consumedUnits,
            VolumeCapGev = maxGev,
            SaturationUnits = currentUnits + consumedUnits,
            MaxUnits = limits.MaxUnits,
            CapWindowDays = config.SaturationCapWindowDays
        };
    }
}
