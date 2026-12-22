using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using BarMonitor.Model;
using BarMonitor.Monitor;

namespace BarMonitor.Ui
{
    /// <summary>One metric of the panel: name, detail, current percentage and a graph of the history.</summary>
    public sealed class MetricCard : PanelControl
    {
        // 96-DPI layout, inside the card.
        private const int Padding96 = 10;
        private const int FigureWidth = 64;
        private const int Radius = 6;
        private static readonly Rectangle NameLine = new Rectangle(Padding96, 6, 0, 18);
        private static readonly Rectangle DetailLine = new Rectangle(Padding96, 23, 0, 16);
        private const int GraphTop = 43;
        private const int GraphBottomGap = 8;

        private readonly UsageModel model;
        private readonly Metric metric;

        public MetricCard(Theme theme, UsageModel model, Metric metric)
            : base(theme)
        {
            if (model == null) throw new ArgumentNullException("model");
            this.model = model;
            this.metric = metric;
        }

        protected override void Draw(Graphics g)
        {
            Theme.FillRounded(g, new RectangleF(0, 0, Width, Height), Theme.Sf(Radius), Theme.Surface);

            UsageSample s = model.Sample;
            int pad = Theme.S(Padding96);
            int figureLeft = Width - pad - Theme.S(FigureWidth);
            Rectangle name = Rectangle.FromLTRB(pad, Theme.S(NameLine.Top), figureLeft, Theme.S(NameLine.Bottom));
            Rectangle detail = Rectangle.FromLTRB(pad, Theme.S(DetailLine.Top), figureLeft, Theme.S(DetailLine.Bottom));
            Rectangle figure = Rectangle.FromLTRB(figureLeft, name.Top, Width - pad, detail.Bottom);
            Theme.DrawText(g, Strings.Name(metric), Theme.StrongFont, name, Theme.TextPrimary, Theme.Surface, TextFormatFlags.Default);
            Theme.DrawText(g, UsageText.Detail(metric, s, model.CpuName, CultureInfo.CurrentCulture), Theme.TextFont, detail,
                Theme.TextSecondary, Theme.Surface, TextFormatFlags.Default);
            Theme.DrawText(g, UsageText.Percent(s.Percent(metric)), Theme.FigureFont, figure,
                Theme.LevelColor(model.Level(metric)), Theme.Surface, TextFormatFlags.Right);

            DrawGraph(g, RectangleF.FromLTRB(pad, Theme.S(GraphTop), Width - pad, Height - Theme.S(GraphBottomGap)));
        }

        /// <summary>Newest reading at the right edge; the scale is always 0 to 100%.</summary>
        private void DrawGraph(Graphics g, RectangleF r)
        {
            Color color = Theme.MetricColor(metric);
            using (Pen axis = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
            {
                g.DrawLine(axis, r.Left, r.Bottom, r.Right, r.Bottom);
            }
            UsageHistory history = model.History(metric);
            PointF[] all = new PointF[history.Count];
            int used = 0;
            float step = r.Width / (UsageHistory.Capacity - 1);
            for (int i = 0; i < history.Count; i++)
            {
                double v = history[i];
                if (double.IsNaN(v)) continue;
                float x = r.Right - (history.Count - 1 - i) * step;
                all[used++] = new PointF(x, r.Bottom - (float)(r.Height * v / 100.0));
            }
            if (used < 2) return;

            PointF[] line = new PointF[used];
            Array.Copy(all, line, used);
            PointF[] area = new PointF[used + 2];
            Array.Copy(all, area, used);
            area[used] = new PointF(line[used - 1].X, r.Bottom);
            area[used + 1] = new PointF(line[0].X, r.Bottom);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(48, color)))
            {
                g.FillPolygon(b, area);
            }
            using (Pen p = new Pen(color, Theme.Sf(1.5f)))
            {
                p.LineJoin = LineJoin.Round;
                g.DrawLines(p, line);
            }
        }
    }
}
