using System.Reflection.Emit;
using HarmonyLib;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

// Vanilla draws a translated black quad immediately before the colored glyph.
// Change only its alpha, once per white backing actually drawn by Atlas.
internal sealed class MarkerShadowPatch : IDisposable
{
    private static MarkerShadowPatch? active;
    private readonly Harmony harmony = new("seraphatlas.marker-shadow");
    internal readonly HashSet<Waypoint> White = new(ReferenceEqualityComparer.Instance);

    internal static float Alpha(Waypoint point) => active?.White.Remove(point) == true ? 0f : .6f;

    internal static MarkerShadowPatch? Install(Action<string> warn)
    {
        if (active != null) return null;
        var patch = new MarkerShadowPatch();
        try
        {
            patch.harmony.Patch(AccessTools.Method(typeof(WaypointMapComponent), "Render"),
                transpiler: new HarmonyMethod(typeof(MarkerShadowPatch), nameof(Transpile)));
            return active = patch;
        }
        catch (Exception e)
        {
            patch.harmony.UnpatchAll(patch.harmony.Id);
            warn(e.Message);
            return null;
        }
    }

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        bool FloatAt(int i, float value) => code[i].opcode == OpCodes.Ldc_R4 && Equals(code[i].operand, value);
        int index = Enumerable.Range(3, code.Count - 4).Single(i =>
            FloatAt(i - 3, 0) && FloatAt(i - 2, 0) && FloatAt(i - 1, 0) && FloatAt(i, .6f)
            && code[i + 1].opcode == OpCodes.Newobj
            && code[i + 1].operand is System.Reflection.ConstructorInfo ctor && ctor.DeclaringType == typeof(Vec4f));
        var field = AccessTools.Field(typeof(WaypointMapComponent), "waypoint")
            ?? throw new MissingFieldException("WaypointMapComponent.waypoint");
        code[index].opcode = OpCodes.Ldarg_0;
        code[index].operand = null;
        code.Insert(index + 1, new CodeInstruction(OpCodes.Ldfld, field));
        code.Insert(index + 2, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(MarkerShadowPatch), nameof(Alpha))));
        return code;
    }

    public void Dispose()
    {
        if (active != this) return;
        active = null;
        White.Clear();
        harmony.UnpatchAll(harmony.Id);
    }
}
