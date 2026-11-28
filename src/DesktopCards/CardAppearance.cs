using System;
using System.Drawing;

namespace DesktopCards;

internal sealed record CardAppearance(
    bool ShowTitle = false,
    bool ShowIconNames = true,
    int IconSize = 30,
    int IconGap = 10,
    int GlassRgb = 0x0F172A,
    int Transparency = 60,
    int Blur = 10,
    int CornerRadius = 11,
    int TextRgb = 0xFFFFFF,
    bool ShowBorder = false)
{
    internal const int MinimumIconSize = 16;
    internal const int MaximumIconSize = 64;
    internal const int MaximumIconGap = 28;
    internal const int MaximumBlur = 30;
    internal const int MaximumCornerRadius = 32;
    internal const int MaximumTitleLength = 80;
    internal static CardAppearance Default { get; } = new();

    internal Color GlassColor => Color.FromArgb(255, Color.FromArgb(GlassRgb));
    internal Color TextColor => Color.FromArgb(255, Color.FromArgb(TextRgb));
    internal int TintAlpha => (int)Math.Round(255 * (100 - Transparency) / 100.0);
    internal (int Rgb, int Transparency, int Blur, int Radius) BackdropKey =>
        (GlassRgb, Transparency, Blur, CornerRadius);

    internal CardAppearance Normalized() => this with
    {
        IconSize = Math.Clamp(IconSize, MinimumIconSize, MaximumIconSize),
        IconGap = Math.Clamp(IconGap, 0, MaximumIconGap),
        GlassRgb = GlassRgb & 0xFFFFFF,
        Transparency = Math.Clamp(Transparency, 0, 100),
        Blur = Math.Clamp(Blur, 0, MaximumBlur),
        CornerRadius = Math.Clamp(CornerRadius, 0, MaximumCornerRadius),
        TextRgb = TextRgb & 0xFFFFFF
    };
}
