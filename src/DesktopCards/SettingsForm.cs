using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DesktopCards;

internal sealed class SettingsForm : Form
{
    private sealed record CardEntry(int Id, bool Closed, string Label)
    {
        public override string ToString() => Label + (Closed ? "（已关闭）" : "");
    }

    private sealed class PreviewPanel : Panel
    {
        internal PreviewPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(237, 241, 248);
        }
    }

    private readonly Size workArea;
    private readonly LayoutEditSession session;
    private IReadOnlyList<CardPlacement> Draft => session.Cards;
    private readonly PreviewPanel preview = new();
    private readonly ListBox cards = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly Button remove = LayoutButton("删除");
    private readonly Button toggle = LayoutButton("关闭");
    private readonly NumericUpDown[] coordinates = Enumerable.Range(0, 4)
        .Select(_ => new NumericUpDown { Dock = DockStyle.Fill }).ToArray();
    private bool updatingFields;
    private Point dragStart;
    private Rectangle initialBounds;
    private ResizeCorner? resizeCorner;

    internal SettingsForm(LayoutEditSession session)
    {
        this.session = session;
        workArea = session.WorkArea;
        Text = "桌面卡片设置";
        StartPosition = FormStartPosition.Manual;
        var monitor = Screen.PrimaryScreen?.WorkingArea ?? Rectangle.Empty;
        Location = new Point(monitor.Left + 32, monitor.Top + 36);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(820, 500);
        MinimumSize = new Size(640, 408);
        Font = new Font("Microsoft YaHei UI", 9);
        BackColor = Color.White;

        var frame = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), ColumnCount = 1, RowCount = 2 };
        frame.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(frame);
        var tabs = new TabControl { Dock = DockStyle.Fill };
        frame.Controls.Add(tabs, 0, 0);
        var layoutTab = new TabPage("布局") { BackColor = Color.White };
        var appearanceTab = new TabPage("外观");
        tabs.TabPages.AddRange([layoutTab, appearanceTab]);
        appearanceTab.Controls.Add(new AppearancePanel(session));
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 2, RowCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 188));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layoutTab.Controls.Add(root);

        var title = new Label { Text = "卡片布局", Font = new Font(Font, FontStyle.Bold), AutoSize = true, Margin = new Padding(3, 3, 0, 9) };
        root.Controls.Add(title, 0, 0);
        var header = new FlowLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 0, 0, 8)
        };
        var mode = new ComboBox { Width = 86, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "布局模式" };
        mode.Items.AddRange(["自由", "网格"]);
        mode.SelectedIndex = (int)session.Options.Mode;
        var gridStep = new NumericUpDown
        {
            Width = 64, Minimum = LayoutOptions.MinimumGridStep, Maximum = LayoutOptions.MaximumGridStep,
            Value = session.Options.GridStep, AccessibleName = "网格间距"
        };
        gridStep.Enabled = session.Options.Mode == LayoutMode.Grid;
        var origin = new ComboBox { Width = 84, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "桌面原点" };
        origin.Items.AddRange(["右上角", "左上角", "右下角", "左下角"]);
        origin.SelectedIndex = (int)session.Options.Origin;
        void UpdateOptions()
        {
            gridStep.Enabled = mode.SelectedIndex == (int)LayoutMode.Grid;
            session.SetOptions(new LayoutOptions((LayoutMode)mode.SelectedIndex, (int)gridStep.Value,
                (CardOrigin)origin.SelectedIndex));
        }
        mode.SelectedIndexChanged += (_, _) => UpdateOptions();
        gridStep.ValueChanged += (_, _) => UpdateOptions();
        origin.SelectedIndexChanged += (_, _) => UpdateOptions();
        header.Controls.AddRange([mode,
            new Label { Text = "网格间距", AutoSize = true, Margin = new Padding(8, 7, 1, 0) }, gridStep,
            new Label { Text = "像素", AutoSize = true, Margin = new Padding(1, 7, 0, 0) },
            new Label { Text = "桌面原点", AutoSize = true, Margin = new Padding(9, 7, 1, 0) }, origin]);
        root.Controls.Add(header, 1, 0);

        var guide = new Label
        {
            Text = "在桌面或预览中拖动卡片，拖任意一角调整大小。",
            ForeColor = Color.FromArgb(68, 80, 103),
            AutoSize = true,
            Margin = new Padding(3, 3, 0, 9)
        };

        var side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0, 3, 12, 3) };
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(side, 0, 1);
        cards.AccessibleName = "桌面卡片";
        side.Controls.Add(cards, 0, 0);

        var tools = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        var add = LayoutButton("添加");
        add.Click += (_, _) => AddCard();
        remove.Click += (_, _) => RemoveCard();
        toggle.Click += (_, _) =>
        {
            if (cards.SelectedItem is CardEntry entry)
            {
                session.ToggleClosed(entry.Id);
            }
        };
        tools.Controls.AddRange([add, toggle, remove]);
        side.Controls.Add(tools, 0, 1);

        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 4 };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 68));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        string[] names = ["水平边距", "垂直边距", "宽度", "高度"];
        for (int index = 0; index < coordinates.Length; index++)
        {
            var field = coordinates[index];
            field.AccessibleName = names[index];
            field.Maximum = index % 2 == 0 ? workArea.Width : workArea.Height;
            bool resize = index >= 2;
            field.ValueChanged += (_, _) => UpdateFromFields(resize);
            fields.Controls.Add(new Label { Text = names[index], Anchor = AnchorStyles.Left, AutoSize = true }, 0, index);
            fields.Controls.Add(field, 1, index);
        }
        side.Controls.Add(fields, 0, 2);

        preview.AccessibleName = "主屏布局预览";
        preview.Paint += DrawPreview;
        preview.MouseDown += BeginDrag;
        preview.MouseMove += MoveDrag;
        preview.MouseUp += (_, _) => preview.Capture = false;
        var previewArea = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        previewArea.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        previewArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        previewArea.Controls.Add(guide, 0, 0);
        previewArea.Controls.Add(preview, 0, 1);
        root.Controls.Add(previewArea, 1, 1);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft,
            Margin = new Padding(0, 10, 0, 0)
        };
        var save = new Button { Text = "保存设置", AutoSize = true, MinimumSize = new Size(105, 32) };
        var cancel = new Button { Text = "取消", AutoSize = true, MinimumSize = new Size(82, 32) };
        save.Click += (_, _) =>
        {
            try
            {
                session.Save();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, error.Message, "无法保存设置", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Close();
        };
        cancel.Click += (_, _) => Close();
        footer.Controls.AddRange([save, cancel]);
        frame.Controls.Add(footer, 0, 1);
        CancelButton = cancel;
        cards.SelectedIndexChanged += (_, _) => UpdateSelection();
        session.Changed += RefreshGeometry;
        session.SelectionRequested += SelectCard;
        FormClosed += (_, _) =>
        {
            session.Changed -= RefreshGeometry;
            session.SelectionRequested -= SelectCard;
        };
        RefreshList(0);
    }

    private static Button LayoutButton(string text) => new()
    {
        Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(50, 26)
    };

    private void SelectCard(int id)
    {
        int index = Enumerable.Range(0, Draft.Count).FirstOrDefault(i => Draft[i].Id == id, -1);
        if (index >= 0)
        {
            cards.SelectedIndex = index;
        }
    }

    private void RefreshGeometry()
    {
        if (cards.Items.Cast<CardEntry>().SequenceEqual(Entries()))
        {
            UpdateSelection();
            return;
        }
        int index = cards.SelectedIndex;
        int? selectedId = (cards.SelectedItem as CardEntry)?.Id;
        int retained = Enumerable.Range(0, Draft.Count).FirstOrDefault(i => Draft[i].Id == selectedId, -1);
        RefreshList(retained >= 0 ? retained : index);
    }

    private IEnumerable<CardEntry> Entries() => Draft.Select(card => new CardEntry(card.Id, card.Closed, card.DisplayTitle));

    private void RefreshList(int selection)
    {
        cards.Items.Clear();
        cards.Items.AddRange(Entries().Cast<object>().ToArray());
        if (Draft.Count > 0)
        {
            cards.SelectedIndex = Math.Clamp(selection, 0, Draft.Count - 1);
        }
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        int index = cards.SelectedIndex;
        bool hasSelection = index >= 0;
        remove.Enabled = hasSelection;
        toggle.Enabled = hasSelection;
        toggle.Text = hasSelection && Draft[index].Closed ? "打开" : "关闭";
        updatingFields = true;
        try
        {
            foreach (var field in coordinates)
            {
                field.Enabled = hasSelection;
            }
            if (hasSelection)
            {
                var card = Draft[index].At(Draft[index].In(workArea, session.Options), workArea, session.Options);
                coordinates[0].Value = card.OffsetX;
                coordinates[1].Value = card.OffsetY;
                coordinates[2].Value = card.Width;
                coordinates[3].Value = card.Height;
            }
        }
        finally
        {
            updatingFields = false;
        }
        preview.Invalidate();
    }

    private void UpdateFromFields(bool resize)
    {
        if (updatingFields || cards.SelectedIndex < 0)
        {
            return;
        }
        var card = Draft[cards.SelectedIndex] with
        {
            OffsetX = (int)coordinates[0].Value, OffsetY = (int)coordinates[1].Value,
            Width = (int)coordinates[2].Value, Height = (int)coordinates[3].Value
        };
        session.SetBounds(card.Id, card.In(workArea, session.Options), resize);
        UpdateSelection();
    }

    private void AddCard()
    {
        SelectCard(session.Add());
    }

    private void RemoveCard()
    {
        int index = cards.SelectedIndex;
        if (index >= 0)
        {
            session.Remove(Draft[index].Id);
        }
    }

    private float PreviewScale => Math.Max(0.01f, Math.Min(
        (preview.ClientSize.Width - 26f) / workArea.Width, (preview.ClientSize.Height - 26f) / workArea.Height));

    private RectangleF Canvas
    {
        get
        {
            float scale = PreviewScale;
            float width = workArea.Width * scale;
            float height = workArea.Height * scale;
            return new RectangleF((preview.ClientSize.Width - width) / 2,
                (preview.ClientSize.Height - height) / 2, width, height);
        }
    }

    private RectangleF PreviewBounds(CardPlacement card)
    {
        var area = Canvas;
        var bounds = card.In(workArea, session.Options);
        float scale = PreviewScale;
        return new RectangleF(area.X + bounds.X * scale, area.Y + bounds.Y * scale,
            bounds.Width * scale, bounds.Height * scale);
    }

    private ResizeCorner? HitCorner(int index, Point location) =>
        CardResize.Hit(PreviewBounds(Draft[index]), location, 13);

    private void DrawPreview(object? sender, PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var desktop = new SolidBrush(Color.FromArgb(29, 41, 65));
        var frame = Canvas;
        graphics.FillRectangle(desktop, frame);
        if (session.Options.Mode == LayoutMode.Grid)
        {
            float grid = session.Options.GridStep * PreviewScale;
            grid *= Math.Max(1, MathF.Ceiling(6 / grid));
            using var line = new Pen(Color.FromArgb(32, Color.White));
            for (float offset = grid; offset < frame.Width; offset += grid)
            {
                float x = session.Options.FromRight ? frame.Right - offset : frame.Left + offset;
                graphics.DrawLine(line, x, frame.Top, x, frame.Bottom);
            }
            for (float offset = grid; offset < frame.Height; offset += grid)
            {
                float y = session.Options.FromBottom ? frame.Bottom - offset : frame.Top + offset;
                graphics.DrawLine(line, frame.Left, y, frame.Right, y);
            }
        }
        using var regular = new SolidBrush(Color.FromArgb(81, 100, 136));
        using var active = new SolidBrush(Color.FromArgb(52, 107, 199));
        using var closed = new SolidBrush(Color.FromArgb(52, 62, 85));
        for (int index = 0; index < Draft.Count; index++)
        {
            var bounds = PreviewBounds(Draft[index]);
            bool selected = index == cards.SelectedIndex;
            using var shape = CardPanel.RoundedBounds(bounds, 4);
            graphics.FillPath(Draft[index].Closed ? closed : selected ? active : regular, shape);
            TextRenderer.DrawText(graphics, Draft[index].DisplayTitle, Font, Rectangle.Round(bounds), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (selected)
            {
                foreach (var corner in CardResize.Corners)
                {
                    var handle = CardResize.Handle(bounds, corner, 13);
                    float dot = Math.Min(7, handle.Width * 0.65f);
                    graphics.FillEllipse(Brushes.White, handle.X + (handle.Width - dot) / 2,
                        handle.Y + (handle.Height - dot) / 2, dot, dot);
                }
            }
        }
    }

    private int HitCard(Point point)
    {
        int selected = cards.SelectedIndex;
        if (selected >= 0 && HitCorner(selected, point) is not null)
        {
            return selected;
        }
        return Enumerable.Range(0, Draft.Count).Reverse()
            .FirstOrDefault(index => PreviewBounds(Draft[index]).Contains(point), -1);
    }

    private void BeginDrag(object? sender, MouseEventArgs e)
    {
        int index = HitCard(e.Location);
        if (e.Button != MouseButtons.Left || index < 0)
        {
            return;
        }
        cards.SelectedIndex = index;
        resizeCorner = HitCorner(index, e.Location);
        dragStart = e.Location;
        initialBounds = Draft[index].In(workArea, session.Options);
        preview.Capture = true;
    }

    private void MoveDrag(object? sender, MouseEventArgs e)
    {
        if (!preview.Capture || cards.SelectedIndex < 0)
        {
            int index = HitCard(e.Location);
            preview.Cursor = index < 0 ? Cursors.Default :
                HitCorner(index, e.Location) is { } corner ? CardResize.CursorFor(corner) : Cursors.SizeAll;
            return;
        }

        int dx = (int)Math.Round((e.X - dragStart.X) / PreviewScale);
        int dy = (int)Math.Round((e.Y - dragStart.Y) / PreviewScale);
        int card = Draft[cards.SelectedIndex].Id;
        if (resizeCorner is { } handle)
        {
            session.Resize(card, initialBounds, dx, dy, handle);
        }
        else
        {
            var bounds = initialBounds;
            bounds.Offset(dx, dy);
            session.SetBounds(card, bounds, resize: false);
        }
    }
}
