// Hallow Gear 1.6 - the battery history graph of one device (the last day or week): 0-100% with quiet grid lines, the time along the
// bottom, the line in lilac while on battery and green while charging, gaps where Gear wasn't running, and the device's "low at" as a
// dashed amber line. Drawn in OnRender, so it fits any width (narrow windows too). Colours are Theme.xaml keys.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace HallowGear
{
    public class HistoryChart : FrameworkElement
    {
        public List<History.Pt> Points = new List<History.Pt>();
        public DateTime From, To; public bool Week; public int LowAt;
        public const double GapHours = 2;   // no point for this long: a gap, not a line
        const double L = 36, R = 8, T = 6, B = 20;

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 80 || h < 60) return;
            double pw = w - L - R, ph = h - T - B;
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            Brush muted = Ui.R("Muted"), grid = Ui.R("LineDim");
            Func<string, FormattedText> Txt = s => new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, 10.5, muted, dpi);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));   // so the whole area takes the mouse
            double span = Math.Max(1, (To - From).TotalMinutes);
            Func<DateTime, double> X = t => L + Math.Max(0, Math.Min(pw, (t - From).TotalMinutes / span * pw));
            Func<int, double> Y = p => T + ph * (1 - p / 100.0);
            // grid: 0 / 25 / 50 / 75 / 100, labels at 0 / 50 / 100
            var gp = new Pen(grid, 1); gp.Freeze();
            foreach (var p in new[] { 0, 25, 50, 75, 100 })
            {
                double y = Math.Round(Y(p)) + 0.5; dc.DrawLine(gp, new Point(L, y), new Point(L + pw, y));
                if (p % 50 == 0) { var ft = Txt(p + "%"); dc.DrawText(ft, new Point(L - 6 - ft.Width, y - ft.Height / 2)); }
            }
            // time: every 6 h for a day ("06:00"), each midnight for a week ("Mon")
            var ticks = new List<DateTime>();
            if (Week) { for (var t = From.Date.AddDays(1); t < To; t = t.AddDays(1)) ticks.Add(t); }
            else { var t = From.Date.AddHours(From.Hour - From.Hour % 6 + 6); for (; t < To; t = t.AddHours(6)) ticks.Add(t); }
            double lastRight = -1;
            foreach (var t in ticks)
            {
                double x = Math.Round(X(t)) + 0.5;
                dc.DrawLine(gp, new Point(x, T), new Point(x, T + ph));
                var ft = Txt(Week ? t.ToString("ddd", CultureInfo.CurrentCulture) : t.ToString("HH:mm", CultureInfo.CurrentCulture));
                double lx = Math.Max(L, Math.Min(L + pw - ft.Width, x - ft.Width / 2));
                if (lx > lastRight + 6) { dc.DrawText(ft, new Point(lx, T + ph + 4)); lastRight = lx + ft.Width; }
            }
            // the "low at" line
            if (LowAt > 0 && LowAt < 100)
            {
                var lp = new Pen(Ui.R("Amber"), 1) { DashStyle = new DashStyle(new double[] { 3, 3 }, 0) }; lp.Freeze();
                double y = Math.Round(Y(LowAt)) + 0.5; dc.DrawLine(lp, new Point(L, y), new Point(L + pw, y));
            }
            var pts = Points ?? new List<History.Pt>();
            if (pts.Count(p => p.T >= From) == 0 && pts.Count < 2)
            {
                var ft = new FormattedText("No history for this stretch yet - it fills in as Hallow Gear reads the battery.", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, 12, muted, dpi);
                ft.MaxTextWidth = Math.Max(60, pw - 20);
                dc.DrawText(ft, new Point(L + (pw - Math.Min(ft.Width, ft.MaxTextWidth)) / 2, T + ph / 2 - ft.Height / 2));
                return;
            }
            // runs of points without a gap: a soft fill under each, then the line piece by piece (green where it charged)
            var runs = new List<List<History.Pt>>(); List<History.Pt> run = null;
            for (int i = 0; i < pts.Count; i++)
            {
                if (run == null || (pts[i].T - pts[i - 1].T).TotalHours > GapHours) { run = new List<History.Pt>(); runs.Add(run); }
                run.Add(pts[i]);
            }
            var fill = Ui.R("LilacBg");
            var line = new Pen(Ui.R("Lilac"), 1.6) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; line.Freeze();
            var charge = new Pen(Ui.R("Green"), 1.8) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; charge.Freeze();
            foreach (var r in runs)
            {
                if (r.Count == 1) { dc.DrawEllipse(r[0].C ? Ui.R("Green") : Ui.R("Lilac"), null, new Point(X(r[0].T), Y(r[0].P)), 2, 2); continue; }
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(new Point(X(r[0].T), T + ph), true, true);
                    foreach (var p in r) ctx.LineTo(new Point(X(p.T), Y(p.P)), false, false);
                    ctx.LineTo(new Point(X(r[r.Count - 1].T), T + ph), false, false);
                }
                g.Freeze(); dc.DrawGeometry(fill, null, g);
                // one geometry per colour stretch (fast with a week of points)
                int i0 = 0;
                while (i0 < r.Count - 1)
                {
                    bool c = r[i0 + 1].C; int i1 = i0 + 1;
                    while (i1 + 1 < r.Count && r[i1 + 1].C == c) i1++;
                    var sg = new StreamGeometry();
                    using (var ctx = sg.Open())
                    {
                        ctx.BeginFigure(new Point(X(r[i0].T), Y(r[i0].P)), false, false);
                        for (int k = i0 + 1; k <= i1; k++) ctx.LineTo(new Point(X(r[k].T), Y(r[k].P)), true, true);
                    }
                    sg.Freeze(); dc.DrawGeometry(null, c ? charge : line, sg);
                    i0 = i1;
                }
            }
            var last = pts[pts.Count - 1];
            dc.DrawEllipse(last.C ? Ui.R("Green") : Ui.R("Lilac"), null, new Point(X(last.T), Y(last.P)), 3, 3);
        }

        // hovering shows the reading nearest the mouse
        protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var pts = Points ?? new List<History.Pt>(); if (pts.Count == 0 || ActualWidth < 80) return;
            double pw = ActualWidth - L - R, x = e.GetPosition(this).X;
            var t = From.AddMinutes((x - L) / pw * (To - From).TotalMinutes);
            var near = pts.OrderBy(p => Math.Abs((p.T - t).TotalMinutes)).First();
            if (Math.Abs((near.T - t).TotalHours) > GapHours) { ToolTip = null; return; }
            ToolTip = Fmt.Pct(near.P) + (near.C ? " \u00B7 charging" : "") + " \u00B7 " + near.T.ToString(Week ? "ddd HH:mm" : "HH:mm", CultureInfo.CurrentCulture);
        }
    }
}
