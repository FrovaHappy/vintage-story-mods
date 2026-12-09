using SeraphQoL.Visuals;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class VisualIndicatorsTests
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

    [Fact]
    public void AnimalSexClassifier_OnlyMarksLivingDomesticatedGeneration1Plus()
    {
        Assert.Equal(AnimalBiologicalState.None,
            AnimalSexClassifier.Resolve("game:pig-eurasian-adult-female", "female", generation: 0, isAlive: true, isPregnant: false));

        Assert.Equal(AnimalBiologicalState.None,
            AnimalSexClassifier.Resolve("game:pig-eurasian-adult-male", "male", generation: 2, isAlive: false, isPregnant: false));

        Assert.Equal(AnimalBiologicalState.Male,
            AnimalSexClassifier.Resolve("game:pig-eurasian-adult-male", "male", generation: 1, isAlive: true, isPregnant: false));

        Assert.Equal(AnimalBiologicalState.Female,
            AnimalSexClassifier.Resolve("game:pig-eurasian-adult-female", "female", generation: 2, isAlive: true, isPregnant: false));

        Assert.Equal(AnimalBiologicalState.PregnantFemale,
            AnimalSexClassifier.Resolve("game:pig-eurasian-adult-female", "female", generation: 2, isAlive: true, isPregnant: true));

        Assert.Equal(AnimalBiologicalState.Female,
            AnimalSexClassifier.Resolve("game:chicken-hen", null, generation: 1, isAlive: true, isPregnant: false));

        Assert.Equal(AnimalBiologicalState.Male,
            AnimalSexClassifier.Resolve("game:chicken-roosterpoult", null, generation: 1, isAlive: true, isPregnant: false));

        Assert.Equal(AnimalBiologicalState.Female,
            AnimalSexClassifier.Resolve("game:pig-eurasian-adult-female", "female", generation: 0, isAlive: true, isPregnant: false, includeWild: true));

        Assert.Equal("I", AnimalIndicatorFormatter.ToRoman(1));
        Assert.Equal("IV", AnimalIndicatorFormatter.ToRoman(4));
        Assert.Equal("V", AnimalIndicatorFormatter.ToRoman(5));
        Assert.Equal("IX", AnimalIndicatorFormatter.ToRoman(9));
        Assert.Equal("XIV", AnimalIndicatorFormatter.ToRoman(14));
        Assert.Equal(string.Empty, AnimalIndicatorFormatter.ToRoman(0));
        Assert.Equal("\u2642 V", AnimalIndicatorFormatter.FormatBadgeText(AnimalBiologicalState.Male, 5));
        Assert.Equal("\u2640+ III", AnimalIndicatorFormatter.FormatBadgeText(AnimalBiologicalState.PregnantFemale, 3));
        Assert.True(AnimalIndicatorGeometry.ShouldShowForPlayer(true, isSneaking: true));
        Assert.False(AnimalIndicatorGeometry.ShouldShowForPlayer(true, isSneaking: false));
    }

    [Fact]
    public void AnimalIndicatorGeometry_FadesSmoothlyWithDistance()
    {
        Assert.Equal(1.0f, AnimalIndicatorGeometry.ComputeDistanceAlpha(2.0, maxRange: 8.0), 3);
        Assert.InRange(AnimalIndicatorGeometry.ComputeDistanceAlpha(6.5, maxRange: 8.0), 0.1f, 0.99f);
        Assert.Equal(0.0f, AnimalIndicatorGeometry.ComputeDistanceAlpha(9.0, maxRange: 8.0), 3);
    }

    [Fact]
    public void ResourceBlockClassifier_MatchesConfiguredCategoriesOnly()
    {
        var allOn = new ResourceParticlesOptions(true, true, true);

        Assert.Equal(ResourceCategory.Resin, ResourceBlockClassifier.Classify("game:log-resin-pine-ud", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:log-resinharvested-pine-ud", allOn));
        Assert.Equal(ResourceCategory.TerraPreta, ResourceBlockClassifier.Classify("game:soil-compost-none", allOn));
        Assert.Equal(ResourceCategory.MeteoricIron, ResourceBlockClassifier.Classify("game:meteorite-iron", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:rawclay-fire-verysparse", allOn));

        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:meteorite-iron", allOn with { MeteoricIron = false }));
    }

    [Fact]
    public void ResourceBlockClassifier_MatchesBuriedLootCategories()
    {
        var allOn = new ResourceParticlesOptions(true, true, true, true, true, true);

        // Ruined chests share their block code with normal chests; they are filtered by position instead.
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:chest-north", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:stationarybasket-east", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:clutter", allOn));

        Assert.Equal(ResourceCategory.CrackedVessel, ResourceBlockClassifier.Classify("game:lootvessel-ore", allOn));
        Assert.Equal(ResourceCategory.CrackedVessel, ResourceBlockClassifier.Classify("game:lootvessel-seed", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:clayshattered-normal", allOn));

        Assert.Equal(ResourceCategory.BonySoil, ResourceBlockClassifier.Classify("game:bonysoil", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:bonysoil-7", allOn));

        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:lootvessel-ore", allOn with { CrackedVessel = false }));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:bonysoil", allOn with { BonySoil = false }));
    }

    [Theory]
    [InlineData("collapsed1", true)]
    [InlineData("collapsed2", true)]
    [InlineData("collapsed3", true)]
    [InlineData("collapsed4", true)]
    [InlineData("aged", true)]
    [InlineData("aged2", true)]
    [InlineData("chestrubble", true)]
    [InlineData("normal-aged", false)]
    [InlineData("normal-generic", false)]
    [InlineData("reed", false)]
    [InlineData("papyrus", false)]
    [InlineData("vine", false)]
    [InlineData(null, false)]
    public void ResourceParticlesPositionPolicy_MatchesOnlyRuinedChestTypes(string? type, bool expected)
    {
        Assert.Equal(expected, ResourceParticlesPositionPolicy.IsRuinedChestType(type));
    }

    // Sizes used by CreateRisingParticle callers: ruined chest dust/glint,
    // cracked vessel dust (largest)/shards and bony soil dust/flecks.
    [Theory]
    [InlineData(0.18f, 0.04f)]
    [InlineData(0.07f, 0.015f)]
    [InlineData(0.19f, 0.04f)]
    [InlineData(0.08f, 0.02f)]
    public void ResourceParticleRiseCap_WorstCaseEnvelopeRise_StaysWithinCap(float size, float sizeVariance)
    {
        float worst = ResourceParticleRiseCap.WorstCaseEnvelopeRise(size, sizeVariance);

        Assert.True(ResourceParticleRiseCap.IsWithinCap(worst), $"Worst-case rise {worst} exceeds the {ResourceParticleRiseCap.MaxRiseBlocks}-block cap.");
        Assert.True(worst <= ResourceParticleRiseCap.MaxRiseBlocks);
    }

    [Fact]
    public void ResourceParticleRiseCap_WorstCaseRise_UsesWorstCaseFormulaAndRejectsOldEnvelope()
    {
        Assert.Equal(1.5f, ResourceParticleRiseCap.MaxRiseBlocks);
        Assert.Equal(0.20f, ResourceParticleRiseCap.PosOffsetY);
        Assert.Equal(0.03f, ResourceParticleRiseCap.PosOffsetYVariance);
        Assert.Equal(0.90f, ResourceParticleRiseCap.VelocityY);
        Assert.Equal(0.10f, ResourceParticleRiseCap.VelocityYVariance);
        Assert.Equal(0.65f, ResourceParticleRiseCap.LifeLength);
        Assert.Equal(0.05f, ResourceParticleRiseCap.LifeLengthVariance);

        // Closed envelope: 0.23 + 1.00 * 0.70 + 0.23 = 1.16 blocks.
        float envelope = ResourceParticleRiseCap.WorstCaseRise(
            posOffsetY: 0.20f, posOffsetYVariance: 0.03f,
            velocityY: 0.90f, velocityYVariance: 0.10f,
            lifeLength: 0.65f, lifeLengthVariance: 0.05f,
            size: 0.19f, sizeVariance: 0.04f);
        Assert.Equal(1.16f, envelope, 3);
        Assert.True(ResourceParticleRiseCap.IsWithinCap(envelope));

        // Previous envelope (0.55±0.08, 3.6±0.2, 1.0±0.1, size 0.19±0.04) rose ~5 blocks.
        float oldEnvelope = ResourceParticleRiseCap.WorstCaseRise(
            posOffsetY: 0.55f, posOffsetYVariance: 0.08f,
            velocityY: 3.6f, velocityYVariance: 0.2f,
            lifeLength: 1.0f, lifeLengthVariance: 0.1f,
            size: 0.19f, sizeVariance: 0.04f);
        Assert.Equal(5.04f, oldEnvelope, 3);
        Assert.False(ResourceParticleRiseCap.IsWithinCap(oldEnvelope));
    }

    [Fact]
    public void AnimalIndicatorFormatter_BuildSquareTokens_SeparatesSexPregnancyAndGeneration()
    {
        IReadOnlyList<AnimalSquareBadge> maleSquares = AnimalIndicatorFormatter.BuildSquareTokens(AnimalBiologicalState.Male, 4);
        Assert.Equal(2, maleSquares.Count);
        Assert.Equal(AnimalSquareKind.SexMale, maleSquares[0].Kind);
        Assert.Equal("\u2642", maleSquares[0].Text);
        Assert.Equal(AnimalSquareKind.Generation, maleSquares[1].Kind);
        Assert.Equal("IV", maleSquares[1].Text);

        IReadOnlyList<AnimalSquareBadge> pregnantSquares = AnimalIndicatorFormatter.BuildSquareTokens(AnimalBiologicalState.PregnantFemale, 2);
        Assert.Equal(3, pregnantSquares.Count);
        Assert.Equal(AnimalSquareKind.SexFemale, pregnantSquares[0].Kind);
        Assert.Equal("\u2640", pregnantSquares[0].Text);
        Assert.Equal(AnimalSquareKind.Pregnant, pregnantSquares[1].Kind);
        Assert.Equal("+", pregnantSquares[1].Text);
        Assert.Equal(AnimalSquareKind.Generation, pregnantSquares[2].Kind);
        Assert.Equal("II", pregnantSquares[2].Text);

        IReadOnlyList<AnimalSquareBadge> wildSquares = AnimalIndicatorFormatter.BuildSquareTokens(AnimalBiologicalState.Female, 0);
        Assert.Single(wildSquares);
        Assert.Equal(AnimalSquareKind.SexFemale, wildSquares[0].Kind);
    }

    [Fact]
    public void EntityHudClassifier_ClassifiesAndFiltersByConfiguredEntityType()
    {
        var drifter = new EntityHudDescriptor("game:drifter-normal", "EntityDrifter", IsPlayer: false, IsTraderOrNpc: false, IsAlive: true, 12f, 20f, IsHostileAi: true);
        var wolf = new EntityHudDescriptor("game:wolf-male", "EntityAgent", IsPlayer: false, IsTraderOrNpc: false, IsAlive: true, 10f, 10f, IsHostileAi: false);
        var deer = new EntityHudDescriptor("game:deer-elk-female", "EntityAgent", IsPlayer: false, IsTraderOrNpc: false, IsAlive: true, 16f, 16f, IsHostileAi: false);
        var trader = new EntityHudDescriptor("game:humanoid-trader-artisan", "EntityTrader", IsPlayer: false, IsTraderOrNpc: true, IsAlive: true, 20f, 20f, IsHostileAi: false);
        var player = new EntityHudDescriptor("game:player", "EntityPlayer", IsPlayer: true, IsTraderOrNpc: false, IsAlive: true, 15f, 15f, IsHostileAi: false);
        var dead = new EntityHudDescriptor("game:drifter-normal", "EntityDrifter", IsPlayer: false, IsTraderOrNpc: false, IsAlive: false, 0f, 20f, IsHostileAi: true);

        Assert.Equal(EntityHudCategory.Hostile, EntityHudClassifier.Classify(drifter));
        Assert.Equal(EntityHudCategory.Hostile, EntityHudClassifier.Classify(wolf));
        Assert.Equal(EntityHudCategory.PassiveFauna, EntityHudClassifier.Classify(deer));
        Assert.Equal(EntityHudCategory.TraderNpc, EntityHudClassifier.Classify(trader));
        Assert.Equal(EntityHudCategory.Player, EntityHudClassifier.Classify(player));
        Assert.Equal(EntityHudCategory.Excluded, EntityHudClassifier.Classify(dead));

        var filter = new EntityHealthBarFilter(
            Enabled: true,
            ShowHostiles: true,
            ShowPassiveFauna: false,
            ShowTradersAndNpcs: false,
            ShowPlayers: true,
            OnlyWhenDamaged: false,
            RequireSneak: false);

        Assert.True(EntityHudClassifier.ShouldShowHealthBar(EntityHudCategory.Hostile, 12f, 20f, isSneaking: false, filter));
        Assert.False(EntityHudClassifier.ShouldShowHealthBar(EntityHudCategory.PassiveFauna, 16f, 16f, isSneaking: true, filter));
        Assert.False(EntityHudClassifier.ShouldShowHealthBar(EntityHudCategory.TraderNpc, 20f, 20f, isSneaking: true, filter));
        Assert.True(EntityHudClassifier.ShouldShowHealthBar(EntityHudCategory.Player, 15f, 15f, isSneaking: false, filter));

        var damagedOnly = filter with { OnlyWhenDamaged = true, ShowPassiveFauna = true };
        Assert.False(EntityHudClassifier.ShouldShowHealthBar(EntityHudCategory.PassiveFauna, 16f, 16f, isSneaking: false, damagedOnly));
        Assert.True(EntityHudClassifier.ShouldShowHealthBar(EntityHudCategory.Hostile, 12f, 20f, isSneaking: false, damagedOnly));

        Assert.Equal("12/20", EntityHudClassifier.FormatHealthText(12f, 20f));
        Assert.Equal("0.4/20", EntityHudClassifier.FormatHealthText(0.4f, 20f));
    }

    [Fact]
    public void EntityHealthBarVisibilityState_RespectsLookAtAndLingerDelayAndAlwaysShowOption()
    {
        var state = new EntityHealthBarVisibilityState();

        // By default (alwaysShow = false), unlooked entities are hidden
        Assert.False(state.IsEntityVisible(entityId: 10, lookedAtEntityId: null, alwaysShow: false, nowMs: 1000, lingerSeconds: 2.5));

        // Looking at entity 10 makes it visible
        Assert.True(state.IsEntityVisible(entityId: 10, lookedAtEntityId: 10, alwaysShow: false, nowMs: 1000, lingerSeconds: 2.5));

        // After looking away, stays visible during the 2.5s (2500ms) linger window
        Assert.True(state.IsEntityVisible(entityId: 10, lookedAtEntityId: 20, alwaysShow: false, nowMs: 3499, lingerSeconds: 2.5));
        // Looking at entity 20 shows entity 20 immediately too
        Assert.True(state.IsEntityVisible(entityId: 20, lookedAtEntityId: 20, alwaysShow: false, nowMs: 3499, lingerSeconds: 2.5));

        // At exactly 1000 + 2500 = 3500ms, entity 10 expires while entity 20 lingers
        Assert.False(state.IsEntityVisible(entityId: 10, lookedAtEntityId: null, alwaysShow: false, nowMs: 3500, lingerSeconds: 2.5));
        Assert.True(state.IsEntityVisible(entityId: 20, lookedAtEntityId: null, alwaysShow: false, nowMs: 5998, lingerSeconds: 2.5));
        Assert.False(state.IsEntityVisible(entityId: 20, lookedAtEntityId: null, alwaysShow: false, nowMs: 5999, lingerSeconds: 2.5));

        // Zero linger hides immediately once not looked at
        Assert.True(state.IsEntityVisible(entityId: 30, lookedAtEntityId: 30, alwaysShow: false, nowMs: 7000, lingerSeconds: 0.0));
        Assert.False(state.IsEntityVisible(entityId: 30, lookedAtEntityId: null, alwaysShow: false, nowMs: 7001, lingerSeconds: 0.0));

        // AlwaysShow bypasses look-at requirement
        Assert.True(state.IsEntityVisible(entityId: 99, lookedAtEntityId: null, alwaysShow: true, nowMs: 8000, lingerSeconds: 2.5));

        state.Reset();
        Assert.False(state.IsEntityVisible(entityId: 20, lookedAtEntityId: null, alwaysShow: false, nowMs: 4000, lingerSeconds: 2.5));
    }

    [Fact]
    public void SlotSelectorOverlayPolicy_DrawsInactiveHatchOnlyOnUnmarkedPlayerSlotsWhenSelectorActive()
    {
        // Inactive when neither selector mode is active
        Assert.False(SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
            isPlayerSlot: true, isFavoriteModeActive: false, isLockModeActive: false, isFavorite: false, isLocked: false));

        // Never drawn on non-player grids (chests, crafting, etc.)
        Assert.False(SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
            isPlayerSlot: false, isFavoriteModeActive: true, isLockModeActive: false, isFavorite: false, isLocked: false));
        Assert.False(SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
            isPlayerSlot: false, isFavoriteModeActive: false, isLockModeActive: true, isFavorite: false, isLocked: false));

        // Favorite mode: hatch only slots without an active favorite mark (even if locked)
        Assert.True(SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
            isPlayerSlot: true, isFavoriteModeActive: true, isLockModeActive: false, isFavorite: false, isLocked: false));
        Assert.True(SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
            isPlayerSlot: true, isFavoriteModeActive: true, isLockModeActive: false, isFavorite: false, isLocked: true));
        Assert.False(SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
            isPlayerSlot: true, isFavoriteModeActive: true, isLockModeActive: false, isFavorite: true, isLocked: false));

        // Lock mode: hatch only unlocked slots (even if favorited)
        Assert.True(SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
            isPlayerSlot: true, isFavoriteModeActive: false, isLockModeActive: true, isFavorite: false, isLocked: false));
        Assert.True(SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
            isPlayerSlot: true, isFavoriteModeActive: false, isLockModeActive: true, isFavorite: true, isLocked: false));
        Assert.False(SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
            isPlayerSlot: true, isFavoriteModeActive: false, isLockModeActive: true, isFavorite: false, isLocked: true));
    }
}
