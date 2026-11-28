using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using Microsoft.Win32;

namespace DesktopCards;

internal sealed class WallpaperBackdrop : IDisposable
{
    private sealed record Wallpaper(string Path, DateTime Changed, string Style, bool Tiled, Color Color);

    private Wallpaper? current;
    private Bitmap? image;

    internal bool Refresh()
    {
        using var settings = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
        string path = settings?.GetValue("Wallpaper") as string ?? "";
        var next = new Wallpaper(
            path,
            File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue,
            settings?.GetValue("WallpaperStyle") as string ?? "10",
            settings?.GetValue("TileWallpaper") as string == "1",
            ReadDesktopColor());
        if (next == current)
        {
            return false;
        }

        current = next;
        image?.Dispose();
        image = LoadImage(next);
        return true;
    }

    internal Bitmap ForCard(Rectangle card, Rectangle monitor, Rectangle virtualScreen, double dpiScale,
        CardAppearance appearance)
    {
        var result = new Bitmap(card.Width, card.Height);
        using var output = Graphics.FromImage(result);
        DrawWallpaper(output, card, monitor, virtualScreen);
        output.SmoothingMode = SmoothingMode.AntiAlias;
        using var corners = CardPanel.RoundedBounds(new Rectangle(Point.Empty, card.Size),
            (float)(appearance.CornerRadius * dpiScale));
        if (appearance.Blur == 0 || appearance.TintAlpha == 255 || image is null)
        {
            using var flatTint = new SolidBrush(Color.FromArgb(appearance.TintAlpha, appearance.GlassColor));
            output.FillPath(flatTint, corners);
            return result;
        }

        int thumbnailScale = 1 + (int)Math.Round(appearance.Blur * dpiScale * 0.75);
        int padding = Math.Max(thumbnailScale * 3, (int)Math.Round(28 * dpiScale));
        var sample = card;
        sample.Inflate(padding, padding);
        using var thumbnail = new Bitmap(
            Math.Max(1, sample.Width / thumbnailScale),
            Math.Max(1, sample.Height / thumbnailScale));
        using (var graphics = Graphics.FromImage(thumbnail))
        {
            graphics.ScaleTransform((float)thumbnail.Width / sample.Width, (float)thumbnail.Height / sample.Height);
            DrawWallpaper(graphics, sample, monitor, virtualScreen);
        }

        using var softened = new Bitmap(card.Width, card.Height);
        using (var graphics = Graphics.FromImage(softened))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(thumbnail, new Rectangle(-padding, -padding, sample.Width, sample.Height));
            using var tint = new SolidBrush(Color.FromArgb(appearance.TintAlpha, appearance.GlassColor));
            graphics.FillRectangle(tint, 0, 0, softened.Width, softened.Height);
        }

        using var glass = new TextureBrush(softened, WrapMode.Clamp);
        output.FillPath(glass, corners);
        return result;
    }

    private void DrawWallpaper(Graphics graphics, Rectangle target, Rectangle monitor, Rectangle virtualScreen)
    {
        var wallpaper = current!;
        graphics.Clear(wallpaper.Color);
        if (image is null)
        {
            return;
        }
        var screen = wallpaper.Style == "22" ? virtualScreen : monitor;
        var state = graphics.Save();
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.TranslateTransform(-target.X, -target.Y);
        if (wallpaper.Tiled)
        {
            using var tiles = new TextureBrush(image);
            tiles.TranslateTransform(screen.X, screen.Y);
            graphics.FillRectangle(tiles, target);
        }
        else
        {
            graphics.DrawImage(image, PlaceImage(screen, wallpaper.Style, image.Size));
        }
        graphics.Restore(state);
    }

    private static RectangleF PlaceImage(Rectangle screen, string style, Size image)
    {
        if (style == "2")
        {
            return screen;
        }

        float horizontalScale = (float)screen.Width / image.Width;
        float verticalScale = (float)screen.Height / image.Height;
        float scale = style switch
        {
            "0" => 1f,
            "6" => Math.Min(horizontalScale, verticalScale),
            _ => Math.Max(horizontalScale, verticalScale)
        };
        float width = image.Width * scale;
        float height = image.Height * scale;
        return new RectangleF(
            screen.X + (screen.Width - width) / 2,
            screen.Y + (screen.Height - height) / 2,
            width, height);
    }

    private static Bitmap? LoadImage(Wallpaper wallpaper)
    {
        if (wallpaper.Changed == DateTime.MinValue)
        {
            return null;
        }
        try
        {
            using var stream = File.Open(wallpaper.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var decoded = Image.FromStream(stream);
            return new Bitmap(decoded);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static Color ReadDesktopColor()
    {
        using var colors = Registry.CurrentUser.OpenSubKey(@"Control Panel\Colors");
        string[] channels = (colors?.GetValue("Background") as string ?? "").Split(
            ' ', StringSplitOptions.RemoveEmptyEntries);
        if (channels.Length == 3 && byte.TryParse(channels[0], out byte red) &&
            byte.TryParse(channels[1], out byte green) && byte.TryParse(channels[2], out byte blue))
        {
            return Color.FromArgb(red, green, blue);
        }
        return SystemColors.Desktop;
    }

    public void Dispose() => image?.Dispose();
}
