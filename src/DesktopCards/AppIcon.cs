using System.Drawing;
using System.Windows.Forms;

namespace DesktopCards;

internal static class AppIcon
{
    internal static readonly Icon Window = Load(SystemInformation.IconSize);
    internal static readonly Icon Tray = Load(SystemInformation.SmallIconSize);

    private static Icon Load(Size size)
    {
        using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream("DesktopCards.Assets.DesktopCards.ico")!;
        return new Icon(stream, size);
    }
}
