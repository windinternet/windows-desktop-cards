using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

using static DesktopCards.UiText;

namespace DesktopCards;

internal sealed class CardPanel : ScrollableControl
{
    private const int ChildWindow = 0x40000000;
    private const int ClipSiblings = 0x04000000;
    private const int LayeredWindow = 0x00080000;
    private readonly IntPtr host;
    private readonly CardStore store;
    private readonly int card;
    private readonly double scale;
    private readonly ToolTip tooltip = new();
    private readonly ContextMenuStrip menu = new();
    private readonly Timer dragTimer = new() { Interval = 20 };
    private readonly List<(string Path, string Name, Bitmap? Icon, Rectangle VisibleIcon)> items = [];
    private Bitmap? backdrop;
    private CardAppearance appearance = CardAppearance.Default;
    private string title = "";
    private int hovered = -1;
    private int selected = -1;
    private LayoutEditSession? editor;
    private Rectangle position;
    private Rectangle dragBounds;
    private Point dragOrigin;
    private ResizeCorner? resizeCorner;

    internal CardPanel(IntPtr host, CardStore store, int card, double scale, Rectangle bounds)
    {
        this.host = host;
        this.store = store;
        this.card = card;
        this.scale = scale;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Bounds = bounds;
        Text = $"AnyThing.DesktopCard.{card + 1}";
        AccessibleName = T("CardAccessibility", card + 1);
        TabStop = true;
        AutoScroll = true;
        AllowDrop = true;
        dragTimer.Tick += (_, _) =>
        {
            if ((MouseButtons & MouseButtons.Left) == 0)
            {
                StopDrag();
                return;
            }
            MoveDesktopDrag();
        };
        ReloadItems();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.Style |= ChildWindow | ClipSiblings;
            parameters.ExStyle |= LayeredWindow;
            parameters.Parent = host;
            return parameters;
        }
    }

    internal void SetBackdrop(Bitmap image)
    {
        backdrop?.Dispose();
        backdrop = image;
        Invalidate();
    }

    internal void SetAppearance(CardAppearance style, string displayTitle)
    {
        if (appearance == style && title == displayTitle)
        {
            return;
        }
        appearance = style;
        title = displayTitle;
        AccessibleName = displayTitle;
        hovered = -1;
        UpdateTooltip();
        UpdateScrollExtent();
        Invalidate();
    }

    internal void SetEditor(LayoutEditSession? session, Rectangle logicalBounds)
    {
        position = logicalBounds;
        if (editor == session)
        {
            return;
        }
        editor = session;
        dragTimer.Stop();
        Capture = false;
        AllowDrop = session is null;
        tooltip.Active = session is null;
        menu.Hide();
        hovered = selected = -1;
        Cursor = session is null ? Cursors.Default : Cursors.SizeAll;
        UpdateScrollExtent();
        Invalidate();
    }

    private int Px(double value) => (int)Math.Round(value * scale);
    private ResizeCorner? HitCorner(Point location) => CardResize.Hit(ClientRectangle, location, Px(24));

    private Rectangle EditButton(int index)
    {
        int width = Px(ClientSize.Width < Px(154) ? 27 : 41);
        return new Rectangle(ClientSize.Width - Px(25) - (index + 1) * width - index * Px(3),
            Px(5), width, Px(22));
    }
    private int ContentTop => Px(editor is not null || appearance.ShowTitle ? 32 : 7);
    private int CellWidth => Px(Math.Max(appearance.IconSize, appearance.ShowIconNames ? 45 : 0) + appearance.IconGap);
    private int CellHeight => Px(appearance.IconSize + (appearance.ShowIconNames
        ? 21 + Math.Max(0, appearance.IconGap - 8)
        : 4 + appearance.IconGap));
    private int Columns => Math.Max(1, (ClientSize.Width - Px(14)) / CellWidth);

    private Rectangle Cell(int index) => new(
        Px(7) + index % Columns * CellWidth,
        ContentTop + index / Columns * CellHeight + AutoScrollPosition.Y,
        CellWidth, CellHeight);

    private int HitItem(Point location) => location.Y < ContentTop ? -1 : Enumerable.Range(0, items.Count)
        .FirstOrDefault(index => Cell(index).Contains(location), -1);

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (backdrop is null)
        {
            e.Graphics.Clear(Color.FromArgb(36, 46, 66));
        }
        else
        {
            e.Graphics.DrawImageUnscaled(backdrop, Point.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        if (appearance.ShowBorder && ClientSize.Width > 4 && ClientSize.Height > 4)
        {
            using var border = new Pen(Color.FromArgb(76, appearance.TextColor), Math.Max(1, Px(1)));
            using var shape = RoundedBounds(new RectangleF(1, 1, ClientSize.Width - 2, ClientSize.Height - 2),
                Px(Math.Max(0, appearance.CornerRadius - 1)));
            graphics.DrawPath(border, shape);
        }
        if (appearance.ShowTitle)
        {
            using var titleFont = new Font(Font.FontFamily, Px(13), FontStyle.Bold, GraphicsUnit.Pixel);
            int available = (editor is null ? ClientSize.Width : EditButton(1).Left) - Px(16);
            if (available > 0)
            {
                TextRenderer.DrawText(graphics, title, titleFont, new Rectangle(Px(9), Px(5), available, Px(22)),
                    appearance.TextColor, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
        using var highlight = new SolidBrush(Color.FromArgb(44, appearance.TextColor));
        using var labelFont = new Font(Font.FontFamily, Px(11), GraphicsUnit.Pixel);
        var clip = graphics.Save();
        graphics.SetClip(new Rectangle(0, ContentTop, ClientSize.Width, Math.Max(0, ClientSize.Height - ContentTop)),
            CombineMode.Intersect);
        for (int index = 0; index < items.Count; index++)
        {
            var cell = Cell(index);
            if (!cell.IntersectsWith(e.ClipRectangle))
            {
                continue;
            }
            if (index == hovered || (Focused && index == selected))
            {
                using var hover = RoundedBounds(cell, Px(5));
                graphics.FillPath(highlight, hover);
            }

            var item = items[index];
            if (item.Icon is not null)
            {
                int size = Math.Min(Px(appearance.IconSize), Math.Max(1, ClientSize.Width - Px(14)));
                var source = item.VisibleIcon;
                double factor = (double)size / Math.Max(source.Width, source.Height);
                int width = Math.Max(1, (int)Math.Round(source.Width * factor));
                int height = Math.Max(1, (int)Math.Round(source.Height * factor));
                var bounds = new Rectangle(cell.X + (cell.Width - width) / 2,
                    cell.Y + Px(2) + (size - height) / 2, width, height);
                graphics.DrawImage(item.Icon, bounds, source, GraphicsUnit.Pixel);
            }
            if (appearance.ShowIconNames || item.Icon is null)
            {
                var labelBounds = appearance.ShowIconNames
                    ? new Rectangle(cell.X + Px(2), cell.Y + Px(appearance.IconSize + 4), cell.Width - Px(4), Px(17))
                    : cell;
                TextRenderer.DrawText(graphics, item.Name, labelFont, labelBounds,
                    appearance.TextColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
            }
        }
        graphics.Restore(clip);
        if (editor is not null)
        {
            using var button = new SolidBrush(Color.FromArgb(176, 22, 30, 47));
            for (int i = 0; i < 2; i++)
            {
                var buttonBounds = EditButton(i);
                using var shape = RoundedBounds(buttonBounds, Px(5));
                graphics.FillPath(button, shape);
                TextRenderer.DrawText(graphics, i == 0 ? T("Remove") : T("Close"), labelFont, buttonBounds, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
            using var grip = new SolidBrush(Color.FromArgb(220, 242, 246, 255));
            foreach (var corner in CardResize.Corners)
            {
                var bounds = CardResize.Handle(ClientRectangle, corner, Px(24));
                float dot = Math.Min(Px(8), bounds.Width);
                graphics.FillEllipse(grip, bounds.X + (bounds.Width - dot) / 2,
                    bounds.Y + (bounds.Height - dot) / 2, dot, dot);
            }
        }
        base.OnPaint(e);
    }

    internal static GraphicsPath RoundedBounds(RectangleF bounds, float radius)
    {
        float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        if (diameter <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void OnScroll(ScrollEventArgs se)
    {
        base.OnScroll(se);
        Invalidate();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (scale > 0)
        {
            UpdateScrollExtent();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (editor is not null)
        {
            if (dragTimer.Enabled)
            {
                MoveDesktopDrag();
            }
            else
            {
                Cursor = EditButton(0).Contains(e.Location) || EditButton(1).Contains(e.Location) ? Cursors.Hand :
                    HitCorner(e.Location) is { } corner ? CardResize.CursorFor(corner) : Cursors.SizeAll;
            }
            return;
        }
        int index = HitItem(e.Location);
        if (index != hovered)
        {
            hovered = index;
            UpdateTooltip();
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = -1;
        UpdateTooltip();
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (editor is not null)
        {
            if (e.Button == MouseButtons.Left)
            {
                editor.Select(card);
                if (EditButton(0).Contains(e.Location))
                {
                    editor.Remove(card);
                    return;
                }
                if (EditButton(1).Contains(e.Location))
                {
                    editor.ToggleClosed(card);
                    return;
                }
                resizeCorner = HitCorner(e.Location);
                dragOrigin = MousePosition;
                dragBounds = position;
                Capture = true;
                dragTimer.Start();
            }
            return;
        }
        selected = HitItem(e.Location);
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (editor is not null)
        {
            StopDrag();
            return;
        }
        if (e.Button != MouseButtons.Right)
        {
            return;
        }

        foreach (ToolStripItem entry in menu.Items.Cast<ToolStripItem>().ToArray())
        {
            entry.Dispose();
        }
        int index = HitItem(e.Location);
        if (index >= 0)
        {
            string path = items[index].Path;
            menu.Items.Add(T("Open"), null, (_, _) => Open(path));
            menu.Items.Add(T("RemoveItem"), null, (_, _) => Save(store.Read(card).Where(item =>
                !string.Equals(item, path, StringComparison.OrdinalIgnoreCase)).ToArray()));
        }
        else
        {
            menu.Items.Add(T("AddFiles"), null, (_, _) =>
            {
                using var picker = new OpenFileDialog { Multiselect = true, DereferenceLinks = false };
                if (picker.ShowDialog() == DialogResult.OK)
                {
                    AddPaths(picker.FileNames);
                }
            });
        }
        menu.Show(this, e.Location);
    }

    private void MoveDesktopDrag()
    {
        var mouse = MousePosition;
        int dx = (int)Math.Round((mouse.X - dragOrigin.X) / scale);
        int dy = (int)Math.Round((mouse.Y - dragOrigin.Y) / scale);
        if (dx == 0 && dy == 0 && position == dragBounds)
        {
            return;
        }

        if (resizeCorner is { } corner)
        {
            editor?.Resize(card, dragBounds, dx, dy, corner);
        }
        else
        {
            var bounds = dragBounds;
            bounds.Offset(dx, dy);
            editor?.SetBounds(card, bounds, resize: false);
        }
    }

    private void StopDrag()
    {
        if (dragTimer.Enabled)
        {
            MoveDesktopDrag();
            dragTimer.Stop();
        }
        Capture = false;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        int index = HitItem(e.Location);
        if (editor is null && e.Button == MouseButtons.Left && index >= 0)
        {
            Open(items[index].Path);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (editor is null && e.KeyCode == Keys.Enter && selected >= 0 && selected < items.Count)
        {
            Open(items[selected].Path);
            e.Handled = true;
        }
    }

    protected override void OnDragEnter(DragEventArgs e) => e.Effect = FileDropEffect(e);
    protected override void OnDragOver(DragEventArgs e) => e.Effect = FileDropEffect(e);

    protected override void OnDragDrop(DragEventArgs e)
    {
        e.Effect = FileDropEffect(e);
        if (e.Effect != DragDropEffects.None && e.Data?.GetData(DataFormats.FileDrop) is string[] paths)
        {
            AddPaths(paths);
        }
    }

    private static DragDropEffects FileDropEffect(DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) != true)
        {
            return DragDropEffects.None;
        }
        return (e.AllowedEffect & DragDropEffects.Link) != 0
            ? DragDropEffects.Link
            : e.AllowedEffect & DragDropEffects.Copy;
    }

    private void AddPaths(IEnumerable<string> paths)
    {
        var current = store.Read(card);
        var updated = current.Concat(paths.Where(path => File.Exists(path) || Directory.Exists(path)))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (!current.SequenceEqual(updated))
        {
            Save(updated);
        }
    }

    private void Save(string[] paths)
    {
        try
        {
            store.Save(card, paths);
            ReloadItems();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(error.Message, T("SaveCardFailed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ReloadItems()
    {
        DisposeIcons();
        foreach (string path in store.Read(card).Where(path => !string.IsNullOrWhiteSpace(path)))
        {
            string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            if (name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
            {
                name = Path.GetFileNameWithoutExtension(name);
            }
            var icon = ShellAppearance.GetFileIcon(path);
            items.Add((path, name.Length > 0 ? name : path, icon, VisibleIconBounds(icon)));
        }
        hovered = selected = -1;
        UpdateScrollExtent();
        UpdateTooltip();
        Invalidate();
    }

    private void UpdateScrollExtent()
    {
        int height = ContentTop + Px(7) + (items.Count + Columns - 1) / Columns * CellHeight;
        AutoScrollMinSize = new Size(0, height > ClientSize.Height ? height : 0);
    }

    private static Rectangle VisibleIconBounds(Bitmap? icon)
    {
        if (icon is null)
        {
            return Rectangle.Empty;
        }

        int left = icon.Width;
        int top = icon.Height;
        int right = 0;
        int bottom = 0;
        for (int y = 0; y < icon.Height; y++)
        {
            for (int x = 0; x < icon.Width; x++)
            {
                if (icon.GetPixel(x, y).A >= 28)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x + 1);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y + 1);
                }
            }
        }
        return right > left && bottom > top
            ? Rectangle.FromLTRB(left, top, right, bottom)
            : new Rectangle(Point.Empty, icon.Size);
    }

    private void UpdateTooltip() => tooltip.SetToolTip(this,
        hovered >= 0 ? items[hovered].Name : store.LoadError is not null ? T("ReadCardFailed") :
        items.Count == 0 ? T("DropHint") : null);

    private static void Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            MessageBox.Show(error.Message, T("OpenItemFailed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void DisposeIcons()
    {
        foreach (var item in items)
        {
            item.Icon?.Dispose();
        }
        items.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            backdrop?.Dispose();
            tooltip.Dispose();
            dragTimer.Dispose();
            menu.Dispose();
            DisposeIcons();
        }
        base.Dispose(disposing);
    }
}
