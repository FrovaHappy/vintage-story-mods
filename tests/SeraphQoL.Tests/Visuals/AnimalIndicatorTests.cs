using SeraphQoL.Visuals;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AnimalIndicatorTests
{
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
}
