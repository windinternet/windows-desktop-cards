using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DesktopCards;

internal sealed class AppearancePanel : UserControl
{
    private sealed record Scope(int? Id)
    {
        public override string ToString() => Id is int id ? $"卡片 {id + 1}" : "所有卡片的默认外观";
    }

    private readonly LayoutEditSession session;
    private readonly ComboBox scopes = new()
    {
        Width = 168, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "外观应用范围"
    };
    private readonly CheckBox followDefault = new() { Text = "跟随默认外观", AutoSize = true };
    private readonly TextBox title = new()
    {
        AccessibleName = "卡片标题", MaxLength = CardAppearance.MaximumTitleLength, Dock = DockStyle.Fill
    };
    private readonly CheckBox showTitle = Option("显示标题");
    private readonly CheckBox showLabels = Option("显示图标名称");
    private readonly CheckBox showBorder = Option("显示细边框");
    private readonly NumericUpDown iconSize = Number("图标大小", CardAppearance.MinimumIconSize, CardAppearance.MaximumIconSize);
    private readonly NumericUpDown iconGap = Number("排列间距", 0, CardAppearance.MaximumIconGap);
    private readonly NumericUpDown corner = Number("圆角", 0, CardAppearance.MaximumCornerRadius);
    private readonly TrackBar transparency = Slider("透明度", 100);
    private readonly TrackBar blur = Slider("模糊强度", CardAppearance.MaximumBlur);
    private readonly Label transparencyValue = ValueLabel();
    private readonly Label blurValue = ValueLabel();
    private readonly Button glass = ColorButton("选择玻璃颜色");
    private readonly Button text = ColorButton("选择文字颜色");
    private readonly Button reset = new() { Text = "恢复默认外观", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    private bool loading;
    private int glassRgb;
    private int textRgb;

    internal AppearancePanel(LayoutEditSession session)
    {
        this.session = session;
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        var body = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        Controls.Add(body);
        var root = new TableLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(12, 12, 12, 0), ColumnCount = 2, RowCount = 4
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        body.Controls.Add(root);

        var target = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        target.Controls.AddRange([new Label
        {
            Text = "应用到", AutoSize = true, Margin = new Padding(3, 7, 5, 0)
        }, scopes, followDefault]);
        followDefault.Margin = new Padding(12, 6, 0, 0);
        root.Controls.Add(target, 0, 0);
        root.SetColumnSpan(target, 2);

        var content = Group(root, 0, "内容");
        AddRow(content, 1, "标题", title);
        AddRow(content, 2, "", showTitle);
        AddRow(content, 3, "", showLabels);
        AddRow(content, 4, "图标大小", iconSize);
        AddRow(content, 5, "排列间距", iconGap);
        AddRow(content, 6, "文字颜色", text);

        var material = Group(root, 1, "玻璃");
        AddRow(material, 1, "玻璃颜色", glass);
        AddRow(material, 2, "透明度", SliderRow(transparency, transparencyValue));
        AddRow(material, 3, "模糊强度", SliderRow(blur, blurValue));
        AddRow(material, 4, "圆角", corner);
        AddRow(material, 5, "", showBorder);
        root.Controls.Add(reset, 0, 2);

        var hint = new Label
        {
            Text = "更改会即时预览。透明度只调节底色，模糊强度可单独设置。",
            ForeColor = Color.FromArgb(68, 80, 103),
            AutoSize = true, Margin = new Padding(3, 12, 3, 0)
        };
        root.Controls.Add(hint, 0, 3);
        root.SetColumnSpan(hint, 2);

        scopes.SelectedIndexChanged += (_, _) =>
        {
            if (!loading)
            {
                ReadControls();
            }
        };
        followDefault.CheckedChanged += (_, _) =>
        {
            if (!loading && SelectedCard is { } card)
            {
                session.SetCardAppearance(card.Id, followDefault.Checked ? null : session.Appearance);
            }
        };
        title.TextChanged += (_, _) =>
        {
            if (!loading && SelectedCard is { } card)
            {
                session.SetCardTitle(card.Id, title.Text);
            }
        };
        showTitle.CheckedChanged += (_, _) => Publish();
        showLabels.CheckedChanged += (_, _) => Publish();
        showBorder.CheckedChanged += (_, _) => Publish();
        iconSize.ValueChanged += (_, _) => Publish();
        iconGap.ValueChanged += (_, _) => Publish();
        corner.ValueChanged += (_, _) => Publish();
        transparency.ValueChanged += (_, _) => Publish();
        blur.ValueChanged += (_, _) => Publish();
        glass.Click += (_, _) => ChooseColor(isGlass: true);
        text.Click += (_, _) => ChooseColor(isGlass: false);
        reset.Click += (_, _) =>
        {
            if (SelectedCard is { } card)
            {
                session.SetCardAppearance(card.Id, null);
            }
            else
            {
                session.SetDefaultAppearance(CardAppearance.Default);
            }
        };
        session.Changed += RefreshScopes;
        RefreshScopes();
    }

    private CardPlacement? SelectedCard => scopes.SelectedItem is Scope { Id: int id }
        ? session.Cards.FirstOrDefault(card => card.Id == id) : null;

    private void RefreshScopes()
    {
        Scope[] values = [new Scope(null), .. session.Cards.Select(card => new Scope(card.Id))];
        if (!scopes.Items.Cast<Scope>().SequenceEqual(values))
        {
            var selected = scopes.SelectedItem as Scope;
            loading = true;
            try
            {
                scopes.Items.Clear();
                scopes.Items.AddRange(values);
                scopes.SelectedIndex = Math.Max(0, Array.IndexOf(values, selected));
            }
            finally
            {
                loading = false;
            }
        }
        ReadControls();
    }

    private void ReadControls()
    {
        var card = SelectedCard;
        var style = card?.Appearance ?? session.Appearance;
        loading = true;
        try
        {
            followDefault.Visible = card is not null;
            followDefault.Checked = card is not null && card.Appearance is null;
            title.Enabled = card is not null;
            title.PlaceholderText = card is null ? "每张卡片可单独命名" : $"卡片 {card.Id + 1}";
            if (title.Text != (card?.Title ?? ""))
            {
                title.Text = card?.Title ?? "";
            }

            bool editable = card is null || card.Appearance is not null;
            foreach (var control in new Control[]
            {
                showTitle, showLabels, showBorder, iconSize, iconGap, corner, transparency, blur, glass, text, reset
            })
            {
                control.Enabled = editable;
            }
            reset.Text = card is null ? "恢复默认外观" : "恢复跟随默认";
            showTitle.Checked = style.ShowTitle;
            showLabels.Checked = style.ShowIconNames;
            showBorder.Checked = style.ShowBorder;
            iconSize.Value = style.IconSize;
            iconGap.Value = style.IconGap;
            corner.Value = style.CornerRadius;
            transparency.Value = style.Transparency;
            blur.Value = style.Blur;
            transparencyValue.Text = $"{style.Transparency}%";
            blurValue.Text = style.Blur.ToString();
            glassRgb = style.GlassRgb;
            textRgb = style.TextRgb;
            ColorSwatch(glass, style.GlassColor);
            ColorSwatch(text, style.TextColor);
        }
        finally
        {
            loading = false;
        }
    }

    private void Publish()
    {
        if (loading)
        {
            return;
        }
        var style = new CardAppearance(showTitle.Checked, showLabels.Checked, (int)iconSize.Value,
            (int)iconGap.Value, glassRgb, transparency.Value, blur.Value, (int)corner.Value,
            textRgb, showBorder.Checked);
        if (SelectedCard is { Appearance: not null } card)
        {
            session.SetCardAppearance(card.Id, style);
        }
        else if (SelectedCard is null)
        {
            session.SetDefaultAppearance(style);
        }
    }

    private void ChooseColor(bool isGlass)
    {
        using var picker = new ColorDialog
        {
            FullOpen = true, Color = Color.FromArgb(255, Color.FromArgb(isGlass ? glassRgb : textRgb))
        };
        if (picker.ShowDialog(this) == DialogResult.OK)
        {
            if (isGlass)
            {
                glassRgb = picker.Color.ToArgb() & 0xFFFFFF;
            }
            else
            {
                textRgb = picker.Color.ToArgb() & 0xFFFFFF;
            }
            Publish();
        }
    }

    private static TableLayoutPanel Group(TableLayoutPanel root, int column, string heading)
    {
        var group = new TableLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7,
            Margin = new Padding(3, 12, 18, 7)
        };
        group.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));
        group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var title = new Label { Text = heading, ForeColor = Color.FromArgb(28, 62, 106),
            AutoSize = true, Margin = new Padding(3, 0, 3, 8) };
        group.Controls.Add(title, 0, 0);
        group.SetColumnSpan(title, 2);
        root.Controls.Add(group, column, 1);
        return group;
    }

    private static void AddRow(TableLayoutPanel group, int row, string label, Control control)
    {
        if (label.Length > 0)
        {
            group.Controls.Add(new Label { Text = label, Anchor = AnchorStyles.Left, AutoSize = true }, 0, row);
        }
        group.Controls.Add(control, 1, row);
    }

    private static CheckBox Option(string label) => new() { Text = label, AutoSize = true };
    private static NumericUpDown Number(string label, int minimum, int maximum) =>
        new() { AccessibleName = label, Minimum = minimum, Maximum = maximum, Width = 78 };
    private static TrackBar Slider(string label, int maximum) =>
        new() { AccessibleName = label, Maximum = maximum, TickStyle = TickStyle.None, AutoSize = false,
            Height = 25, Dock = DockStyle.Fill, Margin = new Padding(0, 3, 0, 0) };
    private static Label ValueLabel() => new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private static Button ColorButton(string label) => new()
    {
        AccessibleName = label, FlatStyle = FlatStyle.Flat, Width = 89, Height = 26, UseVisualStyleBackColor = false
    };

    private static Control SliderRow(TrackBar slider, Label value)
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Height = 29 };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        row.Controls.Add(slider, 0, 0);
        row.Controls.Add(value, 1, 0);
        return row;
    }

    private static void ColorSwatch(Button button, Color color)
    {
        button.BackColor = color;
        button.ForeColor = color.GetBrightness() >= 0.6f ? Color.Black : Color.White;
        button.Text = $"#{color.ToArgb() & 0xFFFFFF:X6}";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            session.Changed -= RefreshScopes;
        }
        base.Dispose(disposing);
    }
}
