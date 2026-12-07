using System.Drawing.Drawing2D;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Controls;

/// <summary>One connection the picker can show: the id the monitor knows it by, plus its two display lines.</summary>
internal sealed record InterfaceChoice(string Id, string Name, string Detail);

/// <summary>
/// The connection list that drops from the picker: a borderless, hand-painted window
/// that opens directly under the trigger.
/// </summary>
/// <remarks>
/// The list used to be a hidden native ComboBox made visible for the duration of a
/// click. The combo's rectangle was 220 px tall inside a 56 px control, so Windows
/// dropped its unthemeable list wherever that rectangle happened to end — over the
/// gauges, with no edge, no shadow, and no separation from the content behind it. A
/// window of our own drops exactly below the trigger, wears the same chrome as the rest
/// of the app, and keeps the keyboard behaviour a combo box has: arrows to move,
/// Enter or Space to choose, Escape to dismiss.
/// </remarks>
internal sealed class InterfaceFlyout : Form
{
    /// <summary>Height of one row, in design pixels.</summary>
    private const int RowHeightDesign = 34;

    /// <summary>The corner radius, matching the trigger's rounded box.</summary>
    private const float RadiusDesign = 8f;

    private readonly IReadOnlyList<InterfaceChoice> _choices;
    private readonly int _selected;
    private Control? _anchor;

    private int _hovered = -1;
    private int _highlight;
    private int _firstRow;
    private int _visibleRows;
    private bool _dismissed;

    public InterfaceFlyout(IReadOnlyList<InterfaceChoice> choices, string highlightId)
    {
        ArgumentNullException.ThrowIfNull(choices);

        _choices = choices;
        _selected = IndexOf(highlightId);
        _highlight = _selected;

        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Surface;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TabStop = false;
    }

    /// <summary>Raised when the user chooses a connection. Not raised when the list is dismissed without a choice.</summary>
    public event Action<InterfaceChoice>? SelectionPicked;

    /// <summary>
    /// Whether the last dismissal was a click on the trigger itself — read by the picker
    /// so that the click which closes the list does not also reopen it.
    /// </summary>
    public bool ClosedByTrigger { get; private set; }

    /// <summary>Height of one row, in physical pixels.</summary>
    internal int RowHeight => Theme.Px(RowHeightDesign);

    /// <summary>Opens the list directly below the anchor, flipping above it when there is no room.</summary>
    public void ShowBelow(Control anchor, Form? owner)
    {
        ArgumentNullException.ThrowIfNull(anchor);

        _anchor = anchor;

        var trigger = anchor.RectangleToScreen(anchor.ClientRectangle);
        var area = Screen.FromRectangle(trigger).WorkingArea;

        Width = anchor.Width;

        var rows = Math.Min(_choices.Count, Math.Max(1, (area.Height - Theme.Px(4)) / RowHeight));
        _visibleRows = Math.Max(1, rows);
        Height = _visibleRows * RowHeight;

        // Bring the current connection into view rather than opening on a page it is not on.
        if (_selected >= _visibleRows)
        {
            _firstRow = Math.Clamp(_selected - _visibleRows + 1, 0, Math.Max(0, _choices.Count - _visibleRows));
        }

        var gap = Theme.Px(2);

        var top = trigger.Bottom + gap;

        if (top + Height > area.Bottom)
        {
            var above = trigger.Top - gap - Height;

            top = above >= area.Top ? above : Math.Max(area.Top, area.Bottom - Height);
        }

        var left = Math.Clamp(trigger.X, area.Left, Math.Max(area.Left, area.Right - Width));

        Location = new Point(left, top);

        Show(owner);
    }

    /// <summary>Chooses the connection at an index, if there is one there.</summary>
    internal void Pick(int index)
    {
        if (index < 0 || index >= _choices.Count)
        {
            return;
        }

        var choice = _choices[index];

        _dismissed = true;

        SelectionPicked?.Invoke(choice);

        Close();
    }

    /// <summary>Dismisses the list without a choice, without it counting as a trigger click.</summary>
    internal void Dismiss()
    {
        _dismissed = true;
        Close();
    }

    /// <summary>
    /// The shadow that separates the list from the window it floats over — the same cue
    /// the settings and history dialogs wear.
    /// </summary>
    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;

            DialogChrome.ApplyDropShadow(ref parameters);

            return parameters;
        }
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);

        // A deliberate dismissal (Escape, a pick, the card going away) takes no part in
        // this: only an outside click lands here.
        if (_dismissed)
        {
            return;
        }

        // Clicking the trigger while the list is open should close it, not close and
        // then instantly reopen it. Deactivate fires before the trigger's click is
        // raised, so the click's destination is read from the pointer: when it is
        // inside the trigger, this dismissal was that click.
        if (_anchor is { IsDisposed: false })
        {
            var trigger = _anchor.RectangleToScreen(_anchor.ClientRectangle);

            ClosedByTrigger = trigger.Contains(Cursor.Position);
        }

        Close();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        switch (e.KeyCode)
        {
            case Keys.Up:
                MoveHighlight(-1);
                e.Handled = true;
                break;

            case Keys.Down:
                MoveHighlight(1);
                e.Handled = true;
                break;

            case Keys.Enter:
            case Keys.Space:
                Pick(_highlight);
                e.Handled = true;
                break;

            case Keys.Escape:
                Dismiss();
                e.Handled = true;
                break;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        var row = RowAt(e.Location);

        if (row == _hovered)
        {
            return;
        }

        _hovered = row;

        // The keyboard highlight follows the pointer, so Enter after mousing picks
        // what the user is looking at.
        if (row >= 0)
        {
            _highlight = row;
        }

        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = -1;
        Invalidate();

        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        Pick(RowAt(e.Location));
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);

        var rows = Math.Max(1, Math.Abs(e.Delta) / 120);

        _firstRow = Math.Clamp(
            _firstRow - Math.Sign(e.Delta) * rows,
            0,
            Math.Max(0, _choices.Count - _visibleRows));

        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);

        // Clip the window to the rounded shape, so the corners are genuinely round and
        // clicks on them fall through to whatever is behind — the same trick the
        // compact readout uses.
        var previous = Region;
        Region = new Region(BuildPath());
        previous?.Dispose();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        using var outline = BuildPath();

        using (var fill = new SolidBrush(Theme.Surface))
        {
            graphics.FillPath(fill, outline);
        }

        for (var row = 0; row < _visibleRows; row++)
        {
            var index = _firstRow + row;

            if (index >= _choices.Count)
            {
                break;
            }

            var hot = index == _hovered || index == _highlight;

            if (!hot && index != _selected)
            {
                continue;
            }

            var bounds = new Rectangle(0, row * RowHeight, Width, RowHeight);

            // Highlight fills are clipped to the outline so a highlighted row at the
            // end of the list cannot paint over the rounded corners.
            graphics.SetClip(outline);

            if (hot)
            {
                using var highlight = new SolidBrush(Theme.SurfaceRaised);
                graphics.FillRectangle(highlight, bounds);
            }

            if (index == _selected)
            {
                // The accent bar the stat cards use: the connection currently in
                // effect is named by colour rather than by a tick the reader has to
                // compare positions to see.
                using var accent = new SolidBrush(Theme.Download);
                graphics.FillRectangle(accent, 0, bounds.Y, Theme.Px(3), bounds.Height);
            }

            graphics.ResetClip();
        }

        DrawRows(graphics);

        using (var border = new Pen(Theme.Border, Theme.Px(1f)))
        {
            graphics.DrawPath(border, outline);
        }
    }

    private void DrawRows(Graphics graphics)
    {
        const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.NoPadding;

        for (var row = 0; row < _visibleRows; row++)
        {
            var index = _firstRow + row;

            if (index >= _choices.Count)
            {
                break;
            }

            var choice = _choices[index];
            var top = row * RowHeight;

            var hot = index == _hovered || index == _highlight;

            // The hot row and the connection in effect read as foreground; the rest
            // sit one step back, so the list reads as one thing with a moving part
            // rather than five equally loud lines.
            Theme.DrawText(
                graphics,
                choice.Name,
                Theme.Body,
                new Rectangle(Theme.Px(14), top + Theme.Px(5), Width - Theme.Px(28), Theme.Px(16)),
                hot || index == _selected ? Theme.TextPrimary : Theme.TextSecondary,
                Flags);

            Theme.DrawText(
                graphics,
                choice.Detail,
                Theme.Tiny,
                new Rectangle(Theme.Px(14), top + Theme.Px(20), Width - Theme.Px(28), Theme.Px(13)),
                Theme.TextDisabled,
                Flags);
        }
    }

    private int IndexOf(string id)
    {
        for (var index = 0; index < _choices.Count; index++)
        {
            if (string.Equals(_choices[index].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return 0;
    }

    private int RowAt(Point location)
    {
        var row = location.Y / RowHeight;

        if (row < 0 || row >= _visibleRows)
        {
            return -1;
        }

        var index = _firstRow + row;

        return index < _choices.Count ? index : -1;
    }

    private void MoveHighlight(int step)
    {
        if (_choices.Count == 0)
        {
            return;
        }

        _highlight = Math.Clamp(_highlight + step, 0, _choices.Count - 1);
        _hovered = -1;

        // Keep the highlighted row on screen as the arrows run past the ends.
        if (_highlight < _firstRow)
        {
            _firstRow = _highlight;
        }
        else if (_highlight >= _firstRow + _visibleRows)
        {
            _firstRow = _highlight - _visibleRows + 1;
        }

        Invalidate();
    }

    /// <summary>The rounded outline the whole window is shaped and painted from.</summary>
    private GraphicsPath BuildPath()
    {
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var radius = Theme.Px(RadiusDesign);
        var diameter = radius * 2f;

        var path = new GraphicsPath();

        path.AddArc(new RectangleF(bounds.Left, bounds.Top, diameter, diameter), 180f, 90f);
        path.AddArc(new RectangleF(bounds.Right - diameter, bounds.Top, diameter, diameter), 270f, 90f);
        path.AddArc(new RectangleF(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter), 0f, 90f);
        path.AddArc(new RectangleF(bounds.Left, bounds.Bottom - diameter, diameter, diameter), 90f, 90f);
        path.CloseFigure();

        return path;
    }
}
