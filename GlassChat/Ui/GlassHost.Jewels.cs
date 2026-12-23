using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Glasswork;

namespace GlassChat.Ui;

public sealed partial class GlassHost
{
    // Private keys keep saved Glasswork names independent of the display names.
    private sealed record JewelTheme(string Key, string Name, uint Background, uint Tint, uint Fill,
        uint Accent, uint Selected, bool Mosaic = false);

    private static readonly JewelTheme[] JewelThemes =
    [
        new("glasschat.amethyst", "Amethyst", 0x190C28, 0x421961, 0x622F82, 0xCD83FF, 0x882AC2),
        new("glasschat.sapphire", "Sapphire", 0x06112A, 0x102C61, 0x224C8B, 0x55AAFF, 0x1055CD),
        new("glasschat.emerald", "Emerald", 0x031C18, 0x034234, 0x0C614D, 0x42F3B5, 0x008047),
        new("glasschat.stained", "Stained", 0x0B0A20, 0x181735, 0x40305D, 0xBA83FF, 0x66259D, true),
    ];

    private JewelTheme? Jewel;

    // The artwork's edge is about 60 source pixels thick. Reserve space for
    // the widest sections and the input strip's four-pixel overhang.
    private const float MosaicScale = 0.235f;
    public float MosaicInset => Enabled && Jewel?.Mosaic == true
        ? MathF.Ceiling((72f * MosaicScale + 4f) * ImGuiHelpers.GlobalScale) : 0f;

    public bool PushMosaicPadding(bool useGlass)
    {
        if (!useGlass || MosaicInset == 0f)
            return false;

        var padding = Vector2.Max(ImGui.GetStyle().WindowPadding, new Vector2(MosaicInset));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, padding);
        return true;
    }

    // Restore the caller's style immediately after Begin so child windows,
    // popups and tooltips don't inherit the frame's extra space.
    public static void RestoreMosaicPadding(ref bool pushed)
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
        var strength = style.Alpha * (active ? 0.95f : tab ? 0.32f : 0.65f);
        draw.AddRect(min, max, accent.WithAlpha(strength).ToAbgr(), rounding);
        var inset = MathF.Max(2f, rounding);
        if (max.X - min.X <= inset * 2f)
            return;

        var highlight = accent.Lighten(0.3f).WithAlpha(strength * 0.45f).ToAbgr();
        var clear = accent.WithAlpha(0f).ToAbgr();
        var end = new Vector2(max.X - inset, min.Y + (max.Y - min.Y) * 0.36f);
        draw.AddRectFilledMultiColor(min + new Vector2(inset, 1f), end, highlight, highlight, clear, clear);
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
