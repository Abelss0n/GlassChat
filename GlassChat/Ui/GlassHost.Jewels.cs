using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Glasswork;

namespace GlassChat.Ui;

public sealed partial class GlassHost
{
    // Private keys keep saved Glasswork names independent of the display names.
    private sealed record JewelTheme(string Key, string Name, uint Background, uint Tint, uint Fill,
        uint Accent, uint Selected, bool Mosaic = false, bool Prismatic = false, Scene? Artwork = null);

    private sealed record Scene(string Name, Vector2 Anchor, uint Glow, uint Rim, uint Highlight,
        float Opacity = 0.58f, float CornerExtent = 1f, bool Eclipse = false)
    {
        public readonly string Background = $"GlassChat.{Name}.png";
        public readonly string Corner = $"GlassChat.{Name}Corner.png";
    }

    private static readonly JewelTheme[] JewelThemes =
    [
        new("glasschat.stained", "Stained", 0x0B0A20, 0x181735, 0x40305D, 0xBA83FF, 0x66259D, Mosaic: true),
        new("glasschat.diamond", "Diamond", 0x151D30, 0x283656, 0x526481, 0xF0F8FF, 0x627594, Prismatic: true),
        new("glasschat.amethyst", "Amethyst", 0x190C28, 0x421961, 0x622F82, 0xCD83FF, 0x882AC2),
        new("glasschat.sapphire", "Sapphire", 0x06112A, 0x102C61, 0x224C8B, 0x55AAFF, 0x1055CD),
        new("glasschat.emerald", "Emerald", 0x031C18, 0x034234, 0x0C614D, 0x42F3B5, 0x008047),
        new("glasschat.abyssal", "Abyssal", 0x020C16, 0x031E30, 0x0A4959, 0x56F5FF, 0x008C92,
            Artwork: new("Abyssal", new(0.844f, 0.254f), 0x00BADF, 0x66F8FF, 0xEBFFFF)),
        new("glasschat.sakura", "Sakura", 0x140813, 0x2C0E20, 0x672139, 0xFFA7BB, 0xCA325F,
            Artwork: new("Sakura", new(0.805f, 0.274f), 0xF45984, 0xFFBD95, 0xFFF4D9)),
        new("glasschat.voidling", "Voidling", 0x07040C, 0x13081F, 0x492161, 0xD494FF, 0x9025D1,
            Artwork: new("Voidling", new(0.797f, 0.433f), 0xA12FFF, 0xDEA9FF, 0xFBE6FF, Opacity: 0.82f, CornerExtent: 0.58f, Eclipse: true)),
        new("glasschat.onyx", "Onyx", 0x09090B, 0x101013, 0x38383C, 0xB8B8BD, 0x49494E),
        new("glasschat.ruby", "Ruby", 0x220310, 0x520518, 0x82132D, 0xFF3957, 0xBD002A),
    ];

    private JewelTheme? Jewel;

    // The artwork's edge is about 60 source pixels thick. Reserve space for
    // the widest sections and the input strip's four-pixel overhang.
    private const float MosaicScale = 0.235f;
    public float GlassFrameInset => !Enabled ? 0f : Jewel switch
    {
        { Mosaic: true } => MathF.Ceiling((72f * MosaicScale + 4f) * ImGuiHelpers.GlobalScale),
        { Prismatic: true } => MathF.Ceiling(12f * ImGuiHelpers.GlobalScale),
        { Artwork: not null } => MathF.Ceiling(21f * ImGuiHelpers.GlobalScale),
        _ => 0f,
    };

    public bool PushGlassFramePadding(bool useGlass)
    {
        if (!useGlass || GlassFrameInset == 0f)
            return false;

        var padding = Vector2.Max(ImGui.GetStyle().WindowPadding, new Vector2(GlassFrameInset));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, padding);
        return true;
    }

    // Restore the caller's style immediately after Begin so child windows,
    // popups and tooltips don't inherit the frame's extra space.
    public static void RestoreGlassFramePadding(ref bool pushed)
    {
        if (!pushed)
            return;
        ImGui.PopStyleVar();
        pushed = false;
    }

    private void ApplyJewel(JewelTheme theme)
    {
        var accent = Color.FromHex(theme.Accent, 1f);
        var tint = Color.FromHex(theme.Tint, 1f);
        CurrentLook.Background = Color.FromHex(theme.Background, 1f);
        CurrentLook.SecondaryBackground = tint;
        CurrentLook.Accent = accent;
        CurrentLook.Fill = Color.FromHex(theme.Fill, 0.55f);
        CurrentLook.Separator = accent.WithAlpha(0.45f);
        CurrentLook.PanelBorder = accent.WithAlpha(0.65f);
        CurrentLook.PanelMaterial = CurrentLook.PanelMaterial with
        {
            Tint = tint,
            TintAmount = theme.Mosaic ? 0.60f : 0.68f,
            Amount = 0.5f,
        };
    }

    private void DrawJewelFrame(float opacity, bool mosaic)
    {
        var draw = ImGui.GetWindowDrawList();
        var min = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var max = min + size;
        var scale = ImGuiHelpers.GlobalScale;
        var radius = ImGui.GetStyle().WindowRounding;
        var accent = CurrentLook.Accent;
        var alpha = opacity * ImGui.GetStyle().Alpha;

        // Use the full window for this pass only. The normal content clip would
        // cut the rim off, especially along the sides of a scrolling child.
        ImGui.PushClipRect(min, max, false);
        try
        {
            if (mosaic && DrawMosaic(draw, min, size, alpha))
                return;

            if (Jewel?.Artwork is { } scene)
            {
                DrawScene(scene, draw, min, size, radius, scale, alpha);
                return;
            }

            if (Jewel?.Prismatic == true)
            {
                // A cool wash keeps bright scenery from flattening the silver edges.
                draw.AddRectFilled(min, max, Color.FromHex(0x1C294B, alpha * 0.21f).ToAbgr(), radius);
                DrawDiamondReflections(draw, min, max, radius, scale, alpha);
                return;
            }

            var inset = new Vector2(2f * scale);
            draw.AddRect(min + inset, max - inset, accent.WithAlpha(0.14f * alpha).ToAbgr(),
                MathF.Max(0f, radius - inset.X), ImDrawFlags.None, 3f * scale);
            draw.AddRect(min, max, accent.WithAlpha(0.86f * alpha).ToAbgr(), radius, ImDrawFlags.None, 1.3f * scale);

            // Reflected light fades toward the centre, away from the transcript.
            var edge = MathF.Max(radius, inset.X);
            var depth = MathF.Min(24f * scale, size.Y * 0.22f);
            var shine = accent.WithAlpha(0.18f * alpha).ToAbgr();
            var clear = accent.WithAlpha(0f).ToAbgr();
            draw.AddRectFilledMultiColor(min + new Vector2(edge, 1), new Vector2(max.X - edge, min.Y + depth),
                shine, shine, clear, clear);
            draw.AddRectFilledMultiColor(new Vector2(min.X + edge, max.Y - depth), max - new Vector2(edge, 1),
                clear, clear, shine, shine);
            var glint = accent.Lighten(0.36f).WithAlpha(0.8f * alpha).ToAbgr();
            var middle = min.X + size.X * 0.58f;
            draw.AddRectFilledMultiColor(new Vector2(min.X + edge, min.Y), new Vector2(middle, min.Y + scale),
                clear, glint, glint, clear);
            draw.AddRectFilledMultiColor(new Vector2(middle, min.Y), new Vector2(max.X - edge, min.Y + scale),
                glint, clear, clear, glint);

        }
        finally
        {
            ImGui.PopClipRect();
        }
    }

    // Keep the facets on the inside of the rim. Short windows scale the
    // reflections down together so opposite corners never overlap.
    private static void DrawDiamondReflections(ImDrawListPtr draw, Vector2 min, Vector2 max,
        float radius, float scale, float alpha)
    {
        var size = max - min;
        var cut = MathF.Max(radius, 11f * scale);
        var unit = MathF.Min(scale, MathF.Min((size.X - 2 * cut) / 124f, (size.Y - 2 * cut) / 76f));
        if (unit <= 0f)
            return;

        var white = Color.FromHex(0xFFFFFF, alpha * 0.96f).ToAbgr();
        var frost = Color.FromHex(0xD2EAFF, alpha * 0.40f).ToAbgr();
        var clear = Color.FromHex(0xD2EAFF, 0f).ToAbgr();
        var inset = new Vector2(4f * unit);
        draw.AddRect(min + inset, max - inset, Color.FromHex(0x98BCFF, 0.13f * alpha).ToAbgr(),
            cut, ImDrawFlags.None, 7f * unit);
        draw.AddRect(min, max, white, cut, ImDrawFlags.None, 1.5f * unit);
        draw.AddRect(min + inset, max - inset, frost, cut - inset.X, ImDrawFlags.None, unit);

        // A few irregularly spaced points of light along the polished rims.
        ReadOnlySpan<float> lights = [0.11f, 0.27f, 0.45f, 0.66f, 0.79f];
        foreach (var fraction in lights)
        {
            var centre = min.X + fraction * size.X;
            var span = MathF.Min(34f * unit, size.X * 0.09f);
            var depth = MathF.Min(10f * unit, size.Y * 0.12f);
            draw.AddRectFilledMultiColor(new(centre - span, min.Y), new(centre, min.Y + depth), clear, white, clear, clear);
            draw.AddRectFilledMultiColor(new(centre, min.Y), new(centre + span, min.Y + depth), white, clear, clear, clear);
            centre = max.X - fraction * size.X;
            draw.AddRectFilledMultiColor(new(centre - span, max.Y - depth), new(centre, max.Y), clear, clear, white, clear);
            draw.AddRectFilledMultiColor(new(centre, max.Y - depth), new(centre + span, max.Y), clear, clear, clear, white);
        }

        for (var i = 0; i < 4; i++)
        {
            var left = (i & 1) == 0;
            var top = i < 2;
            var origin = new Vector2(left ? min.X : max.X, top ? min.Y : max.Y);
            var x = new Vector2(left ? unit : -unit, 0f);
            var y = new Vector2(0f, top ? unit : -unit);
            var a = origin + new Vector2(left ? cut : -cut, 0) + y;
            var b = origin + new Vector2(0, top ? cut : -cut) + x;
            var bevel = (a + b) * 0.5f + (x + y) * 6f;
            // ImGui needs clockwise winding for anti-aliased fills, including
            // the reflected copies on the opposite side of the window.
            var mirrored = left != top;
            draw.AddTriangleFilled(mirrored ? a : b, mirrored ? b : a, bevel, frost);
            draw.AddLine(a, b, white, 1.6f * unit);
            DrawPrism(draw, a, a + x * 26f, a + y * 6f + x * 7f, alpha * 0.78f);
            DrawPrism(draw, b, b + y * 23f, b + x * 8f + y * 3f, alpha);

            // Long diagonal flashes stop short of the transcript on the left.
            var side = b + y * (left == top ? 16f : 10f);
            var tip = side + x * (left ? 10f : 27f) + y * 19f;
            DrawPrism(draw, side, side + y * 12f, tip, alpha * 0.68f);
            draw.AddLine(bevel, tip, frost, unit);
            var mid = new Vector2(b.X, min.Y + size.Y * (top ? 0.34f : 0.72f));
            DrawPrism(draw, mid - y * 11f, mid + y * 12f, mid + x * 4f, alpha * 0.82f);
        }
    }

    private static void DrawPrism(ImDrawListPtr draw, Vector2 start, Vector2 end, Vector2 tip, float alpha)
    {
        // Draw each fan clockwise, even when its corner has been mirrored.
        var axis = end - start;
        var ray = tip - start;
        if (axis.X * ray.Y < axis.Y * ray.X)
            (start, end) = (end, start);
        ReadOnlySpan<uint> spectrum = [0xC98FFF, 0x72BCFF, 0x8DFFF9, 0xFFFAB0, 0xFF9CBE];
        var point = start;
        for (var band = 0; band < spectrum.Length; band++)
        {
            var next = Vector2.Lerp(start, end, (band + 1f) / spectrum.Length);
            draw.AddTriangleFilled(point, next, tip, Color.FromHex(spectrum[band], alpha).ToAbgr());
            point = next;
        }
    }

    private static void DrawScene(Scene scene, ImDrawListPtr draw, Vector2 min, Vector2 size,
        float radius, float scale, float alpha)
    {
        var max = min + size;
        const float cornerSize = 58f;
        var unit = MathF.Min(scale, MathF.Min(size.X, size.Y) / (2f * cornerSize));
        if (unit <= 0f)
            return;

        var sky = Plugin.TextureProvider.GetFromManifestResource(typeof(GlassHost).Assembly,
            scene.Background).GetWrapOrDefault();
        if (sky != null)
        {
            // Crop around the focal point without stretching the art. It stays
            // at the same relative position in both wide chat and tall pop-outs.
            var ratio = size.X * sky.Height / (size.Y * sky.Width);
            var span = Vector2.Min(Vector2.One, new Vector2(ratio, 1f / ratio));
            var anchor = scene.Anchor;
            var uv = anchor * (Vector2.One - span);
            draw.AddImageRounded(sky.Handle, min, max, uv, uv + span,
                Color.FromHex(0xFFFFFF, scene.Opacity * alpha).ToAbgr(), radius, ImDrawFlags.RoundCornersAll);

            if (scene.Eclipse)
            {
                // Feather a dark veil over the bright rim, following the artwork's
                // crop. The eclipse radius is about 58 pixels in the 1536px sky.
                var centre = min + size * anchor;
                var eclipse = size.X / span.X * (58f / 1536f);
                var veil = Color.FromHex(0x080411, 0.045f * alpha).ToAbgr();
                for (var i = 0; i < 5; i++)
                    draw.AddCircleFilled(centre, eclipse * (1.05f + i * 0.1f), veil);
            }
        }

        var inset = new Vector2(5f * unit);
        var rounding = MathF.Max(radius - inset.X, 3f * unit);
        draw.AddRect(min + inset, max - inset, Color.FromHex(scene.Glow, 0.055f * alpha).ToAbgr(),
            rounding, ImDrawFlags.None, 10f * unit);
        draw.AddRect(min + inset, max - inset, Color.FromHex(scene.Eclipse ? 0xB048FFu : scene.Glow, 0.09f * alpha).ToAbgr(),
            rounding, ImDrawFlags.None, 5f * unit);
        draw.AddRect(min + inset, max - inset, Color.FromHex(scene.Eclipse ? 0xBF65FFu : scene.Glow, 0.16f * alpha).ToAbgr(),
            rounding, ImDrawFlags.None, 3f * unit);
        draw.AddRect(min + inset, max - inset, Color.FromHex(scene.Rim, 0.92f * alpha).ToAbgr(),
            rounding, ImDrawFlags.None, 1.2f * unit);

        // Stationary glints stay clear of the corners even on narrow pop-outs.
        var halfWidth = MathF.Min(30f * unit, (size.X - 2f * cornerSize * unit) * 0.12f);
        if (halfWidth > 1f)
        {
            var clear = Color.FromHex(scene.Eclipse ? 0xCE80FFu : scene.Glow, 0f).ToAbgr();
            var light = Color.FromHex(scene.Highlight, 0.82f * alpha).ToAbgr();
            var along = new Vector2(halfWidth, 0f);
            var across = new Vector2(0f, 4f * unit);
            foreach (var fraction in (ReadOnlySpan<float>)[0.32f, 0.79f])
            {
                var x = (size.X - 2f * cornerSize * unit) * fraction + cornerSize * unit;
                var offset = new Vector2(x, inset.Y);
                foreach (var point in (ReadOnlySpan<Vector2>)[min + offset, max - offset])
                {
                    draw.AddRectFilledMultiColor(point - along - across, point, clear, clear, light, clear);
                    draw.AddRectFilledMultiColor(point - across, point + along, clear, clear, clear, light);
                    draw.AddRectFilledMultiColor(point - along, point + across, clear, light, clear, clear);
                    draw.AddRectFilledMultiColor(point, point + along + across, light, clear, clear, clear);
                }
            }
        }
        inset += new Vector2(2f * unit);
        draw.AddRect(min + inset, max - inset, Color.FromHex(scene.Eclipse ? 0xA452DEu : scene.Glow, 0.58f * alpha).ToAbgr(), rounding);

        var crystal = Plugin.TextureProvider.GetFromManifestResource(typeof(GlassHost).Assembly,
            scene.Corner).GetWrapOrDefault();
        if (crystal == null)
            return;

        // Voidling has transparent margins. The other sprites fill the texture.
        var extent = scene.CornerExtent;
        // Mirror its UVs so all four gems stay square at every UI scale.
        var corner = new Vector2(cornerSize * unit);
        var colour = Color.FromHex(0xFFFFFF, alpha).ToAbgr();
        for (var i = 0; i < 4; i++)
        {
            var right = (i & 1) != 0;
            var lower = (i & 2) != 0;
            var pos = new Vector2(right ? max.X - corner.X : min.X, lower ? max.Y - corner.Y : min.Y);
            var start = new Vector2(right ? extent : 0f, lower ? extent : 0f);
            draw.AddImage(crystal.Handle, pos, pos + corner, start, new Vector2(extent) - start, colour);
            if (!scene.Eclipse)
                continue;

            // Keep the jewel's facets crisp when the filigree is downsampled.
            var gem = new Vector2(right ? max.X : min.X, lower ? max.Y : min.Y)
                      + new Vector2(right ? -11 : 11, lower ? -11 : 11) * unit;
            var dx = new Vector2(4f * unit, 0f);
            var dy = new Vector2(0f, 5f * unit);
            draw.AddTriangleFilled(gem - dy, gem + dx, gem, Color.FromHex(0xF3CEFF, alpha).ToAbgr());
            draw.AddTriangleFilled(gem, gem + dx, gem + dy, Color.FromHex(0x9827E1, alpha).ToAbgr());
            draw.AddTriangleFilled(gem, gem + dy, gem - dx, Color.FromHex(0x5B109C, alpha).ToAbgr());
            draw.AddTriangleFilled(gem - dx, gem - dy, gem, Color.FromHex(0xC566FF, alpha).ToAbgr());
        }
    }

    private static bool DrawMosaic(ImDrawListPtr draw, Vector2 min, Vector2 size, float alpha)
    {
        var texture = Plugin.TextureProvider.GetFromManifestResource(typeof(GlassHost).Assembly,
            "GlassChat.StainedFrame.png").GetWrapOrDefault();
        if (texture == null)
            return false;

        // Nine-slice the 1536x1024 artwork. Keep the corner flourishes at a
        // constant UI scale, shrinking them together on a minimised window.
        var unit = ImGuiHelpers.GlobalScale * MosaicScale;
        unit = MathF.Min(unit, MathF.Min(size.X / 440f, size.Y / 256f));
        if (unit <= 0f)
            return false;

        // Centre-crop instead of squashing the panes in wide or minimised
        // windows. The texture sits between live glass and the message layer.
        var panes = Plugin.TextureProvider.GetFromManifestResource(typeof(GlassHost).Assembly,
            "GlassChat.StainedPanes.png").GetWrapOrDefault();
        if (panes != null)
        {
            var inset = new Vector2(22f * unit);
            var extent = size - 2f * inset;
            var ratio = extent.X * panes.Height / (extent.Y * panes.Width);
            var uv = 0.5f * Vector2.Min(Vector2.One, new Vector2(ratio, 1f / ratio));
            draw.AddImage(panes.Handle, min + inset, min + size - inset,
                new Vector2(0.5f) - uv, new Vector2(0.5f) + uv, Color.FromHex(0xFFFFFF, 0.26f * alpha).ToAbgr());
        }
        var corner = new Vector2(220f, 128f) * unit;
        ReadOnlySpan<float> u = [0f, 220f / 1536f, 1f - 220f / 1536f, 1f];
        ReadOnlySpan<float> v = [0f, 0.125f, 0.875f, 1f];
        ReadOnlySpan<float> x = [0f, corner.X, size.X - corner.X, size.X];
        ReadOnlySpan<float> y = [0f, corner.Y, size.Y - corner.Y, size.Y];
        var colour = Color.FromHex(0xFFFFFF, alpha).ToAbgr();
        for (var row = 0; row < 3; row++)
        for (var col = 0; col < 3; col++)
        {
            if (row == 1 && col == 1)
                continue;

            // Mirror long runs an odd number of times so each end still
            // meets its own corner and wide windows retain small panes.
            var start = new Vector2(x[col], y[row]);
            var end = new Vector2(x[col + 1], y[row + 1]);
            var uv0 = new Vector2(u[col], v[row]);
            var uv1 = new Vector2(u[col + 1], v[row + 1]);
            var run = col == 1 ? (end.X - start.X) / (1096f * unit)
                : row == 1 ? (end.Y - start.Y) / (768f * unit) : 1f;
            var repeats = Math.Clamp((int)(run / 2f), 0, 12) * 2 + 1;
            var step = col == 1 ? new Vector2((end.X - start.X) / repeats, 0f)
                : new Vector2(0f, (end.Y - start.Y) / repeats);
            for (var i = 0; i < repeats; i++)
            {
                draw.AddImage(texture.Handle, min + start + step * i, min + end - step * (repeats - i - 1),
                    uv0, uv1, colour);
                if (col == 1)
                    (uv0.X, uv1.X) = (uv1.X, uv0.X);
                else
                    (uv0.Y, uv1.Y) = (uv1.Y, uv0.Y);
            }
        }
        return true;
    }

    // Paint only, immediately after the item. Hit boxes, IDs and layout stay
    // under ImGui's control, including the last-item state used by context menus.
    public void DrawJewelControl(bool active, bool tab)
    {
        if (!FrameOpen || Jewel == null || !ImGui.IsItemVisible())
            return;

        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var draw = ImGui.GetWindowDrawList();
        var style = ImGui.GetStyle();
        var rounding = tab ? style.TabRounding : style.FrameRounding;
        var accent = CurrentLook.Accent;
        var strength = style.Alpha * (Jewel.Prismatic || Jewel.Artwork != null
            ? active ? 1f : tab ? 0.58f : 0.88f
            : active ? 0.95f : tab ? 0.32f : 0.65f);
        draw.AddRect(min, max, accent.WithAlpha(strength).ToAbgr(), rounding);
        var inset = MathF.Max(2f, rounding);
        if (max.X - min.X <= inset * 2f)
            return;

        var highlight = accent.Lighten(0.3f).WithAlpha(strength * 0.45f).ToAbgr();
        var clear = accent.WithAlpha(0f).ToAbgr();
        var end = new Vector2(max.X - inset, min.Y + (max.Y - min.Y) * 0.36f);
        draw.AddRectFilledMultiColor(min + new Vector2(inset, 1f), end, highlight, highlight, clear, clear);
        if (Jewel.Prismatic && (active || !tab))
        {
            var silver = accent.WithAlpha(strength * 0.52f).ToAbgr();
            draw.AddRectFilledMultiColor(new Vector2(min.X + inset, max.Y - (max.Y - min.Y) * 0.28f),
                max - new Vector2(inset, 1f), clear, clear, silver, silver);
        }
        if (!tab && Jewel.Mosaic)
        {
            // Pick up the frame colours in the input rim without tinting typed text.
            ReadOnlySpan<uint> panes = [0xC680FF, 0x51CCFF, 0x4BF5BD, 0xFFC664, 0xFF689F, 0xC680FF];
            var step = (max.X - min.X - 2f * inset) / (panes.Length - 1);
            for (var i = 0; i < panes.Length - 1; i++)
            {
                var left = Color.FromHex(panes[i], strength).ToAbgr();
                var right = Color.FromHex(panes[i + 1], strength).ToAbgr();
                var start = min.X + inset + i * step;
                draw.AddRectFilledMultiColor(new Vector2(start, min.Y), new Vector2(start + step, min.Y + 1f),
                    left, right, right, left);
                draw.AddRectFilledMultiColor(new Vector2(start, max.Y - 1f), new Vector2(start + step, max.Y),
                    right, left, left, right);
            }
        }
    }
}
