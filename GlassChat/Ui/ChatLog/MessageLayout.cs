namespace GlassChat.Ui.ChatLog;

// Per tab and per view. Messages can be shared by several tabs, so their
// cached heights and visibility flags must use the same key as this layout.
internal sealed class MessageLayout
{
    internal readonly Guid Key = Guid.NewGuid();

    private const int ResizeDelayMs = 250;
    private int LastFrame = -1;
    private long ResizeDue;
    private float Width;
    private float TimestampWidth;
    private float GlassInset;
    private float FontSize;
    private bool Invalidated;
    internal const int BlockSize = 64;
    private (long First, float Height)[]? Blocks;
    private float RowPadding;

    internal void SetRowPadding(float padding)
    {
        if (RowPadding != padding)
            Invalidate();
        RowPadding = padding;
    }

    // Called at aligned row boundaries. The next row gives us the exact
    // height of the preceding block, including wrapping and table padding.
    internal float GetSpacerHeight(long first, int remaining, float y, float top, float bottom, ref float? measuringFrom)
    {
        const int capacity = MessageManager.MessageDisplayLimit / BlockSize + 1;
        Blocks ??= new (long, float)[capacity];
        var index = first / BlockSize;
        if (measuringFrom is { } start)
        {
            Blocks[(index - 1) % capacity] = (first - BlockSize, y - start);
            measuringFrom = null;
        }

        // Always render the tail individually for scroll-to-bottom anchoring.
        if (remaining <= BlockSize)
            return 0;

        var block = Blocks[index % capacity];
        if (block.First == first && block.Height > RowPadding && float.IsFinite(block.Height)
            && (y + block.Height < top || y > bottom))
        {
            // ImGui adds padding for the single replacement row itself.
            return block.Height - RowPadding;
        }

        measuringFrom = y;
        return 0;
    }

    internal void Invalidate() => Invalidated = true;

    // Called only after acquiring the message list. A missed draw must not
    // consume a pending reset. Height alone never changes text wrapping.
    internal bool NeedsRemeasure(float width, float timestampWidth, float glassInset, float fontSize, int frame, long now)
    {
        width = MathF.Round(width);
        var returning = LastFrame >= 0 && frame - LastFrame > 1;
        if (LastFrame >= 0 && Width != width)
            ResizeDue = now + ResizeDelayMs;

        // A tab returning at a different width should wrap correctly before
        // scrolling to the bottom. Only continuous resize needs a delay.
        var reset = Invalidated
                    || TimestampWidth != timestampWidth
                    || GlassInset != glassInset
                    || (LastFrame >= 0 && FontSize != fontSize)
                    || (ResizeDue != 0 && (returning || now >= ResizeDue));

        LastFrame = frame;
        Width = width;
        TimestampWidth = timestampWidth;
        GlassInset = glassInset;
        FontSize = fontSize;
        Invalidated = false;
        if (reset)
        {
            ResizeDue = 0;
            if (Blocks != null)
                Array.Clear(Blocks);
        }
        return reset;
    }
}
