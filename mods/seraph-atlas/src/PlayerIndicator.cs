using Cairo;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal readonly record struct PlayerStyle(bool Arrow, int Size, int Color, int Border, bool Pin)
{
    public static PlayerStyle From(AtlasClientConfig config)
    {
        string value = config.PlayerColor;
        int rgb = value is { Length: 7 } && value[0] == '#' && int.TryParse(value.AsSpan(1),
            System.Globalization.NumberStyles.AllowHexSpecifier, null, out int parsed) ? parsed : 0xffffff;
        return new(config.PlayerArrow, Math.Clamp(config.PlayerSize, 50, 250), rgb,
            Math.Clamp(config.PlayerBorderWidth, 0, 4), config.PinPlayer);
    }

    // The arrow tip and the classic symbol face opposite ways in texture space.
    public float Rotation(float yaw) => Arrow ? -yaw : MathF.PI - yaw;

    // Project the player's position onto the inset map rectangle along the same bearing.
    public static (float X, float Y) PinToEdge(float x, float y, float width, float height, float inset)
    {
        float cx = width / 2, cy = height / 2;
        if (cx <= inset || cy <= inset) return (cx, cy);
        float scale = Math.Max(Math.Abs(x - cx) / (cx - inset), Math.Abs(y - cy) / (cy - inset));
        return scale <= 1 ? (x, y) : (cx + (x - cx) / scale, cy + (y - cy) / scale);
    }
}

internal sealed class PlayerIndicator(ICoreClientAPI client, PlayerMapLayer layer, AtlasClientConfig config,
    Action<string> warn) : IDisposable
{
    private static PlayerIndicator? active;
    private readonly Harmony harmony = new("seraphatlas.player-indicator");
    private readonly Matrixf transform = new();
    private readonly Vec3d position = new();
    private readonly PlayerMapLayer players = layer;
    private readonly Vec4f fill = new(), edge = new();
    private Vec2f screen = new();
    private (LoadedTexture Glyph, LoadedTexture Border)? textures;
    private PlayerStyle style;
    private bool enabled, failed;
    private int reduction;

    internal static PlayerIndicator? Install(ICoreClientAPI client, PlayerMapLayer layer, AtlasClientConfig config,
        Action<string> warn)
    {
        if (active != null) return null;
        var patch = new PlayerIndicator(client, layer, config, warn);
        try
        {
            patch.harmony.Patch(AccessTools.Method(typeof(PlayerMapLayer), "Render"),
                prefix: new HarmonyMethod(typeof(PlayerIndicator), nameof(Before)),
                finalizer: new HarmonyMethod(typeof(PlayerIndicator), nameof(Restore)));
            return active = patch;
        }
        catch (Exception e)
        {
            patch.harmony.UnpatchAll(patch.harmony.Id);
            warn(e.Message);
            return null;
        }
    }

    public void Prepare(bool allowed)
    {
        enabled = allowed && !failed && (config.PlayerArrow || config.PinPlayer || config.PlayerSize != 100 ||
            config.PlayerBorderWidth != 2 || config.PlayerColor != "*");
        if (!enabled) return;
        var next = PlayerStyle.From(config);
        int factor = RuntimeEnv.GUIScale * next.Size <= 150 ? 2 : 1;
        if (textures != null && style == next && reduction == factor) return;
        try
        {
            if (textures == null || next.Arrow != style.Arrow || next.Border != style.Border || reduction != factor)
            {
                Clear();
                using var surface = new ImageSurface(Format.Argb32, 104, 104);
                using var ctx = new Context(surface);
                if (next.Arrow)
                {
                    ctx.SetSourceRGBA(1, 1, 1, 1);
                    ctx.MoveTo(52, 84);
                    ctx.LineTo(29, 24);
                    ctx.LineTo(52, 36);
                    ctx.LineTo(75, 24);
                    ctx.ClosePath();
                    ctx.Fill();
                }
                else client.Gui.Icons.DrawMapPlayer(ctx, 20, 20, 64, 64, [0, 0, 0, 0], [1, 1, 1, 1]);
                textures = MarkerShade.Upload(client, surface, next.Border, factor)
                    ?? throw new InvalidOperationException("Empty player icon");
                reduction = factor;
            }
            style = next;
            fill.Set((style.Color >> 16) / 255f, (style.Color >> 8 & 255) / 255f, (style.Color & 255) / 255f, 1);
            MarkerShade.SetTint(edge, style.Color);
        }
        catch (Exception e) { Disable(e); }
    }

    private void Disable(Exception error)
    {
        failed = true;
        enabled = false;
        warn(error.Message);
    }

    // Only collapse the local quad, and only for this call. The game still draws
    // tracked players with their own texture, colors and visibility rules.
    private static void Before(PlayerMapLayer __instance, GuiElementMap __0, LoadedTexture? ___ownPlayerTexture,
        MeshRef? ___quadModel, out int __state)
    {
        __state = 0;
        if (active is not { enabled: true } renderer || renderer.players != __instance || !__instance.Active ||
            ___ownPlayerTexture == null || ___quadModel == null || renderer.textures == null) return;
        try { renderer.Draw(__0, ___quadModel); }
        catch (Exception e) { renderer.Disable(e); return; }
        __state = ___ownPlayerTexture.Width;
        ___ownPlayerTexture.Width = 0;
    }

    private static void Restore(LoadedTexture? ___ownPlayerTexture, int __state)
    {
        if (__state > 0 && ___ownPlayerTexture != null) ___ownPlayerTexture.Width = __state;
    }

    private void Draw(GuiElementMap map, MeshRef quad)
    {
        var pos = client.World.Player.Entity.Pos;
        position.Set(pos.X, pos.Y, pos.Z);
        map.TranslateWorldPosToViewPos(position, ref screen);
        float scale = RuntimeEnv.GUIScale * style.Size / 100f;
        var bounds = map.Bounds;
        if (style.Pin)
            (screen.X, screen.Y) = PlayerStyle.PinToEdge(screen.X, screen.Y, (float)bounds.InnerWidth,
                (float)bounds.InnerHeight, (10 + style.Border) * scale);
        var render = client.Render;
        var shader = render.GetEngineShader(EnumShaderProgram.Gui);
        shader.UniformMatrix("projectionMatrix", render.CurrentProjectionMatrix);
        shader.Uniform("applyColor", 0);
        shader.Uniform("extraGlow", 0);
        shader.Uniform("noTexture", 0f);
        render.GlToggleBlend(true);
        float radius = 13 * scale;
        transform.Set(render.CurrentModelviewMatrix).Translate((float)bounds.renderX + screen.X,
            (float)bounds.renderY + screen.Y, 60).Scale(radius, radius, 0).RotateZ(style.Rotation(pos.Yaw));
        shader.UniformMatrix("modelViewMatrix", transform.Values);
        var pair = textures!.Value;
        if (style.Border > 0)
        {
            shader.Uniform("rgbaIn", edge);
            shader.BindTexture2D("tex2d", pair.Border.TextureId, 0);
            render.RenderMesh(quad);
        }
        shader.Uniform("rgbaIn", fill);
        shader.BindTexture2D("tex2d", pair.Glyph.TextureId, 0);
        render.RenderMesh(quad);
    }

    private void Clear()
    {
        if (textures is not { } pair) return;
        pair.Glyph.Dispose();
        pair.Border.Dispose();
        textures = null;
    }

    public void Dispose()
    {
        if (active != this) return;
        active = null;
        harmony.UnpatchAll(harmony.Id);
        Clear();
    }
}
