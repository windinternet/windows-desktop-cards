using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using PixelRect = System.Drawing.Rectangle;

namespace DesktopCards;

internal sealed class ExplorerDesktop : IDisposable
{
    private const uint ShowWithoutActivation = 0x0050;
    private const uint KeepZOrder = 0x0004;
    private const uint UseLayerAlpha = 0x00000002;

    private sealed record Layout(IntPtr Host, PixelRect Monitor, PixelRect WorkArea, PixelRect VirtualScreen, double Scale);

    private readonly CardStore store;
    private readonly WallpaperBackdrop wallpaper = new();
    private readonly DesktopIconVisibility icons = new();
    private readonly Dictionary<int, (CardPanel Panel, PixelRect Bounds, CardAppearance Appearance)> windows = new();
    private Layout? current;
    private LayoutEditSession? editor;

    internal ExplorerDesktop(CardStore store)
    {
        this.store = store;
        store.ItemsChanged += RefreshIcons;
    }

    internal bool Visible { get; set; } = true;

    internal void SetEditor(LayoutEditSession? session)
    {
        if (editor is not null)
        {
            editor.Changed -= Refresh;
        }
        editor = session;
        if (editor is not null)
        {
            editor.Changed += Refresh;
        }
        Refresh();
    }

    internal System.Drawing.Size WorkAreaForSettings()
    {
        var primary = Screen.PrimaryScreen;
        double scale = ScaleForHost(FindHost());
        return LogicalSize(primary?.WorkingArea.Size ?? new(1280, 720), scale);
    }

    internal void Refresh()
    {
        if (!Visible && editor is null)
        {
            ClearWindows();
            icons.Sync([]);
            return;
        }

        var primary = Screen.PrimaryScreen;
        IntPtr host = FindHost();
        if (host == IntPtr.Zero || primary is null)
        {
            ClearWindows();
            icons.Sync([]);
            return;
        }

        double scale = ScaleForHost(host);
        var next = new Layout(host, primary.Bounds, primary.WorkingArea, SystemInformation.VirtualScreen, scale);
        bool wallpaperChanged = wallpaper.Refresh();
        if (next != current || windows.Values.Any(window => !window.Panel.IsHandleCreated || GetParent(window.Panel.Handle) != host))
        {
            ClearWindows();
            current = next;
        }

        var cards = (editor?.Cards ?? store.Layout).Where(card => !card.Closed).ToArray();
        var options = editor?.Options ?? store.Options;
        var defaultAppearance = editor?.Appearance ?? store.Appearance;
        var ids = cards.Select(card => card.Id).ToHashSet();
        foreach (int removed in windows.Keys.Where(id => !ids.Contains(id)).ToArray())
        {
            windows[removed].Panel.Dispose();
            windows.Remove(removed);
        }

        var logicalSize = LogicalSize(next.WorkArea.Size, next.Scale);
        try
        {
            foreach (var card in cards)
            {
                var logical = card.In(logicalSize, options);
                var bounds = CardBounds(next, logical);
                var appearance = card.Appearance ?? defaultAppearance;
                if (!windows.TryGetValue(card.Id, out var existing))
                {
                    Attach(next, card, bounds, appearance).SetEditor(editor, logical);
                    continue;
                }

                existing.Panel.SetEditor(editor, logical);
                existing.Panel.SetAppearance(appearance, card.DisplayTitle);
                if (bounds.Size != existing.Bounds.Size || appearance.CornerRadius != existing.Appearance.CornerRadius)
                {
                    ShapeWindow(existing.Panel, bounds, next.Scale, appearance.CornerRadius);
                }
                if (bounds != existing.Bounds)
                {
                    PlaceWindow(next, existing.Panel, bounds, keepOrder: true);
                }
                if (wallpaperChanged || bounds != existing.Bounds || appearance.BackdropKey != existing.Appearance.BackdropKey)
                {
                    PaintBackdrop(next, existing.Panel, bounds, appearance);
                }
                windows[card.Id] = (existing.Panel, bounds, appearance);
            }
            RefreshIcons();
        }
        catch (Win32Exception)
        {
            // Explorer can replace the desktop between discovery and creation.
            ClearWindows();
            icons.Sync([]);
        }
    }

    private void RefreshIcons() => icons.Sync(windows.Keys.SelectMany(store.Read));

    private CardPanel Attach(Layout layout, CardPlacement card, PixelRect rect, CardAppearance appearance)
    {
        var origin = ClientPoint(layout, rect);
        var window = new CardPanel(layout.Host, store, card.Id, layout.Scale,
            new PixelRect(origin.X, origin.Y, rect.Width, rect.Height));
        windows.Add(card.Id, (window, rect, appearance));
        window.SetAppearance(appearance, card.DisplayTitle);
        PaintBackdrop(layout, window, rect, appearance);
        // Modern Explorer composites its layered children independently of Progman's GDI surface.
        if (!SetLayeredWindowAttributes(window.Handle, 0, byte.MaxValue, UseLayerAlpha))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        ShapeWindow(window, rect, layout.Scale, appearance.CornerRadius);
        PlaceWindow(layout, window, rect, keepOrder: false);
        return window;
    }

    private static void ShapeWindow(CardPanel window, PixelRect rect, double scale, int radius)
    {
        // Leave a few pixels for the wallpaper-blended antialiasing around each visible corner.
        int diameter = Math.Min(Math.Min(rect.Width, rect.Height), (int)Math.Round(2 * Math.Max(0, radius - 4) * scale));
        if (diameter == 0)
        {
            SetWindowRgn(window.Handle, IntPtr.Zero, true);
            return;
        }
        IntPtr region = CreateRoundRectRgn(0, 0, rect.Width + 1, rect.Height + 1, diameter, diameter);
        if (region != IntPtr.Zero && SetWindowRgn(window.Handle, region, true) == 0)
        {
            DeleteObject(region);
        }
    }

    private static NativePoint ClientPoint(Layout layout, PixelRect rect)
    {
        var origin = new NativePoint { X = rect.X, Y = rect.Y };
        if (!ScreenToClient(layout.Host, ref origin))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        return origin;
    }

    private static void PlaceWindow(Layout layout, CardPanel panel, PixelRect rect, bool keepOrder)
    {
        var origin = ClientPoint(layout, rect);
        uint flags = ShowWithoutActivation | (keepOrder ? KeepZOrder : 0);
        if (!SetWindowPos(panel.Handle, IntPtr.Zero, origin.X, origin.Y, rect.Width, rect.Height, flags))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    private void PaintBackdrop(Layout layout, CardPanel panel, PixelRect bounds, CardAppearance appearance) =>
        panel.SetBackdrop(wallpaper.ForCard(bounds, layout.Monitor, layout.VirtualScreen, layout.Scale, appearance));

    private static PixelRect CardBounds(Layout layout, PixelRect logical)
    {
        int Px(double count) => (int)Math.Round(count * layout.Scale);

        var area = layout.WorkArea;
        return new PixelRect(area.Left + Px(logical.X), area.Top + Px(logical.Y),
            Math.Max(1, Px(logical.Right) - Px(logical.X)),
            Math.Max(1, Px(logical.Bottom) - Px(logical.Y)));
    }

    private static double ScaleForHost(IntPtr host) =>
        Math.Max(host == IntPtr.Zero ? GetDpiForSystem() : GetDpiForWindow(host), 96u) / 96.0;

    private static System.Drawing.Size LogicalSize(System.Drawing.Size pixels, double scale) =>
        new(Math.Max(1, (int)(pixels.Width / scale)), Math.Max(1, (int)(pixels.Height / scale)));

    private static IntPtr FindHost()
    {
        IntPtr shell = GetShellWindow();
        if (shell == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }
        if (FindWindowEx(shell, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
        {
            return shell;
        }

        GetWindowThreadProcessId(shell, out uint shellProcess);
        for (IntPtr worker = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WorkerW", null);
            worker != IntPtr.Zero;
            worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null))
        {
            GetWindowThreadProcessId(worker, out uint process);
            if (process == shellProcess && FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
            {
                return worker;
            }
        }
        return IntPtr.Zero;
    }

    internal void ResetWindows() => ClearWindows();

    private void ClearWindows()
    {
        foreach (var window in windows.Values)
        {
            window.Panel.Dispose();
        }
        windows.Clear();
        current = null;
    }

    public void Dispose()
    {
        if (editor is not null)
        {
            editor.Changed -= Refresh;
        }
        ClearWindows();
        wallpaper.Dispose();
        store.ItemsChanged -= RefreshIcons;
        icons.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? title);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr window);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(IntPtr window, ref NativePoint point);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr window, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetLayeredWindowAttributes(IntPtr window, uint colorKey, byte alpha, uint flags);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);
}
