using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace DesktopCards;

internal static class ShellAppearance
{
    private const uint SystemIconIndex = 0x4000;
    private const uint UseFileAttributes = 0x10;
    private const uint NormalFileAttribute = 0x80;
    private const uint TransparentIcon = 0x01;

    internal static Bitmap? GetFileIcon(string path)
    {
        var infoSize = (uint)Marshal.SizeOf<ShellFileInfo>();
        IntPtr images = SHGetFileInfo(path, 0, out var info, infoSize, SystemIconIndex);
        if (images == IntPtr.Zero)
        {
            images = SHGetFileInfo(path, NormalFileAttribute, out info, infoSize, SystemIconIndex | UseFileAttributes);
        }

        // Take the base image so Explorer's shortcut overlay does not cover the card icon.
        IntPtr handle = images == IntPtr.Zero ? IntPtr.Zero : ImageList_GetIcon(images, info.IconIndex, TransparentIcon);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            using var icon = Icon.FromHandle(handle);
            return icon.ToBitmap();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        private IntPtr icon;
        public int IconIndex;
        private uint attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        private string displayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        private string typeName;
    }

    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string path, uint attributes, out ShellFileInfo info, uint size, uint flags);

    [DllImport("comctl32.dll")]
    private static extern IntPtr ImageList_GetIcon(IntPtr imageList, int index, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);
}
