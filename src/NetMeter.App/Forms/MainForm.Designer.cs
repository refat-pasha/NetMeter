using System.Drawing;
using System.Windows.Forms;
using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Forms;

public partial class MainForm : Form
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
        this.headerBar = new Panel();
        this.appTitle = new Label();
        this.appSubtitle = new Label();
        this.historyButton = new FlatButton();
        this.settingsButton = new FlatButton();
        this.minimizeButton = new FlatButton();
        this.closeButton = new FlatButton();
        this.connectionHost = new Panel();
        this.interfacePicker = new InterfacePickerControl();
        this.dialHost = new Panel();
        this.dialTable = new TableLayoutPanel();
        this.downloadDial = new SpeedDialControl();
        this.uploadDial = new SpeedDialControl();
        this.reportHost = new Panel();
        this.statDownloaded = new StatBlock();
        this.statUploaded = new StatBlock();
        this.statPeak = new StatBlock();
        this.graphHost = new Panel();
        this.graphCaption = new Label();
        this.graphScaleLabel = new Label();
        this.legendDownload = new Label();
        this.legendUpload = new Label();
        this.trafficGraph = new TrafficGraphControl();
        this.statusStrip = new Panel();
        this.statusDot = new Panel();
        this.statusLabel = new Label();
        this.updatedLabel = new Label();
        this.sampleButton = new FlatButton();
        this.compactHost = new Panel();
        this.compactMeter = new CompactMeterControl();
        this.headerBar.SuspendLayout();
        this.connectionHost.SuspendLayout();
        this.dialHost.SuspendLayout();
        this.reportHost.SuspendLayout();
        this.graphHost.SuspendLayout();
        this.statusStrip.SuspendLayout();
        this.SuspendLayout();
        //
        // headerBar
        //
        this.headerBar.BackColor = Theme.Background;
        this.headerBar.Controls.Add(this.appTitle);
        this.headerBar.Controls.Add(this.appSubtitle);
        this.headerBar.Controls.Add(this.historyButton);
        this.headerBar.Controls.Add(this.settingsButton);
        this.headerBar.Controls.Add(this.minimizeButton);
        this.headerBar.Controls.Add(this.closeButton);
        this.headerBar.Dock = DockStyle.Top;
        this.headerBar.Location = new Point(Theme.Px(0), Theme.Px(0));
        this.headerBar.Name = "headerBar";
        this.headerBar.Size = new Size(Theme.Px(460), Theme.Px(52));
        this.headerBar.TabIndex = 0;
        //
        // appTitle
        //
        this.appTitle.AutoSize = true;
        this.appTitle.BackColor = Theme.Background;
        this.appTitle.Font = Theme.Caption;
        this.appTitle.ForeColor = Theme.TextPrimary;
        this.appTitle.Location = new Point(Theme.Px(16), Theme.Px(13));
        this.appTitle.Name = "appTitle";
        this.appTitle.Size = new Size(Theme.Px(80), Theme.Px(15));
        this.appTitle.TabIndex = 0;
        this.appTitle.Text = "Net Meter";
        //
        // appSubtitle
        //
        this.appSubtitle.AutoSize = true;
        this.appSubtitle.BackColor = Theme.Background;
        this.appSubtitle.Font = Theme.Tiny;
        this.appSubtitle.ForeColor = Theme.TextDisabled;
        this.appSubtitle.Location = new Point(Theme.Px(16), Theme.Px(30));
        this.appSubtitle.Name = "appSubtitle";
        this.appSubtitle.Size = new Size(Theme.Px(140), Theme.Px(13));
        this.appSubtitle.TabIndex = 1;
        this.appSubtitle.Text = "Live bandwidth monitor";
        //
        // historyButton
        //
        this.historyButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.historyButton.BackColor = Theme.Background;
        this.historyButton.Font = Theme.Small;
        this.historyButton.ForeColor = Theme.TextSecondary;
        this.historyButton.Location = new Point(Theme.Px(328), Theme.Px(14));
        this.historyButton.Name = "historyButton";
        this.historyButton.Size = new Size(Theme.Px(28), Theme.Px(24));
        this.historyButton.TabIndex = 2;
        this.historyButton.Text = "▤";
        this.historyButton.Click += new EventHandler(this.OnHistoryClick);
        //
        // settingsButton
        //
        this.settingsButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.settingsButton.BackColor = Theme.Background;
        this.settingsButton.Font = Theme.Small;
        this.settingsButton.ForeColor = Theme.TextSecondary;
        this.settingsButton.Location = new Point(Theme.Px(358), Theme.Px(14));
        this.settingsButton.Name = "settingsButton";
        this.settingsButton.Size = new Size(Theme.Px(28), Theme.Px(24));
        this.settingsButton.TabIndex = 3;
        this.settingsButton.Text = "⚙";
        this.settingsButton.Click += new EventHandler(this.OnSettingsClick);
        //
        // minimizeButton
        //
        this.minimizeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.minimizeButton.BackColor = Theme.Background;
        this.minimizeButton.Font = Theme.Small;
        this.minimizeButton.ForeColor = Theme.TextSecondary;
        this.minimizeButton.Location = new Point(Theme.Px(388), Theme.Px(14));
        this.minimizeButton.Name = "minimizeButton";
        this.minimizeButton.Size = new Size(Theme.Px(28), Theme.Px(24));
        this.minimizeButton.TabIndex = 4;
        this.minimizeButton.Text = "—";
        this.minimizeButton.Click += new EventHandler(this.OnMinimizeClick);
        //
        // closeButton
        //
        this.closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.closeButton.BackColor = Theme.Background;
        this.closeButton.Font = Theme.Small;
        this.closeButton.ForeColor = Theme.TextSecondary;
        this.closeButton.Location = new Point(Theme.Px(418), Theme.Px(14));
        this.closeButton.Name = "closeButton";
        this.closeButton.Size = new Size(Theme.Px(28), Theme.Px(24));
        this.closeButton.TabIndex = 5;
        this.closeButton.Text = "✕";
        this.closeButton.Click += new EventHandler(this.OnCloseButtonClick);
        //
        // connectionHost
        //
        this.connectionHost.BackColor = Theme.Background;
        this.connectionHost.Controls.Add(this.interfacePicker);

        // A little breathing room around the connection card.
        this.connectionHost.Dock = DockStyle.Top;
        this.connectionHost.Name = "connectionHost";
        this.connectionHost.Padding = new Padding(Theme.Px(14), Theme.Px(4), Theme.Px(14), Theme.Px(2));
        this.connectionHost.Size = new Size(Theme.Px(460), Theme.Px(62));
        this.connectionHost.TabIndex = 1;
        //
        // interfacePicker
        //
        this.interfacePicker.Dock = DockStyle.Top;
        this.interfacePicker.Name = "interfacePicker";
        this.interfacePicker.TabIndex = 0;
        this.interfacePicker.SelectionChanged += new EventHandler<string>(this.OnInterfaceSelected);
        //
        // dialTable
        //
        this.dialTable.BackColor = Theme.Background;
        this.dialTable.ColumnCount = 2;
        this.dialTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        this.dialTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        this.dialTable.Dock = DockStyle.Fill;
        this.dialTable.Name = "dialTable";
        this.dialTable.RowCount = 1;
        this.dialTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        this.dialTable.Padding = new Padding(0);
        this.dialTable.TabIndex = 2;
        //
        // dialHost
        //
        this.dialHost.BackColor = Theme.Background;
        this.dialHost.Controls.Add(this.dialTable);

        // A fixed-height band, sized to the dial plus its optional link-speed line. The band is
        // not flexible: letting it stretch is what left a dead gap under the gauges.
        this.dialHost.Dock = DockStyle.Top;
        this.dialHost.Name = "dialHost";
        this.dialHost.Padding = new Padding(Theme.Px(6), Theme.Px(6), Theme.Px(6), Theme.Px(0));
        this.dialHost.Size = new Size(Theme.Px(460), Theme.Px(210));
        this.dialHost.TabIndex = 2;
        this.dialTable.Controls.Add(this.downloadDial, 0, 0);
        this.dialTable.Controls.Add(this.uploadDial, 1, 0);
        //
        // downloadDial
        //
        this.downloadDial.Caption = "Download";
        this.downloadDial.Direction = NetMeter.App.Infrastructure.TrafficDirection.Download;
        this.downloadDial.Dock = DockStyle.Fill;
        this.downloadDial.Name = "downloadDial";
        this.downloadDial.Size = new Size(Theme.Px(220), Theme.Px(220));
        this.downloadDial.TabIndex = 0;
        //
        // uploadDial
        //
        this.uploadDial.Caption = "Upload";
        this.uploadDial.Direction = NetMeter.App.Infrastructure.TrafficDirection.Upload;
        this.uploadDial.Dock = DockStyle.Fill;
        this.uploadDial.Name = "uploadDial";
        this.uploadDial.Size = new Size(Theme.Px(220), Theme.Px(220));
        this.uploadDial.TabIndex = 1;
        //
        // reportHost
        //
        this.reportHost.BackColor = Theme.Background;
        this.reportHost.Controls.Add(this.statDownloaded);
        this.reportHost.Controls.Add(this.statUploaded);
        this.reportHost.Controls.Add(this.statPeak);
        this.reportHost.Dock = DockStyle.Top;
        this.reportHost.Name = "reportHost";
        this.reportHost.Padding = new Padding(Theme.Px(14), Theme.Px(8), Theme.Px(14), Theme.Px(4));
        this.reportHost.Size = new Size(Theme.Px(460), Theme.Px(88));
        this.reportHost.TabIndex = 3;
        //
        // statDownloaded
        //
        this.statDownloaded.Accent = Theme.Download;
        this.statDownloaded.Caption = "Downloaded";
        this.statDownloaded.Location = new Point(Theme.Px(14), Theme.Px(9));
        this.statDownloaded.Name = "statDownloaded";
        this.statDownloaded.Size = new Size(Theme.Px(138), Theme.Px(70));
        this.statDownloaded.TabIndex = 0;
        //
        // statUploaded
        //
        this.statUploaded.Accent = Theme.Upload;
        this.statUploaded.Caption = "Uploaded";
        this.statUploaded.Location = new Point(Theme.Px(160), Theme.Px(9));
        this.statUploaded.Name = "statUploaded";
        this.statUploaded.Size = new Size(Theme.Px(138), Theme.Px(70));
        this.statUploaded.TabIndex = 1;
        //
        // statPeak
        //
        this.statPeak.Accent = Theme.Quota;
        this.statPeak.Caption = "Peak today";
        this.statPeak.Location = new Point(Theme.Px(306), Theme.Px(9));
        this.statPeak.Name = "statPeak";
        this.statPeak.Size = new Size(Theme.Px(138), Theme.Px(70));
        this.statPeak.TabIndex = 2;
        //
        // graphHost
        //
        this.graphHost.BackColor = Theme.Background;
        this.graphHost.Controls.Add(this.legendDownload);
        this.graphHost.Controls.Add(this.legendUpload);
        this.graphHost.Controls.Add(this.graphCaption);
        this.graphHost.Controls.Add(this.graphScaleLabel);
        this.graphHost.Controls.Add(this.trafficGraph);
        // The graph is the only region that uses extra height well, so it takes every spare
        // pixel rather than leaving a dead gap beneath the dials.
        this.graphHost.Dock = DockStyle.Fill;
        this.graphHost.Name = "graphHost";
        this.graphHost.Padding = new Padding(Theme.Px(14), Theme.Px(4), Theme.Px(14), Theme.Px(6));
        this.graphHost.Size = new Size(Theme.Px(460), Theme.Px(148));
        this.graphHost.TabIndex = 4;
        //
        // graphCaption
        //
        this.graphCaption.AutoSize = true;
        this.graphCaption.BackColor = Theme.Background;
        this.graphCaption.Dock = DockStyle.Top;
        this.graphCaption.Font = Theme.StatLabel;
        this.graphCaption.ForeColor = Theme.TextSecondary;
        this.graphCaption.Location = new Point(Theme.Px(14), Theme.Px(4));
        this.graphCaption.Name = "graphCaption";
        this.graphCaption.Padding = new Padding(Theme.Px(0), Theme.Px(2), Theme.Px(0), Theme.Px(3));
        this.graphCaption.Size = new Size(Theme.Px(120), Theme.Px(18));
        this.graphCaption.TabIndex = 0;
        this.graphCaption.Text = "Live traffic";
        //
        // graphScaleLabel
        //
        this.graphScaleLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.graphScaleLabel.AutoSize = true;
        this.graphScaleLabel.BackColor = Theme.Background;
        this.graphScaleLabel.Font = Theme.StatLabel;
        this.graphScaleLabel.ForeColor = Theme.TextDisabled;
        this.graphScaleLabel.Location = new Point(Theme.Px(292), Theme.Px(6));
        this.graphScaleLabel.Name = "graphScaleLabel";
        this.graphScaleLabel.Padding = new Padding(Theme.Px(0), Theme.Px(2), Theme.Px(0), Theme.Px(3));
        this.graphScaleLabel.Size = new Size(Theme.Px(154), Theme.Px(16));
        this.graphScaleLabel.TabIndex = 1;
        this.graphScaleLabel.Text = "peak 0 B/s";
        //
        // trafficGraph
        //
        this.trafficGraph.Dock = DockStyle.Fill;
        this.trafficGraph.Location = new Point(Theme.Px(14), Theme.Px(22));
        this.trafficGraph.Name = "trafficGraph";
        this.trafficGraph.TabIndex = 2;
        //
        // legendDownload
        //
        this.legendDownload.AutoSize = true;
        this.legendDownload.BackColor = Theme.Background;
        this.legendDownload.Font = Theme.StatLabel;
        this.legendDownload.ForeColor = Theme.Download;
        this.legendDownload.Location = new Point(Theme.Px(112), Theme.Px(6));
        this.legendDownload.Name = "legendDownload";
        this.legendDownload.Size = new Size(Theme.Px(72), Theme.Px(16));
        this.legendDownload.TabIndex = 3;
        this.legendDownload.Text = "■ Download";
        //
        // legendUpload
        //
        this.legendUpload.AutoSize = true;
        this.legendUpload.BackColor = Theme.Background;
        this.legendUpload.Font = Theme.StatLabel;
        this.legendUpload.ForeColor = Theme.Upload;
        this.legendUpload.Location = new Point(Theme.Px(196), Theme.Px(6));
        this.legendUpload.Name = "legendUpload";
        this.legendUpload.Size = new Size(Theme.Px(64), Theme.Px(16));
        this.legendUpload.TabIndex = 4;
        this.legendUpload.Text = "■ Upload";
        //
        // statusStrip
        //
        this.statusStrip.BackColor = Theme.Background;
        this.statusStrip.Controls.Add(this.statusDot);
        this.statusStrip.Controls.Add(this.statusLabel);
        this.statusStrip.Controls.Add(this.updatedLabel);
        this.statusStrip.Controls.Add(this.sampleButton);
        this.statusStrip.Dock = DockStyle.Bottom;
        this.statusStrip.Location = new Point(Theme.Px(0), Theme.Px(0));
        this.statusStrip.Name = "statusStrip";
        this.statusStrip.Size = new Size(Theme.Px(460), Theme.Px(40));
        this.statusStrip.TabIndex = 5;
        this.statusStrip.Paint += new PaintEventHandler(this.OnStatusStripPaint);
        //
        // statusDot
        //
        this.statusDot.Location = new Point(Theme.Px(18), Theme.Px(16));
        this.statusDot.Name = "statusDot";
        this.statusDot.Size = new Size(Theme.Px(8), Theme.Px(8));
        this.statusDot.TabIndex = 0;
        //
        // statusLabel
        //
        this.statusLabel.AutoSize = true;
        this.statusLabel.BackColor = Theme.Background;
        this.statusLabel.Font = Theme.Small;
        this.statusLabel.ForeColor = Theme.TextPrimary;
        this.statusLabel.Location = new Point(Theme.Px(33), Theme.Px(10));
        this.statusLabel.Name = "statusLabel";
        this.statusLabel.Size = new Size(Theme.Px(60), Theme.Px(13));
        this.statusLabel.TabIndex = 1;
        this.statusLabel.Text = "Watching";
        //
        // updatedLabel
        //
        this.updatedLabel.AutoSize = true;
        this.updatedLabel.BackColor = Theme.Background;
        this.updatedLabel.Font = Theme.Tiny;
        this.updatedLabel.ForeColor = Theme.TextDisabled;
        this.updatedLabel.Location = new Point(Theme.Px(33), Theme.Px(24));
        this.updatedLabel.Name = "updatedLabel";
        this.updatedLabel.Size = new Size(Theme.Px(140), Theme.Px(13));
        this.updatedLabel.TabIndex = 2;
        this.updatedLabel.Text = "Waiting for first sample";
        //
        // sampleButton
        //
        this.sampleButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.sampleButton.BackColor = Theme.Background;
        this.sampleButton.Font = Theme.Small;
        this.sampleButton.ForeColor = Theme.TextSecondary;
        this.sampleButton.Location = new Point(Theme.Px(332), Theme.Px(7));
        this.sampleButton.Name = "sampleButton";
        this.sampleButton.Size = new Size(Theme.Px(112), Theme.Px(26));
        this.sampleButton.TabIndex = 3;
        this.sampleButton.Text = "Sample now";
        this.sampleButton.Click += new EventHandler(this.OnSampleClick);
        //
        // compactHost
        //
        this.compactHost.BackColor = Theme.Background;
        this.compactHost.Controls.Add(this.compactMeter);

        // Hidden until the user minimises. It fills the window, so showing it and hiding
        // every other band is all that compact mode takes.
        this.compactHost.Dock = DockStyle.Fill;
        this.compactHost.Location = new Point(Theme.Px(0), Theme.Px(0));
        this.compactHost.Name = "compactHost";
        this.compactHost.Size = new Size(Theme.Px(132), Theme.Px(28));
        this.compactHost.TabIndex = 6;
        this.compactHost.Visible = false;
        //
        // compactMeter
        //
        this.compactMeter.Dock = DockStyle.Fill;
        this.compactMeter.Location = new Point(Theme.Px(0), Theme.Px(0));
        this.compactMeter.Name = "compactMeter";
        this.compactMeter.Size = new Size(Theme.Px(132), Theme.Px(28));
        this.compactMeter.TabIndex = 0;
        //
        // MainForm
        //
        // Auto-scaling is deliberately off: every pixel in this form is already expressed
        // in design space and converted by Theme.Px. Leaving WinForms' own scaling on as
        // well would apply the DPI factor twice to the docked panels.
        this.AutoScaleMode = AutoScaleMode.None;
        this.BackColor = Theme.Background;

        // Height is the sum of the fixed bands (header 52 + connection 62 + dials 232 +
        // stats 72 + status 40) plus a starting graph of 148. Anything taller is absorbed
        // by the graph, which is the one region that genuinely reads better with more room.
        this.ClientSize = new Size(Theme.Px(460), Theme.Px(584));
        this.Font = Theme.Body;
        this.ForeColor = Theme.TextPrimary;
        this.FormBorderStyle = FormBorderStyle.None;
        this.MinimumSize = new Size(Theme.Px(400), Theme.Px(584));
        this.Name = "MainForm";
        this.Padding = new Padding(1);
        // Hidden from the taskbar: this is a tray app, and a taskbar button that duplicates the
        // notification-area icon is the wrong shape for it. The tray icon remains the way
        // in, and the compact readout stays on screen on its own.
        this.ShowInTaskbar = false;
        this.StartPosition = FormStartPosition.CenterScreen;
        this.Text = "Net Meter";

        // WinForms lays docked controls out back to front: the control added LAST is
        // positioned FIRST and claims its edge. This list is therefore the exact reverse of
        // the reading order. Processing proceeds header -> connection -> dials -> stats ->
        // status strip, and the graph takes whatever is left, so the window composes as:
        //
        //   header / connection card / dials / stats / graph / status strip
        //
        // The compact host is added first so it is laid out last: it only takes effect when
        // every other band is hidden, and then it should claim the whole window.
        this.Controls.Add(this.graphHost);
        this.Controls.Add(this.statusStrip);
        this.Controls.Add(this.reportHost);
        this.Controls.Add(this.dialHost);
        this.Controls.Add(this.connectionHost);
        this.Controls.Add(this.headerBar);
        this.Controls.Add(this.compactHost);

        this.headerBar.ResumeLayout(false);
        this.headerBar.PerformLayout();
        this.connectionHost.ResumeLayout(false);
        this.dialTable.ResumeLayout(false);
        this.dialHost.ResumeLayout(false);
        this.reportHost.ResumeLayout(false);
        this.graphHost.ResumeLayout(false);
        this.graphHost.PerformLayout();
        this.statusStrip.ResumeLayout(false);
        this.statusStrip.PerformLayout();
        this.ResumeLayout(false);
    }

    #endregion

    private Panel headerBar;
    private Label appTitle;
    private Label appSubtitle;
    private FlatButton historyButton;
    private FlatButton settingsButton;
    private FlatButton minimizeButton;
    private Panel compactHost;
    private CompactMeterControl compactMeter;
    private FlatButton closeButton;
    private Panel connectionHost;
    private InterfacePickerControl interfacePicker;
    private Panel dialHost;
    private TableLayoutPanel dialTable;
    private SpeedDialControl downloadDial;
    private SpeedDialControl uploadDial;
    private Panel reportHost;
    private StatBlock statDownloaded;
    private StatBlock statUploaded;
    private StatBlock statPeak;
    private Panel graphHost;
    private Label graphCaption;
    private Label graphScaleLabel;
    private TrafficGraphControl trafficGraph;
    private Label legendDownload;
    private Label legendUpload;
    private Panel statusStrip;
    private Panel statusDot;
    private Label statusLabel;
    private Label updatedLabel;
    private FlatButton sampleButton;
}
