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
/// <para>
/// The dropdown itself is <see cref="InterfaceFlyout"/>, a hand-painted window of the
/// app's own — the list is drawn by the same theme as everything else and opens directly
/// under the card, rather than wherever a hidden native combo box's rectangle happens to
/// make Windows put it.
/// </para>
/// </remarks>
[ToolboxItem(true)]
[DesignerCategory("Code")]
public sealed class InterfacePickerControl : Control
{
    private readonly List<InterfaceChoice> _choices = [];

    private InterfaceFlyout? _flyout;
    private bool _hovered;
    private bool _droppedDown;
    private bool _suppressNextOpen;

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
        Size = new Size(Theme.Px(420), Theme.Px(56));
        TabStop = true;
    }

    /// <summary>Raised when the user chooses a different connection.</summary>
    public event EventHandler<string>? SelectionChanged;

    /// <summary>Adapter id of the connection being shown, or null for the aggregate view.</summary>
    public string? SelectedInterfaceId { get; private set; }

    /// <summary>The choices on offer, the aggregate entry first when it is offered at all.</summary>
    internal IReadOnlyList<InterfaceChoice> Choices => _choices;

    /// <summary>The open dropdown, when there is one.</summary>
    internal InterfaceFlyout? ActiveDropdown => _flyout;

    /// <summary>
    /// Whether there is anything to pick. A single adapter is a statement, not a choice:
    /// the dropdown exists to choose between cards, and a machine with one card has
    /// nothing to choose, so the card shows no chevron and opens nothing when clicked —
    /// a menu of one reads as though the list had failed to load.
    /// </summary>
    internal bool CanPick => _choices.Count > 1;

    /// <summary>Rebuilds the list of choices. The aggregate entry is only offered with more than one adapter.</summary>
    public void SetInterfaces(IReadOnlyList<InterfaceReading> readings, string? selectedId)
    {
        var previouslySelected = SelectedInterfaceId;

        _choices.Clear();

        if (readings.Count > 1)
        {
            _choices.Add(new InterfaceChoice(TrafficSnapshot.TotalScopeId, "All connections", "Combined"));
        }

        foreach (var reading in readings)
        {
            _choices.Add(new InterfaceChoice(reading.Id, reading.Name, Shorten(reading.Description, 26)));
        }

        SelectedInterfaceId = _choices.Count == 0 ? null : selectedId;

        // The card is only a menu when there is more than one thing on it.
        Cursor = CanPick ? Cursors.Hand : Cursors.Default;

        Invalidate();

        // A refresh from the monitor arrives every second; the event fires only when
        // the selection genuinely differs, so a caller feeding the same list back does
        // not see a storm of notifications.
        //
        // An empty list says nothing at all — it has nothing to select. Reporting a
        // change from an empty list used to send the card and the window into a mutual
        // re-render with no end: every refresh reset the selection to nothing and
        // reported a change, every report re-rendered the picker, every re-render
        // reported again — until the stack ran out and the app died during startup on
        // a machine whose first adapter read comes back empty with a remembered
        // selection in settings.
        if (_choices.Count > 0
            && !string.Equals(previouslySelected, selectedId, StringComparison.OrdinalIgnoreCase))
        {
            SelectionChanged?.Invoke(this, selectedId ?? TrafficSnapshot.TotalScopeId);
        }
    }

    /// <summary>The connection name currently shown in the card.</summary>
    public string DisplayText
    {
        get
        {
            var choice = SelectedChoice;

            return choice?.Name ?? "No connection";
        }
    }

    /// <summary>The adapter detail line, e.g. the hardware model.</summary>
    public string DetailText
    {
        get
        {
            var choice = SelectedChoice;

            return choice?.Detail ?? "Waiting for a live adapter";
        }
    }

    /// <summary>
    /// The choice the card is showing: the selected adapter's entry, or the first entry
    /// when the remembered selection is no longer among the choices.
    /// </summary>
    private InterfaceChoice? SelectedChoice
    {
        get
        {
            var wanted = SelectedInterfaceId ?? TrafficSnapshot.TotalScopeId;

            return _choices.FirstOrDefault(choice =>
                       string.Equals(choice.Id, wanted, StringComparison.OrdinalIgnoreCase))
                   ?? _choices.FirstOrDefault();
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
        _suppressNextOpen = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnClick(EventArgs e)
    {
        // Nothing to pick — a single adapter — is a statement, not a menu: clicking it
        // must not open a one-row list that reads as though the others failed to load.
        if (!CanPick)
        {
            return;
        }

        // The click that closes the list must not also reopen it: the flyout dismisses
        // itself when the trigger is pressed (it loses activation first), and marks the
        // dismissal so it can be swallowed here.
        if (_suppressNextOpen)
        {
            _suppressNextOpen = false;
            return;
        }

        Focus();

        var flyout = new InterfaceFlyout(_choices, SelectedInterfaceId ?? TrafficSnapshot.TotalScopeId);

        flyout.SelectionPicked += OnFlyoutSelectionPicked;
        flyout.Closed += OnFlyoutClosed;

        _flyout = flyout;
        _droppedDown = true;
        Invalidate();

        flyout.ShowBelow(this, FindForm());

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

        // While the list is open the flyout holds the focus, not the card; the card
        // keeps its open state so the trigger still reads as the thing that is open.
        if (_flyout is null)
        {
            _droppedDown = false;
        }

        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _flyout?.Dismiss();
            _flyout = null;
        }

        base.Dispose(disposing);
    }

    private void OnFlyoutSelectionPicked(InterfaceChoice choice)
    {
        SelectedInterfaceId = choice.Id == TrafficSnapshot.TotalScopeId ? null : choice.Id;

        Invalidate();

        SelectionChanged?.Invoke(this, SelectedInterfaceId ?? TrafficSnapshot.TotalScopeId);
    }

    private void OnFlyoutClosed(object? sender, EventArgs e)
    {
        _droppedDown = false;
        _suppressNextOpen = sender is InterfaceFlyout { ClosedByTrigger: true };
        _flyout = null;
        Invalidate();

        // The flyout takes the keyboard focus while it is open; give it back so the
        // card keeps handling Space and Enter afterwards.
        if (!IsDisposed && !Disposing)
        {
            Focus();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var radius = Theme.Px(8);

        using var path = Rounded(bounds, radius);

        // The active look — raised fill, green border — belongs to a menu. With
        // nothing to pick, the card is informational and keeps its resting look even
        // under the pointer, so hover does not promise something a click will not
        // deliver.
        var active = CanPick && (_hovered || _droppedDown);

        var fill = active ? Theme.SurfaceRaised : Theme.Surface;

        using var fillBrush = new SolidBrush(fill);
        graphics.FillPath(fillBrush, path);

        using var borderPen = new Pen(active ? Theme.Download : Theme.Border, Theme.Px(1.25f));
        graphics.DrawPath(borderPen, path);

        if (CanPick)
        {
            DrawChevron(
                graphics,
                active ? Theme.Download : Theme.TextSecondary,
                new PointF(Width - Theme.Px(22f), Height / 2f));
        }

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
}
