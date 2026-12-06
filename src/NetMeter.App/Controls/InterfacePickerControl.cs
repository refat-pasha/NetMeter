using System.ComponentModel;
using System.Drawing.Drawing2D;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Models;

namespace NetMeter.App.Controls;

/// <summary>
/// A clickable card showing the connection being watched, with a dropdown to pick another.
/// </summary>
/// <remarks>
/// Replaces a horizontal strip of chips: one real Wi-Fi card is the common case, and a strip
/// that has to fit six adapters wraps into an unreadable stack. A single card with a
/// dropdown reads well at any count and states what is being shown at a glance.
/// </remarks>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class InterfacePickerControl : Control
{
    private readonly ComboBox _comboBox = new();

    private bool _hovered;
    private bool _droppedDown;
    private bool _suppressChange;

    public InterfacePickerControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable,
            value: true);

        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        Size = new Size(Theme.Px(420), Theme.Px(56));
        TabStop = true;

        _comboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _comboBox.DrawMode = DrawMode.OwnerDrawFixed;
        _comboBox.ItemHeight = Theme.Px(30);
        _comboBox.Visible = false;
        _comboBox.DrawItem += OnComboBoxDrawItem;
        _comboBox.SelectedIndexChanged += OnComboBoxSelectedIndexChanged;
        _comboBox.DropDownClosed += (_, _) => _droppedDown = false;

        Controls.Add(_comboBox);
    }

    /// <summary>Raised when the user chooses a different connection.</summary>
    public event EventHandler<string>? SelectionChanged;

    /// <summary>Adapter id of the connection being shown, or null for the aggregate view.</summary>
    public string? SelectedInterfaceId { get; private set; }

    /// <summary>Rebuilds the list of choices. The aggregate entry is only offered with more than one adapter.</summary>
    public void SetInterfaces(IReadOnlyList<InterfaceReading> readings, string? selectedId)
    {
        _comboBox.BeginUpdate();

        try
        {
            var previouslySelected = SelectedInterfaceId;

            _comboBox.Items.Clear();

            if (readings.Count > 1)
            {
                _comboBox.Items.Add(new Choice(TrafficSnapshot.TotalScopeId, "All connections", "Combined"));
            }

            foreach (var reading in readings)
            {
                _comboBox.Items.Add(new Choice(reading.Id, reading.Name, Shorten(reading.Description, 26)));
            }

            var wanted = selectedId ?? TrafficSnapshot.TotalScopeId;
            var index = 0;

            for (var i = 0; i < _comboBox.Items.Count; i++)
            {
                if (_comboBox.Items[i] is Choice choice
                    && string.Equals(choice.Id, wanted, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }

            if (_comboBox.Items.Count == 0)
            {
                _comboBox.SelectedIndex = -1;
                SelectedInterfaceId = null;
            }
            else
            {
                SelectedInterfaceId = selectedId;

                // Setting SelectedIndex raises SelectedIndexChanged, which reports the
                // choice from the combo box. Suppressing the handler here keeps a refresh
                // from firing the event twice: once from here and once from the change.
                _suppressChange = true;
                try
                {
                    _comboBox.SelectedIndex = index;
                }
                finally
                {
                    _suppressChange = false;
                }
            }

            // Fall back to the comparison so a caller that passed the same id still sees
            // a single notification rather than none.
            if (!string.Equals(previouslySelected, selectedId, StringComparison.OrdinalIgnoreCase))
            {
                SelectionChanged?.Invoke(this, selectedId ?? TrafficSnapshot.TotalScopeId);
            }
        }
        finally
        {
            _comboBox.EndUpdate();
        }
    }

    /// <summary>The connection name currently shown in the card.</summary>
    public string DisplayText
    {
        get
        {
            if (_comboBox.SelectedItem is Choice choice)
            {
                return choice.Name;
            }

            return "No connection";
        }
    }

    /// <summary>The adapter detail line, e.g. the hardware model.</summary>
    public string DetailText
    {
        get
        {
            if (_comboBox.SelectedItem is Choice choice)
            {
                return choice.Detail;
            }

            return "Waiting for a live adapter";
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnClick(EventArgs e)
    {
        if (_comboBox.Items.Count == 0)
        {
            return;
        }

        Focus();
        _droppedDown = true;

        // Open the real dropdown anchored to the card, so it keeps the keyboard and
        // screen-reader behaviour of a normal combo box.
        _comboBox.Visible = true;
        _comboBox.Location = new Point(0, Height - Theme.Px(2));
        _comboBox.Size = new Size(Width, Theme.Px(220));
        _comboBox.BringToFront();
        _comboBox.DroppedDown = true;

        base.OnClick(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Space or Keys.Enter ? true : base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter or Keys.Down)
        {
            e.Handled = true;
            OnClick(e);
        }

        base.OnKeyDown(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        _hovered = false;
        _droppedDown = false;
        Invalidate();
        base.OnLostFocus(e);
    }

    private void OnComboBoxSelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_suppressChange)
        {
            return;
        }

        var id = (_comboBox.SelectedItem as Choice)?.Id;
        SelectedInterfaceId = id == TrafficSnapshot.TotalScopeId ? null : id;

        _comboBox.Visible = false;
        _droppedDown = false;

        Invalidate();
        Focus();

        SelectionChanged?.Invoke(this, SelectedInterfaceId ?? TrafficSnapshot.TotalScopeId);
    }

    private void OnComboBoxDrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || sender is not ComboBox box || box.Items[e.Index] is not Choice choice)
        {
            return;
        }

        var bounds = e.Bounds;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        using var background = new SolidBrush(selected ? Theme.SurfaceRaised : Theme.Surface);
        e.Graphics.FillRectangle(background, bounds);

        using var nameFont = Theme.Font(9f);
        using var detailFont = Theme.Font(7.5f);
        using var nameBrush = new SolidBrush(Theme.TextPrimary);
        using var detailBrush = new SolidBrush(Theme.TextSecondary);

        var textBounds = new Rectangle(bounds.X + Theme.Px(10), bounds.Y + Theme.Px(4), bounds.Width - Theme.Px(20), bounds.Height - Theme.Px(8));

        TextRenderer.DrawText(
            e.Graphics,
            choice.Name,
            nameFont,
            new Rectangle(textBounds.X, textBounds.Y, textBounds.Width, Theme.Px(16)),
            selected ? Theme.TextPrimary : Theme.TextSecondary,
            TextFormatFlags.Left | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(
            e.Graphics,
            choice.Detail,
            detailFont,
            new Rectangle(textBounds.X, textBounds.Y + Theme.Px(16), textBounds.Width, Theme.Px(13)),
            Theme.TextDisabled,
            TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var radius = Theme.Px(8);

        using var path = Rounded(bounds, radius);

        var fill = _hovered || _droppedDown ? Theme.SurfaceRaised : Theme.Surface;

        using var fillBrush = new SolidBrush(fill);
        graphics.FillPath(fillBrush, path);

        using var borderPen = new Pen(_hovered || _droppedDown ? Theme.Download : Theme.Border, Theme.Px(1.25f));
        graphics.DrawPath(borderPen, path);

        var chevronColour = _hovered || _droppedDown ? Theme.Download : Theme.TextSecondary;

        DrawChevron(graphics, chevronColour, new PointF(Width - Theme.Px(22f), Height / 2f));

        using var nameFont = Theme.Font(9.5f);
        using var detailFont = Theme.Font(7.5f);

        TextRenderer.DrawText(
            graphics,
            DisplayText,
            nameFont,
            new Rectangle(Theme.Px(14), Theme.Px(9), Width - Theme.Px(46), Theme.Px(20)),
            Theme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(
            graphics,
            DetailText,
            detailFont,
            new Rectangle(Theme.Px(14), Theme.Px(29), Width - Theme.Px(46), Theme.Px(18)),
            Theme.TextSecondary,
            TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }

    private static void DrawChevron(Graphics graphics, Color colour, PointF centre)
    {
        using var pen = new Pen(colour, Theme.Px(1.75f));

        var size = Theme.Px(4f);

        graphics.DrawLine(pen, centre.X - size, centre.Y - Theme.Px(1.5f), centre.X, centre.Y + size - Theme.Px(1.5f));
        graphics.DrawLine(pen, centre.X, centre.Y + size - Theme.Px(1.5f), centre.X + size, centre.Y - Theme.Px(1.5f));
    }

    private static GraphicsPath Rounded(Rectangle bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;

        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();

        return path;
    }

    private static string Shorten(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..Math.Max(1, maxLength - 1)] + "…";

    /// <summary>One entry in the connection list.</summary>
    private sealed record Choice(string Id, string Name, string Detail);
}
