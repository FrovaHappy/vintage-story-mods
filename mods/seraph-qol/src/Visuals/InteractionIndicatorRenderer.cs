using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphQoL.Visuals;

internal sealed class InteractionIndicatorRenderer(ICoreClientAPI api, SeraphQoLModSystem mod) : IRenderer
{
    private LoadedTexture line = new(api);
    private LoadedTexture caption = new(api);
    private readonly Vec3d point = new();
    private readonly float[] torsoMatrix = new float[16];
    private LoadedTexture? knifeIcon;
    private readonly Vec4f tint = new(1, 1, 1, 1);
    private (string Text, string Warning, bool Gear, int Size) labelKey;
    private long useStart = -1;
    private long targetId;
    private long fadeUntil;
    private float barX, barY, barWidth;
    private bool gearBar;

    public double RenderOrder => 0.99;
    public int RenderRange => 10;

    public void Reset()
    {
        useStart = -1;
        fadeUntil = 0;
    }

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
#if SERAPH_INSTRUMENTATION
        using var timing = Modules.Diagnostics.Probe.For(api, "qol.client").Time("interaction.ms");
#endif
        var config = mod.ClientConfig;
        var client = api.World?.Player;
        if (!config.EnableInteractionIndicator || api.HideGuis || client?.Entity is not { Alive: true } player
            || player.RightHandItemSlot?.Itemstack?.Collectible is not ItemKnife knife)
        {
            Reset();
            return;
        }

        var slot = player.RightHandItemSlot;
        var left = client.InventoryManager?.OffhandHotbarSlot?.Itemstack ?? player.LeftHandItemSlot?.Itemstack;
        var target = client.CurrentEntitySelection?.Entity;
        var body = target is { Alive: false } ? target.GetInterface<IHarvestable>() : null;
        bool available = body?.IsHarvestable(slot, player) == true;
        var controls = player.Controls;
        bool usingKnife = controls.HandUse == EnumHandInteract.HeldItemInteract;
        // Warn from equipped items before the game starts the action or selects a target.
        bool gear = left?.Collectible is ItemTemporalGear
            || left?.Collectible?.Code is { Domain: "game", Path: "gear-temporal" };
        bool inserting = usingKnife && player.Attributes.GetBool("isInsertGear");
        long now = api.World!.ElapsedMilliseconds;
        if (usingKnife && useStart != controls.UsingBeginMS)
        {
            useStart = controls.UsingBeginMS;
            targetId = target?.EntityId ?? -1;
            fadeUntil = 0;
        }
        if (!usingKnife) useStart = -1;
        bool active = gear ? inserting : usingKnife && !inserting && available && target?.EntityId == targetId;
        float seconds = active && !gear ? knife.GetKnifeHarvestingSpeed(slot) * body!.GetHarvestDuration(slot, player) : 0;
        var plan = InteractionIndicator.Plan(config, available, gear, active, now - useStart, seconds);
        int size = (int)Math.Round(GuiElement.scaled(config.InteractionSize));
        float alpha = config.InteractionOpacity / 100f;
        if (plan.Progress == 0 && config.InteractionProgress && now < fadeUntil
            && (!config.InteractionWarningsOnly || (gearBar && config.InteractionWarnings)))
            DrawBar(1, alpha * (fadeUntil - now) / 180f);
        if (!plan.Visible) return;

        string text = config.InteractionName
            ? Lang.Get(plan.Gear ? "seraphqol:interaction-stability" : "seraphqol:interaction-harvest") : "";
        bool low = plan.Warning && !active && player.WatchedAttributes.GetTreeAttribute("health")?.GetFloat("currenthealth") <= 2;
        string warning = plan.Warning ? Lang.Get(low ? "seraphqol:interaction-low" : "seraphqol:interaction-risk") : "";
        if (labelKey != (text, warning, plan.Gear, size))
        {
            MakeCaption(text, warning, plan.Gear, size);
            labelKey = (text, warning, plan.Gear, size);
        }
        float scale = Math.Min(1f, (api.Render.FrameWidth - 8f) / caption.Width);
        float w = caption.Width * scale, h = caption.Height * scale;
        float x = api.Render.FrameWidth * .5f;
        float y = InteractionIndicator.WarningBottom(api.Render.FrameHeight, h, (float)GuiElement.scaled(32));
        if (!plan.Gear && !Anchor(target!, out x, out y)) return;
        x = Math.Clamp(x, w / 2, Math.Max(w / 2, api.Render.FrameWidth - w / 2));
        y = Math.Clamp(y, h + 4, Math.Max(h + 4, api.Render.FrameHeight - 8));
        tint.Set(alpha, alpha, alpha, alpha);
        api.Render.Render2DTexturePremultipliedAlpha(caption.TextureId, x - w / 2, y - h, w, h, 51, tint);
        if (!plan.Gear && knifeIcon != null)
        {
            float iconX = x - w / 2 + 4 * scale, iconY = y - h + 2 * scale;
            float side = size * scale;
            float shadow = Math.Max(1, side / 16);
            tint.Set(0, 0, 0, alpha);
            api.Render.Render2DTexturePremultipliedAlpha(knifeIcon.TextureId, iconX + shadow, iconY + shadow, side, side, 51, tint);
            tint.Set(alpha, .98f * alpha, .91f * alpha, alpha);
            api.Render.Render2DTexturePremultipliedAlpha(knifeIcon.TextureId, iconX, iconY, side, side, 52, tint);
        }
        if (plan.Progress > 0)
        {
            barWidth = Math.Max(size * 3f, w - 6);
            barX = x - barWidth / 2;
            barY = y;
            gearBar = plan.Gear;
            if (plan.Progress == 1 && fadeUntil == 0) fadeUntil = now + 180;
            if (fadeUntil == 0 || now < fadeUntil)
                DrawBar(plan.Progress, alpha * (fadeUntil == 0 ? 1 : (fadeUntil - now) / 180f));
        }
    }

    private bool Anchor(Entity target, out float x, out float y)
    {
        x = y = 0;
        var render = api.Render;
        if (render.PerspectiveProjectionMat == null || render.PerspectiveViewMat == null) return false;
        var bounds = new IndicatorBounds();
        if (target.Properties?.Client?.Renderer is EntityShapeRenderer renderer
            && target.AnimManager?.Animator is ClientAnimator animator)
        {
            IncludePart(renderer, animator, "Body", ref bounds);
            if (!bounds.HasPoints) IncludePart(renderer, animator, "Torso", ref bounds);
            if (bounds.HasPoints) IncludePart(renderer, animator, "rear", ref bounds);
        }
        if (!bounds.HasPoints)
        {
            var box = target.SelectionBox ?? target.CollisionBox;
            point.Set(target.Pos.X + ((box?.X1 + box?.X2) ?? 0) / 2,
                target.Pos.InternalY + (box?.Y2 ?? .5f),
                target.Pos.Z + ((box?.Z1 + box?.Z2) ?? 0) / 2);
            Project(ref bounds);
        }
        x = (float)bounds.Center;
        // Leave room for the vanilla interaction hint above the reticle.
        y = Math.Min((float)bounds.Top - (float)GuiElement.scaled(12),
            render.FrameHeight * .5f - (float)GuiElement.scaled(108));
        return bounds.HasPoints;
    }

    private void Project(ref IndicatorBounds bounds)
    {
        var render = api.Render;
        var p = MatrixToolsd.Project(point, render.PerspectiveProjectionMat, render.PerspectiveViewMat,
            render.FrameWidth, render.FrameHeight);
        if (p.Z > 0) bounds.Include(p.X, render.FrameHeight - p.Y);
    }

    private void IncludePart(EntityShapeRenderer renderer, ClientAnimator animator, string name, ref IndicatorBounds bounds)
    {
        var pose = animator.GetPosebyName(name);
        if (pose?.AnimModelMatrix is not { Length: 16 } matrix || matrix[15] == 0
            || pose.ForElement?.From is not { Length: 3 } from || pose.ForElement.To is not { Length: 3 } to)
            return;

        Mat4f.Mul(torsoMatrix, renderer.ModelMat, matrix);
        var camera = api.World.Player.Entity.CameraPos;
        for (int i = 0; i < 8; i++)
        {
            var corner = InteractionIndicator.Corner(torsoMatrix, to[0] - from[0], to[1] - from[1], to[2] - from[2], i);
            point.Set(camera.X + corner.X, camera.Y + corner.Y, camera.Z + corner.Z);
            Project(ref bounds);
        }
    }

    private void MakeCaption(string text, string warning, bool gear, int size)
    {
        if (!gear && knifeIcon == null)
        {
            var asset = new AssetLocation("seraphqol", "textures/icons/knife-blood-fill.svg");
            if (api.Assets.TryGet(asset) != null) knifeIcon = api.Gui.LoadSvg(asset, 128, 128, 128, 128, null);
        }
        var font = mod.ClientTheme.HudFont(mod.ClientConfig.InteractionSize * .64);
        var name = font.GetTextExtents(text);
        var risk = font.GetTextExtents(warning);
        double row = size + (text.Length == 0 ? 0 : size * .18 + name.Width);
        int width = (int)Math.Ceiling(Math.Max(row, risk.Width)) + 8;
        int height = size + 6 + (warning.Length == 0 ? 0 : size);
        using var surface = new Cairo.ImageSurface(Cairo.Format.Argb32, width, height);
        using var ctx = new Cairo.Context(surface);
        font.SetupContext(ctx);
        for (int pass = 1; pass >= 0; pass--)
        {
            double offset = pass * Math.Max(1, size / 16d);
            double x = (width - row) / 2 + offset, y = 2 + offset;
            if (pass == 1) ctx.SetSourceRGBA(0, 0, 0, .95);
            else ctx.SetSourceRGBA(1, .98, .91, 1);
            if (gear)
            {
                // ShowText leaves a current point; Arc would connect it to the gear.
                ctx.NewPath();
                ctx.LineWidth = size * .14;
                ctx.Arc(x + size * .5, y + size * .5, size * .27, 0, Math.Tau);
                ctx.Stroke();
                for (int i = 0; i < 8; i++)
                {
                    double dx = Math.Cos(i * Math.PI / 4), dy = Math.Sin(i * Math.PI / 4);
                    ctx.MoveTo(x + size * (.5 + dx * .29), y + size * (.5 + dy * .29));
                    ctx.LineTo(x + size * (.5 + dx * .43), y + size * (.5 + dy * .43));
                    ctx.Stroke();
                }
            }
            ctx.MoveTo(x + size * 1.18 - name.XBearing, y + (size - name.Height) / 2 - name.YBearing);
            ctx.ShowText(text);
            if (warning.Length == 0) continue;
            if (pass == 0) ctx.SetSourceRGBA(1, .46, .34, 1);
            ctx.MoveTo((width - risk.Width) / 2 + offset - risk.XBearing, y + size + (size - risk.Height) / 2 - risk.YBearing);
            ctx.ShowText(warning);
        }
        api.Gui.LoadOrUpdateCairoTexture(surface, true, ref caption);
    }

    private void DrawBar(float progress, float alpha)
    {
        if (line.TextureId <= 0)
        {
            using var surface = new Cairo.ImageSurface(Cairo.Format.Argb32, 2, 2);
            using var ctx = new Cairo.Context(surface);
            ctx.SetSourceRGBA(1, 1, 1, 1);
            ctx.Paint();
            api.Gui.LoadOrUpdateCairoTexture(surface, true, ref line);
        }
        float u = (float)GuiElement.scaled(1);
        tint.Set(0, 0, 0, alpha * .8f);
        api.Render.Render2DTexturePremultipliedAlpha(line.TextureId, barX, barY + u, barWidth, 2*u, 50, tint);
        tint.Set(.68f * alpha, .68f * alpha, .68f * alpha, alpha);
        api.Render.Render2DTexturePremultipliedAlpha(line.TextureId, barX, barY, barWidth, 2*u, 51, tint);
        if (gearBar) tint.Set(.32f * alpha, alpha, .89f * alpha, alpha);
        else tint.Set(alpha, .98f * alpha, .91f * alpha, alpha);
        api.Render.Render2DTexturePremultipliedAlpha(line.TextureId, barX, barY - u, barWidth * progress, 4*u, 52, tint);
    }

    public void Dispose()
    {
        caption.Dispose();
        knifeIcon?.Dispose();
        line.Dispose();
    }
}
