using SeraphQoL.Visuals;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class SlotIndicatorTests
{
    [Fact]
    public void SlotIndicatorPlanner_PrioritizesConfiguredIndicatorsCleanly()
    {
        var opts = new SlotIndicatorOptions();

        SlotIndicatorResult perish = SlotIndicatorPlanner.Evaluate(
            new SlotIndicatorInput(
                HasItem: true,
                PerishRatioRemaining: 0.25f,
                DurabilityRatioRemaining: null,
                PreparationProgress: null,
                LiquidFillRatio: null,
                CrucibleFillRatio: null,
                CrucibleIsMolten: false,
                FoodContainerFillRatio: null,
                NightVisionFuelRatio: null),
            opts);

        Assert.Equal(SlotIndicatorKind.Freshness, perish.Kind);
        Assert.Equal(0.25f, perish.FillRatio, 3);
        Assert.True(perish.IsUrgent);

        SlotIndicatorResult crucible = SlotIndicatorPlanner.Evaluate(
            new SlotIndicatorInput(
                HasItem: true,
                PerishRatioRemaining: null,
                DurabilityRatioRemaining: null,
                PreparationProgress: null,
                LiquidFillRatio: null,
                CrucibleFillRatio: 0.75f,
                CrucibleIsMolten: true,
                FoodContainerFillRatio: null,
                NightVisionFuelRatio: null),
            opts);

        Assert.Equal(SlotIndicatorKind.CrucibleContent, crucible.Kind);
        Assert.True(crucible.IsMolten);
        Assert.Equal(0.75f, crucible.FillRatio, 3);

        SlotIndicatorResult disabledFreshness = SlotIndicatorPlanner.Evaluate(
            new SlotIndicatorInput(
                HasItem: true,
                PerishRatioRemaining: 0.5f,
                DurabilityRatioRemaining: 0.6f,
                PreparationProgress: null,
                LiquidFillRatio: null,
                CrucibleFillRatio: null,
                CrucibleIsMolten: false,
                FoodContainerFillRatio: null,
                NightVisionFuelRatio: null),
            opts with { ShowFreshness = false });

        Assert.Equal(SlotIndicatorKind.Durability, disabledFreshness.Kind);

        SlotIndicatorResult liquid = SlotIndicatorPlanner.Evaluate(
            new SlotIndicatorInput(
                HasItem: true,
                PerishRatioRemaining: null,
                DurabilityRatioRemaining: null,
                PreparationProgress: null,
                LiquidFillRatio: 0.6f,
                CrucibleFillRatio: null,
                CrucibleIsMolten: false,
                FoodContainerFillRatio: null,
                NightVisionFuelRatio: null),
            opts);

        Assert.Equal(SlotIndicatorKind.LiquidVolume, liquid.Kind);
    }

    [Fact]
    public void SlotIndicatorPlanner_ShowsFullDurabilityForBrandNewItems()
    {
        var opts = new SlotIndicatorOptions();

        SlotIndicatorResult brandNew = SlotIndicatorPlanner.Evaluate(
            new SlotIndicatorInput(
                HasItem: true,
                PerishRatioRemaining: null,
                DurabilityRatioRemaining: 1.0f,
                PreparationProgress: null,
                LiquidFillRatio: null,
                CrucibleFillRatio: null,
                CrucibleIsMolten: false,
                FoodContainerFillRatio: null,
                NightVisionFuelRatio: null),
            opts);

        Assert.Equal(SlotIndicatorKind.Durability, brandNew.Kind);
        Assert.Equal(1.0f, brandNew.FillRatio, 3);
        Assert.False(brandNew.IsUrgent);

        SlotIndicatorResult nearFull = SlotIndicatorPlanner.Evaluate(
            new SlotIndicatorInput(
                HasItem: true,
                PerishRatioRemaining: null,
                DurabilityRatioRemaining: 0.999f,
                PreparationProgress: null,
                LiquidFillRatio: null,
                CrucibleFillRatio: null,
                CrucibleIsMolten: false,
                FoodContainerFillRatio: null,
                NightVisionFuelRatio: null),
            opts);

        Assert.Equal(SlotIndicatorKind.Durability, nearFull.Kind);

        SlotIndicatorResult hidden = SlotIndicatorPlanner.Evaluate(
            new SlotIndicatorInput(
                HasItem: true,
                PerishRatioRemaining: null,
                DurabilityRatioRemaining: 1.0f,
                PreparationProgress: null,
                LiquidFillRatio: null,
                CrucibleFillRatio: null,
                CrucibleIsMolten: false,
                FoodContainerFillRatio: null,
                NightVisionFuelRatio: null),
            opts with { ShowDurability = false });

        Assert.Equal(SlotIndicatorKind.None, hidden.Kind);
    }

    [Fact]
    public void SlotIndicatorPlanner_ComputePerishRatio_CalculatesFreshnessAccurately()
    {
        // 1. Alimento fresco con 10 dias totales (240h) y 180h restantes -> 75%
        float? fresh75 = SlotIndicatorPlanner.ComputePerishRatio(freshHoursLeft: 180f, freshHours: 240f, transitionLevel: 0f, transitionHours: 48f);
        Assert.NotNull(fresh75);
        Assert.Equal(0.75f, fresh75.Value, 2);

        // 2. Alimento de corta durabilidad (3 dias = 72h) con 36h restantes -> 50%
        float? fresh50 = SlotIndicatorPlanner.ComputePerishRatio(freshHoursLeft: 36f, freshHours: 72f, transitionLevel: 0f, transitionHours: 24f);
        Assert.NotNull(fresh50);
        Assert.Equal(0.50f, fresh50.Value, 2);

        // 3. Alimento recien preparado / 100% fresco -> 1.0 (100%)
        float? fresh100 = SlotIndicatorPlanner.ComputePerishRatio(freshHoursLeft: 120f, freshHours: 120f, transitionLevel: 0f, transitionHours: 24f);
        Assert.NotNull(fresh100);
        Assert.Equal(1.0f, fresh100.Value, 2);

        // 4. Alimento en descomposicion activa (freshHoursLeft == 0, transitionLevel = 0.5) -> critico <= 0.20
        float? spoiling = SlotIndicatorPlanner.ComputePerishRatio(freshHoursLeft: 0f, freshHours: 120f, transitionLevel: 0.5f, transitionHours: 24f);
        Assert.NotNull(spoiling);
        Assert.Equal(0.10f, spoiling.Value, 2);

        // 5. Totalmente podrido -> 0
        float? rotten = SlotIndicatorPlanner.ComputePerishRatio(freshHoursLeft: 0f, freshHours: 120f, transitionLevel: 1.0f, transitionHours: 24f);
        Assert.NotNull(rotten);
        Assert.Equal(0f, rotten.Value, 2);
    }
}
