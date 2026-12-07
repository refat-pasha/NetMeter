using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using NetMeter.App.Controls;
using NetMeter.App.Infrastructure;

namespace NetMeter.App.Forms;

public partial class HistoryForm : Form
{
    private IContainer components = null;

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
        this.closeButton = new FlatButton();
        this.rangeBar = new Panel();
        this.rangeCaption = new Label();
        this.rangeSelector = new SegmentedSelector();
        this.chartHost = new Panel();
        this.usageChart = new UsageChartControl();
        this.summaryBar = new Panel();
        this.totalDownloaded = new StatBlock();
        this.totalUploaded = new StatBlock();
        this.averageDownloaded = new StatBlock();
        this.busiestDay = new StatBlock();
        this.footer = new Label();
        this.captionBar.SuspendLayout();
        this.rangeBar.SuspendLayout();
        this.chartHost.SuspendLayout();
        this.summaryBar.SuspendLayout();
        this.SuspendLayout();

        //
        // captionBar
        //
        this.captionBar.BackColor = Theme.Background;
        this.captionBar.Controls.Add(this.titleLabel);
        this.captionBar.Controls.Add(this.closeButton);
        this.captionBar.Dock = DockStyle.Top;
        this.captionBar.Location = new Point(0, 0);
        this.captionBar.Name = "captionBar";
        this.captionBar.Size = new Size(Theme.Px(FormWidth), Theme.Px(CaptionHeight));

        //
        // titleLabel
        //
        this.titleLabel.AutoSize = true;
        this.titleLabel.BackColor = Theme.Background;
        this.titleLabel.Font = Theme.Caption;
        this.titleLabel.ForeColor = Theme.TextPrimary;
        this.titleLabel.Location = new Point(Theme.Px(18), Theme.Px(15));
        this.titleLabel.Name = "titleLabel";
        this.titleLabel.Text = "History";

        //
        // closeButton
        //
        this.closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        this.closeButton.BackColor = Theme.Background;
        this.closeButton.Font = Theme.Small;
        this.closeButton.ForeColor = Theme.TextSecondary;
        this.closeButton.Location = new Point(Theme.Px(FormWidth - 42), Theme.Px(10));
        this.closeButton.Name = "closeButton";
        this.closeButton.Size = new Size(Theme.Px(26), Theme.Px(26));
        this.closeButton.TabIndex = 0;
        this.closeButton.Text = "✕";
        this.closeButton.Click += new EventHandler(this.OnCloseClick);

        //
        // rangeBar
        //
        // The range selector gets a band of its own rather than floating over the chart.
        // A Dock.Fill control takes whatever space is left when it is processed, so a
        // selector placed on top of one is really drawn over it and its row is never
        // reserved.
        this.rangeBar.BackColor = Theme.Background;
        this.rangeBar.Controls.Add(this.rangeCaption);
        this.rangeBar.Controls.Add(this.rangeSelector);
        this.rangeBar.Dock = DockStyle.Top;
        this.rangeBar.Location = new Point(0, Theme.Px(CaptionHeight));
        this.rangeBar.Name = "rangeBar";
        this.rangeBar.Size = new Size(Theme.Px(FormWidth), Theme.Px(RangeBarHeight));

        //
        // rangeCaption
        //
        this.rangeCaption.AutoSize = true;
        this.rangeCaption.BackColor = Theme.Background;
        this.rangeCaption.Font = Theme.StatLabel;
        this.rangeCaption.ForeColor = Theme.TextSecondary;
        this.rangeCaption.Location = new Point(Theme.Px(18), Theme.Px(12));
        this.rangeCaption.Name = "rangeCaption";
        this.rangeCaption.Text = "RANGE";

        //
        // rangeSelector
        //
        this.rangeSelector.Location = new Point(Theme.Px(76), Theme.Px(7));
        this.rangeSelector.Name = "rangeSelector";
        this.rangeSelector.Size = new Size(Theme.Px(248), Theme.Px(24));
        this.rangeSelector.TabIndex = 1;
        this.rangeSelector.Options =
        [
            new SegmentedSelector.Option("7 days", 7),
            new SegmentedSelector.Option("30 days", 30),
            new SegmentedSelector.Option("90 days", 90),
            // Value 0 is the sentinel for "everything ever recorded": the span is not a
            // count of days but whatever the history holds, from the first retained day
            // to today.
            new SegmentedSelector.Option("All time", 0),
        ];
        this.rangeSelector.SelectionChanged += new EventHandler(this.OnRangeChanged);

        //
        // chartHost
        //
        this.chartHost.BackColor = Theme.Background;
        this.chartHost.Controls.Add(this.usageChart);
        this.chartHost.Dock = DockStyle.Fill;
        this.chartHost.Location = new Point(0, 0);
        this.chartHost.Name = "chartHost";
        this.chartHost.Size = new Size(Theme.Px(FormWidth), Theme.Px(FormHeight) - Theme.Px(
            CaptionHeight + RangeBarHeight + SummaryHeight + FooterHeight));

        //
        // usageChart
        //
        this.usageChart.Dock = DockStyle.Fill;
        this.usageChart.Location = new Point(0, 0);
        this.usageChart.Name = "usageChart";
        this.usageChart.Size = new Size(Theme.Px(FormWidth), Theme.Px(FormHeight) - Theme.Px(
            CaptionHeight + RangeBarHeight + SummaryHeight + FooterHeight));
        this.usageChart.TabIndex = 2;

        //
        // summaryBar
        //
        this.summaryBar.BackColor = Theme.Background;
        this.summaryBar.Controls.Add(this.totalDownloaded);
        this.summaryBar.Controls.Add(this.totalUploaded);
        this.summaryBar.Controls.Add(this.averageDownloaded);
        this.summaryBar.Controls.Add(this.busiestDay);
        this.summaryBar.Dock = DockStyle.Bottom;
        this.summaryBar.Location = new Point(0, 0);
        this.summaryBar.Name = "summaryBar";
        this.summaryBar.Size = new Size(Theme.Px(FormWidth), Theme.Px(SummaryHeight));

        Card(this.totalDownloaded, "Downloaded", Theme.CompactDownload, 0);
        Card(this.totalUploaded, "Uploaded", Theme.CompactUpload, 1);
        Card(this.averageDownloaded, "Daily average", Theme.CompactDownload, 2);
        Card(this.busiestDay, "Busiest day", Theme.Quota, 3);

        //
        // footer
        //
        this.footer.AutoSize = false;
        this.footer.BackColor = Theme.Background;
        this.footer.Font = Theme.Tiny;
        this.footer.ForeColor = Theme.TextDisabled;
        this.footer.Dock = DockStyle.Bottom;
        this.footer.Location = new Point(0, 0);
        this.footer.Name = "footer";
        this.footer.Padding = new Padding(0);
        this.footer.Size = new Size(Theme.Px(FormWidth), Theme.Px(FooterHeight));

        // Auto-scaling is handled by Theme.Px, as in the other forms.
        this.AutoScaleMode = AutoScaleMode.None;
        this.BackColor = Theme.Background;
        this.ClientSize = new Size(Theme.Px(FormWidth), Theme.Px(FormHeight));
        this.Font = Theme.Body;
        this.ForeColor = Theme.TextPrimary;
        this.FormBorderStyle = FormBorderStyle.None;
        this.MinimumSize = new Size(Theme.Px(FormWidth), Theme.Px(FormHeight));
        this.Name = "HistoryForm";
        this.Padding = new Padding(1);
        this.ShowInTaskbar = false;
        this.StartPosition = FormStartPosition.CenterParent;
        this.Text = "Net Meter History";

        // Docking is processed from the last control added to the first, so this list
        // reads bottom-up: the chart takes what is left once every band has claimed its
        // own edge, and of the two bottom bands the later one here sits lowest.
        this.Controls.Add(this.chartHost);
        this.Controls.Add(this.summaryBar);
        this.Controls.Add(this.footer);
        this.Controls.Add(this.rangeBar);
        this.Controls.Add(this.captionBar);

        this.captionBar.ResumeLayout(false);
        this.captionBar.PerformLayout();
        this.rangeBar.ResumeLayout(false);
        this.rangeBar.PerformLayout();
        this.chartHost.ResumeLayout(false);
        this.summaryBar.ResumeLayout(false);
        this.ResumeLayout(false);
    }

    private static void Card(StatBlock card, string caption, Color accent, int column)
    {
        card.Accent = accent;
        card.Caption = caption;

        // Every term in the offset has to go through Px. Scaling only the base and then
        // adding unscaled column offsets gives a correct first card and a pitch that
        // stays in unscaled pixels, so at 125% each card after the first lands back on top
        // of the one before it — and because siblings paint in reverse, the card underneath
        // covers the first letter of the caption beside it.
        card.Location = new Point(
            Theme.Px(16) + (column * Theme.Px(CardWidth + CardGap)),
            Theme.Px(9));

        card.Name = $"{caption.Replace(" ", string.Empty)}Card";

        // The card asks to be as tall as its own text bands need, with room for padding
        // above the caption and below the detail. Sizing it to whatever is left in the bar
        // is what squeezed the bands together in the first place.
        card.Size = new Size(Theme.Px(CardWidth), Theme.Px(StatBlock.PreferredHeight));
        card.TabIndex = 4 + column;
    }

    #endregion

    private const int FormWidth = 560;
    private const int FormHeight = 430;
    private const int CaptionHeight = 46;
    private const int RangeBarHeight = 38;
    private const int SummaryHeight = 88;
    private const int FooterHeight = 24;
    private const int CardWidth = 124;
    private const int CardGap = 10;

    private Panel captionBar;
    private Label titleLabel;
    private FlatButton closeButton;
    private Panel rangeBar;
    private Label rangeCaption;
    private SegmentedSelector rangeSelector;
    private Panel chartHost;
    private UsageChartControl usageChart;
    private Panel summaryBar;
    private StatBlock totalDownloaded;
    private StatBlock totalUploaded;
    private StatBlock averageDownloaded;
    private StatBlock busiestDay;
    private Label footer;
}