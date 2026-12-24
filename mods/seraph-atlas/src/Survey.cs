using System.Collections;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal readonly record struct Mineral(string Code, int Level, double PerMille, int NativeIndex = -1);

internal sealed class Survey
{
    internal readonly Dictionary<(int X, int Z), Mineral[]> Cells = [];
    internal readonly HashSet<string> Codes = [];
    internal readonly HashSet<(int X, int Z)> Together = [];

    internal static string? Toggle(string? current, string code) => current == code ? null : code;

    // ProspectTogether supplies a band only; use its midpoint on the game's gradient.
    internal static int BandIndex(int level) => level == 1 ? 2 : Math.Min(99, 10 + (level - 2) * 20);

    internal static int Gradient(Mineral[] values, string? selected)
    {
        int index = selected == null ? 0 : -1;
        foreach (var mineral in values)
        {
            if (selected != null && mineral.Code != selected) continue;
            index = Math.Max(index, mineral.NativeIndex >= 0 ? mineral.NativeIndex : BandIndex(mineral.Level));
        }
        return index;
    }

    internal void Add(PropickReading sample)
    {
        var values = new List<Mineral>();
        foreach (var (code, ore) in sample.OreReadings)
        {
            double factor = ore.TotalFactor;
            if (!(factor > PropickReading.MentionThreshold) || !double.IsFinite(factor)) continue;
            int level = factor <= .025 ? 1 : 2 + (int)Math.Min(5, factor * 7.5);
            values.Add(new(code, level, ore.PartsPerThousand, (int)Math.Min(99, factor * 150)));
            Codes.Add(code);
        }
        Cells[((int)Math.Floor(sample.Position.X / 32), (int)Math.Floor(sample.Position.Z / 32))] = values.ToArray();
    }

    // ProspectTogether 2.2.1 exposes public fields. Require the visibility flag,
    // and never turn a chunk coordinate into a fabricated pick position.
    internal static object? Field(object? source, string name) =>
        source?.GetType().GetField(name)?.GetValue(source);

    internal void Include(IEnumerable<object> entries)
    {
        foreach (var info in entries)
        {
            if (Field(info, "hidden") is not false || Field(info, "Chunk") is not { } chunk ||
                Field(chunk, "X") is not int x || Field(chunk, "Z") is not int z ||
                Cells.ContainsKey((x, z)) || Field(info, "Values") is not IEnumerable ores) continue;
            var values = new List<Mineral>();
            foreach (var ore in ores)
            {
                if (Field(ore, "Name") is not string name || !name.StartsWith("game:ore-", StringComparison.Ordinal) ||
                    name.Length <= 9 || Field(ore, "AbsoluteDensity") is not double density ||
                    !double.IsFinite(density) || density < 0) continue;
                int level = Convert.ToInt32(Field(ore, "RelativeDensity"));
                if (level is < 1 or > 7) continue;
                values.Add(new(name[9..], level, density));
                Codes.Add(name[9..]);
            }
            Together.Add((x, z));
            Cells[(x, z)] = values.ToArray();
        }
    }
}
