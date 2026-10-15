using System.Drawing;
using System.Windows.Forms;
using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;
using NetMeter.Core.Settings;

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
        this.notifyCheck = new CheckBox();
        this.trayCheck = new CheckBox();
        this.startupCheck = new CheckBox();
        this.retentionNumeric = new NumericUpDown();
        this.retentionLabel = new Label();
        this.windowNumeric = new NumericUpDown();
        this.windowLabel = new Label();
        this.monthlyQuotaNumeric = new NumericUpDown();
        this.monthlyQuotaLabel = new Label();
        this.dailyQuotaNumeric = new NumericUpDown();
        this.dailyQuotaLabel = new Label();
        this.intervalNumeric = new NumericUpDown();
        this.intervalLabel = new Label();
        this.sectionAlerts = new Label();
        this.sectionBehaviour = new Label();
        this.sectionHistory = new Label();
        this.footer = new Panel();
        this.captionBar.SuspendLayout();
        this.host.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)(this.retentionNumeric)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.windowNumeric)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.monthlyQuotaNumeric)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.dailyQuotaNumeric)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.intervalNumeric)).BeginInit();
        this.SuspendLayout();
        //
        // captionBar
        //
        this.captionBar.BackColor = Theme.Background;
        this.captionBar.Controls.Add(this.titleLabel);
        this.captionBar.Controls.Add(this.cancelButton);
        this.captionBar.Controls.Add(this.saveButton);
        this.captionBar.Dock = DockStyle.Top;
        this.captionBar.Location = new Point(Theme.Px(0), Theme.Px(0));
        this.captionBar.Name = "captionBar";
        this.captionBar.Size = new Size(Theme.Px(440), Theme.Px(44));
        this.captionBar.TabIndex = 0;
        //
        // titleLabel
        //
        this.titleLabel.AutoSize = true;
        this.titleLabel.BackColor = Theme.Background;
        this.titleLabel.Font = Theme.Caption;
        this.titleLabel.ForeColor = Theme.TextPrimary;
        this.titleLabel.Location = new Point(Theme.Px(16), Theme.Px(14));
        this.titleLabel.Name = "titleLabel";
        this.titleLabel.Size = new Size(Theme.Px(60), Theme.Px(15));
        this.titleLabel.TabIndex = 0;
        this.titleLabel.Text = "Settings";
        //
        // saveButton
        //
        this.saveButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.saveButton.BackColor = Theme.Background;
        this.saveButton.Font = Theme.Small;
        this.saveButton.ForeColor = Theme.Background;
        this.saveButton.IsPrimary = true;
        this.saveButton.Location = new Point(Theme.Px(288), Theme.Px(9));
        this.saveButton.Name = "saveButton";
        this.saveButton.Size = new Size(Theme.Px(72), Theme.Px(26));
        this.saveButton.TabIndex = 3;
        this.saveButton.Text = "Save";
        this.saveButton.Click += new EventHandler(this.OnSaveClick);
        //
        // cancelButton
        //
        this.cancelButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.cancelButton.BackColor = Theme.Background;
        this.cancelButton.Font = Theme.Small;
        this.cancelButton.ForeColor = Theme.TextSecondary;
        this.cancelButton.Location = new Point(Theme.Px(362), Theme.Px(9));
        this.cancelButton.Name = "cancelButton";
        this.cancelButton.Size = new Size(Theme.Px(72), Theme.Px(26));
        this.cancelButton.TabIndex = 4;
        this.cancelButton.Text = "Cancel";
        this.cancelButton.Click += new EventHandler(this.OnCancelClick);
        //
        // host
        //
        this.host.AutoScroll = true;
        this.host.BackColor = Theme.Background;
        this.host.Controls.Add(this.notifyCheck);
        this.host.Controls.Add(this.trayCheck);
        this.host.Controls.Add(this.startupCheck);
        this.host.Controls.Add(this.retentionNumeric);
        this.host.Controls.Add(this.retentionLabel);
        this.host.Controls.Add(this.windowNumeric);
        this.host.Controls.Add(this.windowLabel);
        this.host.Controls.Add(this.monthlyQuotaNumeric);
        this.host.Controls.Add(this.monthlyQuotaLabel);
        this.host.Controls.Add(this.dailyQuotaNumeric);
        this.host.Controls.Add(this.dailyQuotaLabel);
        this.host.Controls.Add(this.intervalNumeric);
        this.host.Controls.Add(this.intervalLabel);
        this.host.Controls.Add(this.sectionAlerts);
        this.host.Controls.Add(this.sectionBehaviour);
        this.host.Controls.Add(this.sectionHistory);
        this.host.Dock = DockStyle.Fill;
        this.host.Location = new Point(Theme.Px(0), Theme.Px(44));
        this.host.Name = "host";
        this.host.Size = new Size(Theme.Px(440), Theme.Px(344));
        this.host.TabIndex = 1;
        //
        // sectionAlerts
        //
        this.sectionAlerts.AutoSize = true;
        this.sectionAlerts.BackColor = Theme.Background;
        this.sectionAlerts.Font = Theme.StatLabel;
        this.sectionAlerts.ForeColor = Theme.Download;
        this.sectionAlerts.Location = new Point(Theme.Px(16), Theme.Px(12));
        this.sectionAlerts.Name = "sectionAlerts";
        this.sectionAlerts.Size = new Size(Theme.Px(120), Theme.Px(15));
        this.sectionAlerts.TabIndex = 0;
        this.sectionAlerts.Text = "DOWNLOAD LIMITS";
        //
        // dailyQuotaLabel
        //
        this.dailyQuotaLabel.AutoSize = true;
        this.dailyQuotaLabel.BackColor = Theme.Background;
        this.dailyQuotaLabel.Font = Theme.Body;
        this.dailyQuotaLabel.ForeColor = Theme.TextPrimary;
        this.dailyQuotaLabel.Location = new Point(Theme.Px(16), Theme.Px(40));
        this.dailyQuotaLabel.Name = "dailyQuotaLabel";
        this.dailyQuotaLabel.Size = new Size(Theme.Px(160), Theme.Px(15));
        this.dailyQuotaLabel.TabIndex = 1;
        this.dailyQuotaLabel.Text = "Daily limit (MB, 0 = off)";
        //
        // dailyQuotaNumeric
        //
        this.dailyQuotaNumeric.BackColor = Theme.Surface;
        this.dailyQuotaNumeric.BorderStyle = BorderStyle.FixedSingle;
        this.dailyQuotaNumeric.Font = Theme.Body;
        this.dailyQuotaNumeric.ForeColor = Theme.TextPrimary;
        this.dailyQuotaNumeric.Increment = new decimal(new int[] { 100, 0, 0, 0 });
        this.dailyQuotaNumeric.Location = new Point(Theme.Px(300), Theme.Px(37));
        this.dailyQuotaNumeric.Maximum = new decimal(new int[] { 1024000, 0, 0, 0 });
        this.dailyQuotaNumeric.Name = "dailyQuotaNumeric";
        this.dailyQuotaNumeric.Size = new Size(Theme.Px(90), Theme.Px(22));
        this.dailyQuotaNumeric.TabIndex = 2;
        //
        // monthlyQuotaLabel
        //
        this.monthlyQuotaLabel.AutoSize = true;
        this.monthlyQuotaLabel.BackColor = Theme.Background;
        this.monthlyQuotaLabel.Font = Theme.Body;
        this.monthlyQuotaLabel.ForeColor = Theme.TextPrimary;
        this.monthlyQuotaLabel.Location = new Point(Theme.Px(16), Theme.Px(70));
        this.monthlyQuotaLabel.Name = "monthlyQuotaLabel";
        this.monthlyQuotaLabel.Size = new Size(Theme.Px(160), Theme.Px(15));
        this.monthlyQuotaLabel.TabIndex = 3;
        this.monthlyQuotaLabel.Text = "Monthly limit (MB, 0 = off)";
        //
        // monthlyQuotaNumeric
        //
        this.monthlyQuotaNumeric.BackColor = Theme.Surface;
        this.monthlyQuotaNumeric.BorderStyle = BorderStyle.FixedSingle;
        this.monthlyQuotaNumeric.Font = Theme.Body;
        this.monthlyQuotaNumeric.ForeColor = Theme.TextPrimary;
        this.monthlyQuotaNumeric.Increment = new decimal(new int[] { 500, 0, 0, 0 });
        this.monthlyQuotaNumeric.Location = new Point(Theme.Px(300), Theme.Px(67));
        this.monthlyQuotaNumeric.Maximum = new decimal(new int[] { 1024000, 0, 0, 0 });
        this.monthlyQuotaNumeric.Name = "monthlyQuotaNumeric";
        this.monthlyQuotaNumeric.Size = new Size(Theme.Px(90), Theme.Px(22));
        this.monthlyQuotaNumeric.TabIndex = 4;
        //
        // sectionBehaviour
        //
        this.sectionBehaviour.AutoSize = true;
        this.sectionBehaviour.BackColor = Theme.Background;
        this.sectionBehaviour.Font = Theme.StatLabel;
        this.sectionBehaviour.ForeColor = Theme.Download;
        this.sectionBehaviour.Location = new Point(Theme.Px(16), Theme.Px(104));
        this.sectionBehaviour.Name = "sectionBehaviour";
        this.sectionBehaviour.Size = new Size(Theme.Px(100), Theme.Px(15));
        this.sectionBehaviour.TabIndex = 5;
        this.sectionBehaviour.Text = "SAMPLING";
        //
        // intervalLabel
        //
        this.intervalLabel.AutoSize = true;
        this.intervalLabel.BackColor = Theme.Background;
        this.intervalLabel.Font = Theme.Body;
        this.intervalLabel.ForeColor = Theme.TextPrimary;
        this.intervalLabel.Location = new Point(Theme.Px(16), Theme.Px(132));
        this.intervalLabel.Name = "intervalLabel";
        this.intervalLabel.Size = new Size(Theme.Px(160), Theme.Px(15));
        this.intervalLabel.TabIndex = 6;
        this.intervalLabel.Text = "Sample every (ms)";
        //
        // intervalNumeric
        //
        this.intervalNumeric.BackColor = Theme.Surface;
        this.intervalNumeric.BorderStyle = BorderStyle.FixedSingle;
        this.intervalNumeric.Font = Theme.Body;
        this.intervalNumeric.ForeColor = Theme.TextPrimary;
        this.intervalNumeric.Increment = new decimal(new int[] { 100, 0, 0, 0 });
        this.intervalNumeric.Location = new Point(Theme.Px(300), Theme.Px(129));
        this.intervalNumeric.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
        this.intervalNumeric.Minimum = new decimal(new int[] { 250, 0, 0, 0 });
        this.intervalNumeric.Name = "intervalNumeric";
        this.intervalNumeric.Size = new Size(Theme.Px(90), Theme.Px(22));
        this.intervalNumeric.TabIndex = 7;
        this.intervalNumeric.Value = new decimal(new int[] { 1000, 0, 0, 0 });
        //
        // windowLabel
        //
        this.windowLabel.AutoSize = true;
        this.windowLabel.BackColor = Theme.Background;
        this.windowLabel.Font = Theme.Body;
        this.windowLabel.ForeColor = Theme.TextPrimary;
        this.windowLabel.Location = new Point(Theme.Px(16), Theme.Px(162));
        this.windowLabel.Name = "windowLabel";
        this.windowLabel.Size = new Size(Theme.Px(160), Theme.Px(15));
        this.windowLabel.TabIndex = 8;
        this.windowLabel.Text = "Graph window (seconds)";
        //
        // windowNumeric
        //
        this.windowNumeric.BackColor = Theme.Surface;
        this.windowNumeric.BorderStyle = BorderStyle.FixedSingle;
        this.windowNumeric.Font = Theme.Body;
        this.windowNumeric.ForeColor = Theme.TextPrimary;
        this.windowNumeric.Increment = new decimal(new int[] { 15, 0, 0, 0 });
        this.windowNumeric.Location = new Point(Theme.Px(300), Theme.Px(159));
        this.windowNumeric.Maximum = new decimal(new int[] { 600, 0, 0, 0 });
        this.windowNumeric.Minimum = new decimal(new int[] { 15, 0, 0, 0 });
        this.windowNumeric.Name = "windowNumeric";
        this.windowNumeric.Size = new Size(Theme.Px(90), Theme.Px(22));
        this.windowNumeric.TabIndex = 9;
        this.windowNumeric.Value = new decimal(new int[] { 120, 0, 0, 0 });
        //
        // sectionHistory
        //
        this.sectionHistory.AutoSize = true;
        this.sectionHistory.BackColor = Theme.Background;
        this.sectionHistory.Font = Theme.StatLabel;
        this.sectionHistory.ForeColor = Theme.Download;
        this.sectionHistory.Location = new Point(Theme.Px(16), Theme.Px(194));
        this.sectionHistory.Name = "sectionHistory";
        this.sectionHistory.Size = new Size(Theme.Px(140), Theme.Px(15));
        this.sectionHistory.TabIndex = 10;
        this.sectionHistory.Text = "HISTORY AND STARTUP";
        //
        // retentionLabel
        //
        this.retentionLabel.AutoSize = true;
        this.retentionLabel.BackColor = Theme.Background;
        this.retentionLabel.Font = Theme.Body;
        this.retentionLabel.ForeColor = Theme.TextPrimary;
        this.retentionLabel.Location = new Point(Theme.Px(16), Theme.Px(222));
        this.retentionLabel.Name = "retentionLabel";
        this.retentionLabel.Size = new Size(Theme.Px(160), Theme.Px(15));
        this.retentionLabel.TabIndex = 11;
        this.retentionLabel.Text = "Keep history (days)";
        //
        // retentionNumeric
        //
        this.retentionNumeric.BackColor = Theme.Surface;
        this.retentionNumeric.BorderStyle = BorderStyle.FixedSingle;
        this.retentionNumeric.Font = Theme.Body;
        this.retentionNumeric.ForeColor = Theme.TextPrimary;
        this.retentionNumeric.Increment = new decimal(new int[] { 30, 0, 0, 0 });
        this.retentionNumeric.Location = new Point(Theme.Px(300), Theme.Px(219));
        this.retentionNumeric.Maximum = new decimal(new int[] { 3650, 0, 0, 0 });
        this.retentionNumeric.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        this.retentionNumeric.Name = "retentionNumeric";
        this.retentionNumeric.Size = new Size(Theme.Px(90), Theme.Px(22));
        this.retentionNumeric.TabIndex = 12;
        this.retentionNumeric.Value = new decimal(new int[] { 90, 0, 0, 0 });
        //
        // notifyCheck
        //
        this.notifyCheck.AutoSize = true;
        this.notifyCheck.FlatAppearance.BorderColor = Theme.Border;
        this.notifyCheck.FlatStyle = FlatStyle.Flat;
        this.notifyCheck.Font = Theme.Body;
        this.notifyCheck.ForeColor = Theme.TextPrimary;
        this.notifyCheck.Location = new Point(Theme.Px(16), Theme.Px(252));
        this.notifyCheck.Name = "notifyCheck";
        this.notifyCheck.Size = new Size(Theme.Px(220), Theme.Px(21));
        this.notifyCheck.TabIndex = 13;
        this.notifyCheck.Text = "Notify when a limit is passed";
        //
        // trayCheck
        //
        this.trayCheck.AutoSize = true;
        this.trayCheck.FlatAppearance.BorderColor = Theme.Border;
        this.trayCheck.FlatStyle = FlatStyle.Flat;
        this.trayCheck.Font = Theme.Body;
        this.trayCheck.ForeColor = Theme.TextPrimary;
        this.trayCheck.Location = new Point(Theme.Px(16), Theme.Px(282));
        this.trayCheck.Name = "trayCheck";
        this.trayCheck.Size = new Size(Theme.Px(220), Theme.Px(21));
        this.trayCheck.TabIndex = 14;
        this.trayCheck.Text = "Close button hides to the tray";
        //
        // startupCheck
        //
        this.startupCheck.AutoSize = true;
        this.startupCheck.Checked = false;
        this.startupCheck.FlatAppearance.BorderColor = Theme.Border;
        this.startupCheck.FlatStyle = FlatStyle.Flat;
        this.startupCheck.Font = Theme.Body;
        this.startupCheck.ForeColor = Theme.TextPrimary;
        this.startupCheck.Location = new Point(Theme.Px(16), Theme.Px(312));
        this.startupCheck.Name = "startupCheck";
        this.startupCheck.Size = new Size(Theme.Px(220), Theme.Px(21));
        this.startupCheck.TabIndex = 15;
        this.startupCheck.Text = "Start when Windows starts";
        //
        // footer
        //
        this.footer.BackColor = Theme.Background;
        this.footer.Dock = DockStyle.Bottom;
        this.footer.Location = new Point(Theme.Px(0), Theme.Px(388));
        this.footer.Name = "footer";
        this.footer.Size = new Size(Theme.Px(440), Theme.Px(14));
        this.footer.TabIndex = 2;
        //
        // SettingsForm
        //
        // Scaling is handled by Theme.Px, as in MainForm. Leaving AutoScaleMode.Dpi on
        // as well would apply the DPI factor to these sizes a second time.
        this.AutoScaleMode = AutoScaleMode.None;
        this.BackColor = Theme.Background;
        this.ClientSize = new Size(Theme.Px(440), Theme.Px(402));
        this.Font = Theme.Body;
        this.ForeColor = Theme.TextPrimary;
        this.FormBorderStyle = FormBorderStyle.None;
        this.MinimumSize = new Size(Theme.Px(360), Theme.Px(380));
        this.Name = "SettingsForm";
        this.Padding = new Padding(1);
        this.ShowInTaskbar = false;
        this.StartPosition = FormStartPosition.CenterParent;
        this.Text = "Net Meter Settings";
        this.AcceptButton = this.saveButton;
        this.CancelButton = this.cancelButton;

        // Added in reverse dock order, matching MainForm.
        this.Controls.Add(this.captionBar);
        this.Controls.Add(this.footer);
        this.Controls.Add(this.host);

        ((System.ComponentModel.ISupportInitialize)(this.retentionNumeric)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.windowNumeric)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.monthlyQuotaNumeric)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.dailyQuotaNumeric)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.intervalNumeric)).EndInit();
        this.host.ResumeLayout(false);
        this.host.PerformLayout();
        this.captionBar.ResumeLayout(false);
        this.captionBar.PerformLayout();
        this.ResumeLayout(false);
    }

    #endregion

    private Panel captionBar;
    private Label titleLabel;
    private FlatButton saveButton;
    private FlatButton cancelButton;
    private Panel host;
    private Panel footer;
    private Label sectionAlerts;
    private Label dailyQuotaLabel;
    private NumericUpDown dailyQuotaNumeric;
    private Label monthlyQuotaLabel;
    private NumericUpDown monthlyQuotaNumeric;
    private Label sectionBehaviour;
    private Label intervalLabel;
    private NumericUpDown intervalNumeric;
    private Label windowLabel;
    private NumericUpDown windowNumeric;
    private Label sectionHistory;
    private Label retentionLabel;
    private NumericUpDown retentionNumeric;
    private CheckBox notifyCheck;
    private CheckBox trayCheck;
    private CheckBox startupCheck;
}
