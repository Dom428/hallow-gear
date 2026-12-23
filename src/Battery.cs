// Hallow Gear 1.6 - what the battery history says: the time left at the current rate ("about 6 h left"), the time to full while it
// charges ("full in ~40 min"), a few facts for the history graph (lowest, charges, drain per hour), and the per-device tray icon (a
// battery glyph with the level). All pure and computed from Gear's own history - nothing here talks to a device.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;

namespace HallowGear
{
    public class BatteryEstimate
    {
        public int? LeftMinutes, FullMinutes;   // one of them, never both
        public double PerHour;                  // percent per hour (dropping while on battery, rising while charging)
        public DateTime Since;                  // the start of the stretch the rate comes from
        public string Text
        {
            get
            {
                if (FullMinutes.HasValue) return "full in ~" + Estimator.Span(FullMinutes.Value);
                if (LeftMinutes.HasValue) return "about " + Estimator.Span(LeftMinutes.Value) + " left";
                return null;
            }
        }
    }

    public static class Estimator
    {
        // a discharge rate needs at least 30 min and 3 points of drop; a charge rate 10 min and 2 points of rise
        public const double MinDrainMinutes = 30, MinChargeMinutes = 10; public const int MinDrop = 3, MinRise = 2;
        public const double LookBackHours = 72, MaxGapHours = 12, MaxLeftDays = 60, MaxFullHours = 24;

        // "25 min", "6 h", "3 days" - an estimate, so it's rounded
        public static string Span(int minutes)
        {
            if (minutes < 55) return Math.Max(5, (int)Math.Round(minutes / 5.0) * 5) + " min";
            if (minutes < 36 * 60)
            {
                if (minutes < 150) { int h = minutes / 60, m = (int)Math.Round((minutes % 60) / 10.0) * 10; if (m == 60) { h++; m = 0; } return m == 0 ? h + " h" : h + " h " + m + " min"; }
                return (int)Math.Round(minutes / 60.0) + " h";
            }
            int d = (int)Math.Round(minutes / 1440.0); return d + (d == 1 ? " day" : " days");
        }

        // the estimate for a device now, from its history (oldest first). Null when there isn't enough to say.
        public static BatteryEstimate For(GearDevice d, List<History.Pt> pts, DateTime now)
        {
            if (d == null || !d.HasBattery || !d.Battery.HasValue || !d.Connected || d.Asleep || d.LastKnown || d.Full || pts == null) return null;
            int cur = d.Battery.Value;
            var recent = pts.Where(p => p.T <= now.AddMinutes(1) && (now - p.T).TotalHours <= LookBackHours).OrderBy(p => p.T).ToList();
            if (recent.Count < 2) return null;
            if (d.Charging)
            {
                if (cur >= 100) return null;
                var seg = Segment(recent, true);
                if (seg.Count < 2) return null;
                var mins = (seg[seg.Count - 1].T - seg[0].T).TotalMinutes; int rise = seg[seg.Count - 1].P - seg[0].P;
                if (mins < MinChargeMinutes || rise < MinRise) return null;
                double perHour = rise / (mins / 60.0);
                double left = (100 - cur) / perHour * 60;
                if (left > MaxFullHours * 60) return null;
                return new BatteryEstimate { FullMinutes = Math.Max(1, (int)Math.Round(left)), PerHour = perHour, Since = seg[0].T };
            }
            if (d.Wired && d.External) return null;   // on its cable but not charging: not draining either
            var dis = Segment(recent, false);
            if (dis.Count < 2) return null;
            var span = (dis[dis.Count - 1].T - dis[0].T).TotalMinutes; int drop = dis.Max(p => p.P) - dis.Min(p => p.P);
            if (span < MinDrainMinutes || drop < MinDrop) return null;
            double slope = Slope(dis);   // percent per hour (negative while it drains)
            if (slope >= -0.01) return null;
            double leftMin = cur / -slope * 60;
            if (leftMin > MaxLeftDays * 1440) return null;
            return new BatteryEstimate { LeftMinutes = Math.Max(1, (int)Math.Round(leftMin)), PerHour = -slope, Since = dis[0].T };
        }

        // the stretch at the end of the history that is all charging (rising) or all discharging (falling); a wobble of one point is allowed,
        // a gap of more than 12 h ends it, and so does a point marked charging (for a discharge) or not charging (for a charge, which starts there)
        public static List<History.Pt> Segment(List<History.Pt> pts, bool charging)
        {
            var seg = new List<History.Pt>(); if (pts.Count == 0) return seg;
            seg.Add(pts[pts.Count - 1]);
            bool flags = pts.Any(p => p.C);
            for (int i = pts.Count - 2; i >= 0; i--)
            {
                var p = pts[i]; var next = seg[0];
                if ((next.T - p.T).TotalHours > MaxGapHours) break;
                if (charging)
                {
                    if (p.P > seg.Min(x => x.P) + 1) break;   // a wobble of one point, not a slow slide
                    if (flags && !p.C) { seg.Insert(0, p); break; }   // charging started after this point
                }
                else
                {
                    if (p.C) break;
                    if (p.P < seg.Max(x => x.P) - 1) break;
                }
                seg.Insert(0, p);
            }
            if (!charging) { var top = seg.Max(x => x.P); int k = seg.FindLastIndex(x => x.P == top); if (k > 0) seg = seg.Skip(k).ToList(); }   // start at the last top (a flat full stretch isn't draining)
            return seg;
        }
        // least squares: percent per hour
        public static double Slope(List<History.Pt> pts)
        {
            var t0 = pts[0].T; int n = pts.Count; double sx = 0, sy = 0, sxx = 0, sxy = 0;
            foreach (var p in pts) { double x = (p.T - t0).TotalHours, y = p.P; sx += x; sy += y; sxx += x * x; sxy += x * y; }
            double den = n * sxx - sx * sx; if (Math.Abs(den) < 1e-9) return 0;
            return (n * sxy - sx * sy) / den;
        }
    }

    // what the history graph says under it
    public class HistoryFacts
    {
        public int? Lowest, Highest; public int Charges; public double? DrainPerHour; public int Points;
        public static HistoryFacts Of(List<History.Pt> pts)
        {
            var f = new HistoryFacts { Points = pts == null ? 0 : pts.Count };
            if (pts == null || pts.Count == 0) return f;
            f.Lowest = pts.Min(p => p.P); f.Highest = pts.Max(p => p.P);
            // a charge: the charging mark switching on, or (history without marks) a rise of 10+ points from a low
            bool flags = pts.Any(p => p.C); int min = pts[0].P, peak = pts[0].P; bool up = false;
            for (int i = 1; i < pts.Count; i++)
            {
                if (flags) { if (pts[i].C && !pts[i - 1].C) f.Charges++; continue; }
                int p = pts[i].P;
                if (!up) { min = Math.Min(min, p); if (p - min >= 10) { f.Charges++; up = true; peak = p; } }
                else { peak = Math.Max(peak, p); if (peak - p >= 3) { up = false; min = p; } }
            }
            // the average drain over the discharging stretches (each pair of points going down, not charging, not across a long gap)
            double drop = 0, hours = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i]; var h = (b.T - a.T).TotalHours;
                if (h <= 0 || h > Estimator.MaxGapHours || b.C || a.C || b.P > a.P) continue;
                drop += a.P - b.P; hours += h;
            }
            if (hours >= 0.5 && drop >= 1) f.DrainPerHour = drop / hours;
            return f;
        }
        public string Line(string range)
        {
            if (Points < 2) return null;
            var bits = new List<string>();
            if (Lowest.HasValue) bits.Add("lowest " + Fmt.Pct(Lowest.Value));
            bits.Add(Charges == 0 ? "not charged " + range : "charged " + (Charges == 1 ? "once " : Charges == 2 ? "twice " : Charges + " times ") + range);
            if (DrainPerHour.HasValue) bits.Add("drains about " + (DrainPerHour.Value >= 10 ? Math.Round(DrainPerHour.Value).ToString() : Math.Round(DrainPerHour.Value, 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) + "% an hour on battery");
            var s = string.Join(" \u00B7 ", bits); return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }

    // 1.6: the optional tray icon per device - a battery glyph with the level as a number above it
    public class GlyphSpec
    {
        public string Key, Text, Color, Tip; public int Level; public bool Bolt, Dim;
        public string Signature { get { return Key + "|" + Text + "|" + Color + "|" + Level + "|" + Bolt + "|" + Dim; } }
    }
    public static class TrayGlyph
    {
        // green while charging / full or above "low", amber at low, red at very low, grey when it isn't connected or the level isn't known
        public static GlyphSpec Spec(GearDevice d, int low1, int low2, BatteryEstimate e)
        {
            var s = new GlyphSpec { Key = d.Key, Level = Math.Max(0, Math.Min(100, d.Battery ?? 0)) };
            bool live = d.Connected && !d.Asleep && d.Battery.HasValue;
            s.Dim = !live || d.LastKnown;
            s.Text = d.Battery.HasValue ? d.Battery.Value.ToString() : "\u2013";
            s.Bolt = live && (d.Charging || d.Full);
            s.Color = !live ? "grey" : d.Charging || d.Full ? "green" : s.Level <= low2 ? "red" : s.Level <= low1 ? "amber" : "green";
            var tip = (d.Name ?? BatteryAlerts.Word(d)) + ": " + Fmt.Pct(d.Battery, "battery not known");
            if (!d.Connected) tip += " (not connected)"; else if (d.Asleep) tip += " (asleep)"; else if (d.Full) tip += ", fully charged"; else if (d.Charging) tip += ", charging";
            if (e != null && e.Text != null) tip += " \u00B7 " + e.Text;
            s.Tip = tip.Length > 63 ? tip.Substring(0, 62) + "\u2026" : tip;   // Windows cuts a tray tip at 63 characters
            return s;
        }
        // the devices that get their own tray icon: switched on in Settings, shown, with a battery
        public static List<GlyphSpec> Wanted(IEnumerable<GearDevice> visible, ICollection<string> on, Func<GearDevice, int> lowAt, Func<GearDevice, int> veryLowAt, Func<GearDevice, BatteryEstimate> est)
        {
            return visible.Where(d => d.HasBattery && on.Contains(d.Key)).Select(d => Spec(d, lowAt(d), veryLowAt(d), est(d))).ToList();
        }
        public static System.Drawing.Color ColorOf(string c, bool lightBar)
        {
            switch (c)
            {
                case "red": return lightBar ? System.Drawing.Color.FromArgb(0xC8, 0x2A, 0x36) : System.Drawing.Color.FromArgb(0xF0, 0x5A, 0x64);
                case "amber": return lightBar ? System.Drawing.Color.FromArgb(0xB0, 0x76, 0x00) : System.Drawing.Color.FromArgb(0xF5, 0xC2, 0x4C);
                case "green": return lightBar ? System.Drawing.Color.FromArgb(0x1E, 0x8E, 0x4A) : System.Drawing.Color.FromArgb(0x6E, 0xD8, 0x8E);
            }
            return lightBar ? System.Drawing.Color.FromArgb(0x80, 0x80, 0x88) : System.Drawing.Color.FromArgb(0x9A, 0x96, 0xA6);
        }
        // the glyph at a size (16 at 100%, 20 / 24 / 32 at higher scales): the number on top, a small battery below filled to the level
        // (Draw / ToIcon / Free run only for a real tray; tests and --snap only draw bitmaps)
        public static Bitmap Draw(GlyphSpec s, int size, bool lightBar)
        {
            var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(System.Drawing.Color.Transparent); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var fg = lightBar ? System.Drawing.Color.FromArgb(0x1C, 0x1A, 0x22) : System.Drawing.Color.FromArgb(0xF4, 0xF2, 0xF8);
                if (s.Dim) fg = System.Drawing.Color.FromArgb(150, fg);
                var col = ColorOf(s.Color, lightBar);
                // the battery: the bottom third, a nub on the right
                float bh = Math.Max(4, size * 0.30f), by = size - bh - Math.Max(0.5f, size * 0.03f), bw = size - Math.Max(2, size * 0.12f), bx = 0.5f;
                float stroke = Math.Max(1f, size / 16f);
                using (var pen = new Pen(fg, stroke))
                {
                    var body = new RectangleF(bx + stroke / 2, by + stroke / 2, bw - stroke, bh - stroke);
                    g.DrawRectangle(pen, body.X, body.Y, body.Width, body.Height);
                    using (var nub = new SolidBrush(fg)) g.FillRectangle(nub, bx + bw, by + bh * 0.3f, Math.Max(1, size * 0.08f), bh * 0.4f);
                    float inset = stroke + Math.Max(0.5f, size / 32f);
                    float fw = (bw - 2 * inset) * s.Level / 100f;
                    if (fw > 0) using (var b = new SolidBrush(col)) g.FillRectangle(b, bx + inset, by + inset, Math.Max(1, fw), bh - 2 * inset);
                }
                // the number: its outline scaled to fill the space above the battery (as big as the width allows), in the level's colour while it charges
                float th = by - Math.Max(1, size * 0.08f);
                using (var path = new GraphicsPath())
                using (var fam = new FontFamily("Segoe UI"))
                {
                    path.AddString(s.Text, fam, (int)FontStyle.Bold, 100, PointF.Empty, StringFormat.GenericTypographic);
                    var r = path.GetBounds();
                    if (r.Width > 0 && r.Height > 0)
                    {
                        float k = Math.Min((size - 0.5f) / r.Width, th / r.Height);
                        if (s.Text == "\u2013") k = Math.Min(k, size * 0.45f / r.Width);   // the dash stays a dash
                        using (var m = new Matrix())
                        {
                            m.Translate((size - r.Width * k) / 2f, s.Text == "\u2013" ? (th - r.Height * k) / 2f : th - r.Height * k);
                            m.Scale(k, k); m.Translate(-r.X, -r.Y);
                            path.Transform(m);
                        }
                        using (var tb = new SolidBrush(s.Bolt ? col : fg)) g.FillPath(tb, path);
                    }
                }
            }
            return bmp;
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        // a tray icon from the glyph (the caller frees the old one with Free)
        public static Icon ToIcon(Bitmap b) { return Icon.FromHandle(b.GetHicon()); }
        public static void Free(Icon i) { if (i == null) return; try { var h = i.Handle; i.Dispose(); DestroyIcon(h); } catch { } }
    }
}
