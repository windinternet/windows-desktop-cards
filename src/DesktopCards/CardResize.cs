using System;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopCards;

internal enum ResizeCorner { TopLeft, TopRight, BottomLeft, BottomRight }

internal static class CardResize
{
    internal static readonly ResizeCorner[] Corners = Enum.GetValues<ResizeCorner>();

    internal static bool FromLeft(this ResizeCorner corner) => corner is ResizeCorner.TopLeft or ResizeCorner.BottomLeft;
    internal static bool FromTop(this ResizeCorner corner) => corner is ResizeCorner.TopLeft or ResizeCorner.TopRight;

    internal static Cursor CursorFor(ResizeCorner corner) => corner is ResizeCorner.TopLeft or ResizeCorner.BottomRight
        ? Cursors.SizeNWSE : Cursors.SizeNESW;

    internal static RectangleF Handle(RectangleF bounds, ResizeCorner corner, float size)
    {
        size = Math.Min(size, Math.Min(bounds.Width, bounds.Height) / 3);
        return new RectangleF(corner.FromLeft() ? bounds.Left : bounds.Right - size,
            corner.FromTop() ? bounds.Top : bounds.Bottom - size, size, size);
    }

    internal static ResizeCorner? Hit(RectangleF bounds, Point point, float size)
    {
        foreach (var corner in Corners)
        {
            if (Handle(bounds, corner, size).Contains(point))
            {
                return corner;
            }
        }
        return null;
    }
}
