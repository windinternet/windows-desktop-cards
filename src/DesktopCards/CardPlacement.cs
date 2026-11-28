using System;
using System.Drawing;

using static DesktopCards.UiText;

namespace DesktopCards;

internal enum CardOrigin { TopRight, TopLeft, BottomRight, BottomLeft }
internal enum LayoutMode { Free, Grid }

internal sealed record LayoutOptions(LayoutMode Mode = LayoutMode.Free, int GridStep = 24,
    CardOrigin Origin = CardOrigin.TopRight)
{
    internal const int MinimumGridStep = 8;
    internal const int MaximumGridStep = 128;
    internal bool FromRight => Origin is CardOrigin.TopRight or CardOrigin.BottomRight;
    internal bool FromBottom => Origin is CardOrigin.BottomRight or CardOrigin.BottomLeft;
}

internal sealed record CardPlacement(int Id, int OffsetX, int OffsetY, int Width, int Height, bool Closed = false,
    string? Title = null, CardAppearance? Appearance = null)
{
    internal const int MinimumWidth = 124;
    internal const int MinimumHeight = 72;
    internal string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? T("NumberedCard", Id + 1) : Title.Trim();

    internal static CardPlacement[] DefaultLayout() =>
        [new(0, 284, 18, 252, 220), new(1, 20, 18, 252, 132), new(2, 20, 162, 252, 132)];

    internal Rectangle In(Size area, LayoutOptions options)
    {
        int width = Math.Clamp(Width, Math.Min(MinimumWidth, area.Width), area.Width);
        int height = Math.Clamp(Height, Math.Min(MinimumHeight, area.Height), area.Height);
        int x = Math.Clamp(OffsetX, 0, area.Width - width);
        int y = Math.Clamp(OffsetY, 0, area.Height - height);
        return new Rectangle(options.FromRight ? area.Width - width - x : x,
            options.FromBottom ? area.Height - height - y : y, width, height);
    }

    internal CardPlacement At(Rectangle bounds, Size area, LayoutOptions options) => this with
    {
        OffsetX = options.FromRight ? area.Width - bounds.Right : bounds.Left,
        OffsetY = options.FromBottom ? area.Height - bounds.Bottom : bounds.Top,
        Width = bounds.Width,
        Height = bounds.Height
    };
}
