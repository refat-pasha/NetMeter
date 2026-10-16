using System.Drawing;
using System.Windows.Forms;
using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Forms;

partial class SettingsForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components is not null))
        {
            components.Dispose();
        }

        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    private void InitializeComponent()
    {
        this.captionBar = new Panel();
        this.titleLabel = new Label();
        this.cancelButton = new FlatButton();
        this.saveButton = new FlatButton();
        this.host = new Panel();
        this.sectionAlerts = SectionCaption("DOWNLOAD LIMITS");
        this.dailyQuotaLabel = FieldLabel("Daily limit (MB, 0 = off)");
        this.dailyQuotaNumeric = new NumberField();
        this.monthlyQuotaLabel = FieldLabel("Monthly limit (MB, 0 = off)");
        this.monthlyQuotaNumeric = new NumberField();
        this.sectionBehaviour = SectionCaption("SAMPLING");
        this.intervalLabel = FieldLabel("Sample every (ms)");
        this.intervalNumeric = new NumberField();
        this.windowLabel = FieldLabel("Graph window (seconds)");
        this.windowNumeric = new NumberField();
        this.sectionHistory = SectionCaption("HISTORY AND STARTUP");
        this.retentionLabel = FieldLabel("Keep history (days)");
        this.retentionNumeric = new NumberField();
        this.notifyCheck = new CheckRow();
        this.trayCheck = new CheckRow();
        this.startupCheck = new CheckRow();
        this.captionBar.SuspendLayout();
        this.host.SuspendLayout();
        this.SuspendLayout();

        ConfigureCaptionBar();
        ConfigureFields();
        ConfigureCheckRows();
        PlaceRows();

        // Auto-scaling is handled by Theme.Px, as in MainForm. Leaving AutoScaleMode.Dpi
        // on as well would apply the factor to these sizes a second time.
        this.AutoScaleMode = AutoScaleMode.None;
        this.BackColor = Theme.Background;
        this.ClientSize = new Size(Theme.Px(FormWidth), Theme.Px(FormHeight));
        this.Font = Theme.Body;
        this.ForeColor = Theme.TextPrimary;
        this.FormBorderStyle = FormBorderStyle.None;

        // Fixed, not minimum: every row is placed by hand, so a smaller window would
        // clip the last one rather than reflow it.
        this.MinimumSize = new Size(Theme.Px(FormWidth), Theme.Px(FormHeight));
        this.Name = "SettingsForm";
        this.Padding = new Padding(1);
        this.ShowInTaskbar = false;
        this.StartPosition = FormStartPosition.CenterParent;
        this.Text = "Net Meter Settings";
        this.AcceptButton = this.saveButton;
        this.CancelButton = this.cancelButton;

        // Dock order is back to front: the host is added first, so it is laid out
        // after the caption bar has claimed the top edge.
        this.Controls.Add(this.host);
        this.Controls.Add(this.captionBar);

        this.captionBar.ResumeLayout(false);
        this.captionBar.PerformLayout();
        this.host.ResumeLayout(false);
        this.ResumeLayout(false);
    }

    #endregion

    /// <summary>Width of the dialog in design pixels.</summary>
    private const int FormWidth = 440;

    /// <summary>Height of the dialog in design pixels.</summary>
    private const int FormHeight = 446;

    /// <summary>Height of one caption-plus-field row, in design pixels.</summary>
    private const int RowHeight = 32;

    /// <summary>Width of a number field, in design pixels.</summary>
    private const int FieldWidth = 132;

    /// <summary>Left and right gutter, in design pixels.</summary>
    private const int Gutter = 18;

    /// <summary>
    /// Stacks the rows down the dialog.
    /// </summary>
    /// <remarks>
    /// The positions are worked out from one running <c>top</c> rather than written out as
    /// fixed coordinates. Hand-placed rows drift out of alignment the first time one of them
    /// changes height, and the drift is invisible until it clips something.
    /// </remarks>
    private void PlaceRows()
    {
        var top = 14;

        top = PlaceSection(sectionAlerts, top);
        top = PlaceRow(dailyQuotaLabel, dailyQuotaNumeric, top);
        top = PlaceRow(monthlyQuotaLabel, monthlyQuotaNumeric, top);

        top = PlaceSection(sectionBehaviour, top);
        top = PlaceRow(intervalLabel, intervalNumeric, top);
        top = PlaceRow(windowLabel, windowNumeric, top);

        top = PlaceSection(sectionHistory, top);
        top = PlaceRow(retentionLabel, retentionNumeric, top);

        top += 14;

        foreach (var row in new[] { notifyCheck, trayCheck, startupCheck })
        {
            row.Location = new Point(Theme.Px(Gutter), Theme.Px(top));
            top += 32;
        }
    }

    private static int PlaceSection(Label section, int top)
    {
        section.Location = new Point(Theme.Px(Gutter), Theme.Px(top));

        return top + 26;
    }

    /// <summary>
    /// Places a caption on the left and its field on the right, on one line.
    /// </summary>
    /// <remarks>
    /// The field is positioned from the form's own width, so the right-hand column stays
    /// aligned and there is a single place to change the gutter.
    /// </remarks>
    private static int PlaceRow(Control label, Control field, int top)
    {
        label.Location = new Point(Theme.Px(Gutter), Theme.Px(top));
        label.Height = Theme.Px(RowHeight);

        // The label's width has to be set explicitly. With AutoSize off, an unset Width
        // leaves it at the control default, the caption wraps onto two lines, and the
        // second line lands on top of the next section heading.
        label.Width = Theme.Px(FormWidth) - (Theme.Px(Gutter) * 2) - Theme.Px(FieldWidth) - Theme.Px(8);

        field.Location = new Point(
            Theme.Px(FormWidth) - Theme.Px(Gutter) - Theme.Px(FieldWidth),
            Theme.Px(top + 2));
        field.Size = new Size(Theme.Px(FieldWidth), Theme.Px(28));

        return top + RowHeight;
    }


    private void ConfigureCaptionBar()
    {
        this.captionBar.BackColor = Theme.Background;
        this.captionBar.Controls.Add(this.titleLabel);
        this.captionBar.Controls.Add(this.cancelButton);
        this.captionBar.Controls.Add(this.saveButton);
        this.captionBar.Dock = DockStyle.Top;
        this.captionBar.Location = new Point(0, 0);
        this.captionBar.Name = "captionBar";
        this.captionBar.Size = new Size(Theme.Px(FormWidth), Theme.Px(46));

        this.titleLabel.AutoSize = true;
        this.titleLabel.BackColor = Theme.Background;
        this.titleLabel.Font = Theme.Caption;
        this.titleLabel.ForeColor = Theme.TextPrimary;
        this.titleLabel.Location = new Point(Theme.Px(18), Theme.Px(15));
        this.titleLabel.Name = "titleLabel";
        this.titleLabel.Text = "Settings";

        this.cancelButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.cancelButton.BackColor = Theme.Background;
        this.cancelButton.Font = Theme.Small;
        this.cancelButton.ForeColor = Theme.TextSecondary;
        this.cancelButton.Location = new Point(Theme.Px(344), Theme.Px(10));
        this.cancelButton.Name = "cancelButton";
        this.cancelButton.Size = new Size(Theme.Px(78), Theme.Px(26));
        this.cancelButton.TabIndex = 4;
        this.cancelButton.Text = "Cancel";
        this.cancelButton.Click += new EventHandler(this.OnCancelClick);

        this.saveButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.saveButton.BackColor = Theme.Background;
        this.saveButton.Font = Theme.Small;
        this.saveButton.ForeColor = Theme.Background;
        this.saveButton.IsPrimary = true;
        this.saveButton.Location = new Point(Theme.Px(258), Theme.Px(10));
        this.saveButton.Name = "saveButton";
        this.saveButton.Size = new Size(Theme.Px(78), Theme.Px(26));
        this.saveButton.TabIndex = 3;
        this.saveButton.Text = "Save";
        this.saveButton.Click += new EventHandler(this.OnSaveClick);
    }

    private void ConfigureFields()
    {
        this.host.AutoScroll = true;
        this.host.BackColor = Theme.Background;
        this.host.Controls.Add(this.sectionAlerts);
        this.host.Controls.Add(this.dailyQuotaLabel);
        this.host.Controls.Add(this.dailyQuotaNumeric);
        this.host.Controls.Add(this.monthlyQuotaLabel);
        this.host.Controls.Add(this.monthlyQuotaNumeric);
        this.host.Controls.Add(this.sectionBehaviour);
        this.host.Controls.Add(this.intervalLabel);
        this.host.Controls.Add(this.intervalNumeric);
        this.host.Controls.Add(this.windowLabel);
        this.host.Controls.Add(this.windowNumeric);
        this.host.Controls.Add(this.sectionHistory);
        this.host.Controls.Add(this.retentionLabel);
        this.host.Controls.Add(this.retentionNumeric);
        this.host.Controls.Add(this.notifyCheck);
        this.host.Controls.Add(this.trayCheck);
        this.host.Controls.Add(this.startupCheck);
        this.host.Dock = DockStyle.Fill;
        this.host.Location = new Point(0, Theme.Px(46));
        this.host.Name = "host";
        this.host.Size = new Size(Theme.Px(FormWidth), Theme.Px(FormHeight - 48));

        // MB, and a ceiling far past any real allowance.
        Configure(dailyQuotaNumeric, minimum: 0, maximum: 1_048_576, increment: 100);
        Configure(monthlyQuotaNumeric, minimum: 0, maximum: 1_048_576, increment: 500);

        // 250 ms is the fastest the monitor can sample meaningfully; 10 s is the slowest
        // worth offering, since below that the readout stops feeling live.
        Configure(intervalNumeric, minimum: 250, maximum: 10_000, increment: 100);
        Configure(windowNumeric, minimum: 15, maximum: 600, increment: 15);
        Configure(retentionNumeric, minimum: 1, maximum: 3_650, increment: 30);
    }

    private static void Configure(NumberField field, long minimum, long maximum, long increment)
    {
        field.Minimum = minimum;
        field.Maximum = maximum;
        field.Increment = increment;
    }

    private void ConfigureCheckRows()
    {
        this.notifyCheck.Name = "notifyCheck";
        this.notifyCheck.Size = new Size(Theme.Px(404), Theme.Px(28));
        this.notifyCheck.TabIndex = 13;
        this.notifyCheck.Text = "Notify me when a limit is passed";

        this.trayCheck.Name = "trayCheck";
        this.trayCheck.Size = new Size(Theme.Px(404), Theme.Px(28));
        this.trayCheck.TabIndex = 14;
        this.trayCheck.Text = "Closing the window hides it to the tray";

        this.startupCheck.Name = "startupCheck";
        this.startupCheck.Size = new Size(Theme.Px(404), Theme.Px(28));
        this.startupCheck.TabIndex = 15;
        this.startupCheck.Text = "Start when Windows starts";
    }

    /// <summary>A small coloured heading above a group of rows.</summary>
    private static Label SectionCaption(string text) => new()
    {
        AutoSize = true,
        BackColor = Theme.Background,
        Font = Theme.StatLabel,
        ForeColor = Theme.Download,
        Text = text,
    };

    /// <summary>The caption on the left of a numbered row.</summary>
    private static Label FieldLabel(string text) => new()
    {
        AutoSize = false,
        BackColor = Theme.Background,
        Font = Theme.Body,
        ForeColor = Theme.TextPrimary,
        Text = text,
    };

    private Panel captionBar;
    private Label titleLabel;
    private FlatButton cancelButton;
    private FlatButton saveButton;
    private Panel host;
    private Label sectionAlerts;
    private NumberField dailyQuotaNumeric;
    private Label dailyQuotaLabel;
    private NumberField monthlyQuotaNumeric;
    private Label monthlyQuotaLabel;
    private Label sectionBehaviour;
    private NumberField intervalNumeric;
    private Label intervalLabel;
    private NumberField windowNumeric;
    private Label windowLabel;
    private Label sectionHistory;
    private NumberField retentionNumeric;
    private Label retentionLabel;
    private CheckRow notifyCheck;
    private CheckRow trayCheck;
    private CheckRow startupCheck;
}