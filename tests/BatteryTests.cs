// Hallow Gear 1.6 tests: per-device low levels, the 7-day history (charging marks, caps, old files), the time-left / time-to-full
// estimate, the history facts and the tray glyph. Only made-up devices and made-up history - no device, no tray, no registry.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace HallowGear.Tests
{
    public static partial class Run
    {
        // a made-up history: every 10 minutes from "from" with the given percent function (minutes since start -> percent, charging)
        static List<History.Pt> Made(DateTime from, int count, Func<int, int> pct, Func<int, bool> ch = null)
        {
            var l = new List<History.Pt>();
            for (int i = 0; i < count; i++) l.Add(new History.Pt { T = from.AddMinutes(10 * i), P = pct(i * 10), C = ch != null && ch(i * 10) });
            return l;
        }
        static void BatteryTests()
        {
            var now = new DateTime(2026, 12, 22, 18, 0, 0);
            // ---- per-device low levels
            var s = new GearSettings(); s.Fix();
            Ok(s.DeviceLow != null && s.TrayDevices != null && s.LowAt("mouse:m") == 20 && s.VeryLowAt("mouse:m") == 10, "1.6 defaults: no device has its own level; low 20 / very low 10");
            s.DeviceLow["mouse:m"] = 35; Ok(s.LowAt("mouse:m") == 35 && s.VeryLowAt("mouse:m") == 10 && s.LowAt("other") == 20, "a device at 35%: its very low stays the general 10%; others keep 20%");
            s.DeviceLow["mouse:m"] = 10; Ok(s.VeryLowAt("mouse:m") == 5, "a device at 10%: very low moves to 5% (below its own low)");
            s.Low1 = 10; s.Low2 = 9; s.DeviceLow.Clear(); Ok(s.VeryLowAt("x") == 9, "without its own level a device keeps the general very low exactly (older settings unchanged)");
            var s2 = new GearSettings(); s2.DeviceLow = new Dictionary<string, int> { { "a", 99 }, { "b", 1 }, { "", 20 } }; s2.TrayDevices = new List<string> { "a", "a", null }; s2.Fix();
            Ok(s2.DeviceLow["a"] == 50 && s2.DeviceLow["b"] == 5 && !s2.DeviceLow.ContainsKey("") && s2.TrayDevices.Count == 1, "levels are kept to 5-50%, empty keys and duplicate tray entries dropped");
            var old = (GearSettings)new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(GearSettings)).ReadObject(new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"Low1\":25,\"Low2\":10}")));
            old.Fix(); Ok(old.DeviceLow.Count == 0 && old.TrayDevices.Count == 0 && old.LowAt("k") == 25, "a 1.5 settings file loads: no per-device levels, no tray icons");
            var gs = new GearSettings(); gs.Fix(); gs.DeviceLow["mouse:m"] = 40;
            var a = new BatteryAlerts(); var dm = new GearDevice { Key = "mouse:m", Kind = "mouse", Name = "M", Battery = 60 }; var dh = new GearDevice { Key = "h", Kind = "headset", Name = "H", Battery = 60 };
            var got = new List<string>();
            foreach (var p in new[] { 60, 45, 40, 39, 30, 21, 20, 12, 10, 9 }) { dm.Battery = p; dh.Battery = p; got.AddRange(a.Update(dm, AlertRules.For(gs, dm.Key), now).Select(x => "m" + x.Kind + p)); got.AddRange(a.Update(dh, AlertRules.For(gs, dh.Key), now).Select(x => "h" + x.Kind + p)); }
            Ok(string.Join(",", got) == "mlow40,hlow20,mcritical10,hcritical10", "the mouse at its own 40%, the headset at the general 20% - once per discharge, very low 10% for both: " + string.Join(",", got));
            a.Rearm("mouse:m"); dm.Battery = 9; Ok(a.Update(dm, AlertRules.For(gs, dm.Key), now).Count == 1, "a changed level re-arms that device (told once more)");
            dm.Charging = true; a.Update(dm, AlertRules.For(gs, dm.Key), now); dm.Charging = false;
            got.Clear(); foreach (var p in new[] { 80, 50, 41, 40, 38 }) { dm.Battery = p; got.AddRange(a.Update(dm, AlertRules.For(gs, dm.Key), now).Select(x => x.Kind + p)); }
            Ok(string.Join(",", got) == "low40", "after a charge the next discharge warns again at its own 40%");

            // ---- history: 7 days, charging marks, caps, old and new files
            var h = new History(); var t = now.AddDays(-8);
            h.Add("m", 90, t); h.Add("m", 80, now.AddDays(-6)); h.Add("m", 79, now, true);
            Ok(h.For("m").Count == 2 && h.For("m")[1].C, "kept 7 days (a point 8 days old goes), with the charging mark");
            h.Add("m", 79, now.AddMinutes(2), true); h.Add("m", 79, now.AddMinutes(3), false);
            Ok(h.For("m").Count == 3, "the same percent with charging switched is a new point; the same reading within 10 min isn't");
            var json = h.ToJson();
            Ok(json.Contains(",79,1]") && json.Contains(",80]"), "a charging point is [time, percent, 1], others stay [time, percent] (what 1.5 reads): " + json);
            var back = History.FromJson(json, now.AddMinutes(5));
            Ok(back.For("m").Count == 3 && back.For("m")[1].C && !back.For("m")[2].C, "read back with the marks");
            var v15 = History.FromJson("{\"m\":[[\"2026-12-22T10:00:00\",50],[\"2026-12-22T11:00:00\",48]]}", now);
            Ok(v15.For("m").Count == 2 && !v15.For("m").Any(p => p.C), "a 1.5 history file (no marks) reads as before");
            var big = new History(); var sw = Stopwatch.StartNew();
            for (int dv = 0; dv < 30; dv++) for (int i = 0; i < 3000; i++) big.Add("d" + dv, (i * 7 + dv) % 101, now.AddDays(-6.9).AddMinutes(dv * 300 + i * 0.1));
            sw.Stop();
            Ok(big.Points.Count == History.MaxDevices && big.Points.Values.All(l => l.Count == History.MaxPoints) && !big.Points.ContainsKey("d0") && big.Points.ContainsKey("d29"), "capped: 30 devices x 3000 points -> " + big.Points.Count + " devices, at most " + big.Points.Values.Max(l => l.Count) + " points each (" + sw.ElapsedMilliseconds + " ms)");
            var bj = big.ToJson(); Ok(bj.Length < 2500000, "the capped file stays small: " + (bj.Length / 1024) + " KB");
            var since = Made(now.AddHours(-48), 289, i => 100 - i / 60); var hs = new History(); hs.Points["k"] = since;
            var day = hs.Since("k", now.AddHours(-24));
            Ok(day.Count == 146 && day[0].T < now.AddHours(-24) && day[1].T >= now.AddHours(-24), "Since: the last day plus the one point before it (" + day.Count + ")");
            Ok(hs.Since("none", now).Count == 0 && hs.Since("k", now.AddHours(1)).Count == 1, "Since: nothing for an unknown device; only the last point after the end");
            var fake = History.Fake(now);
            Ok(fake.For("mouse:pro x superlight 2").Count > 1000 && fake.For("mouse:pro x superlight 2").Last().P == 64 && fake.For("headset:astro a50").Last().P == 100 && fake.For("headset:astro a50").Any(p => p.C), "--snap's made-up week ends at what the made-up gear shows (64%, 100%) and has charges");

            // ---- the estimate
            Ok(Estimator.Span(23) == "25 min" && Estimator.Span(3) == "5 min" && Estimator.Span(80) == "1 h 20 min" && Estimator.Span(119) == "2 h" && Estimator.Span(370) == "6 h" && Estimator.Span(60 * 40) == "2 days" && Estimator.Span(60 * 30) == "30 h", "spans: 25 min, 5 min, 1 h 20 min, 2 h, 6 h, 30 h, 2 days");
            var mouse = new GearDevice { Key = "m", Kind = "mouse", Name = "M", Battery = 60, Updated = now };
            var drain = Made(now.AddHours(-5), 31, i => 80 - i / 15);   // 4% an hour, 80 -> 60
            var e = Estimator.For(mouse, drain, now);
            Ok(e != null && e.LeftMinutes.HasValue && Math.Abs(e.LeftMinutes.Value - 900) <= 30 && e.Text == "about 15 h left" && Math.Abs(e.PerHour - 4) < 0.3, "draining 4% an hour at 60%: " + (e == null ? "none" : e.Text + " (" + e.LeftMinutes + " min)"));
            var withCharge = Made(now.AddHours(-10), 61, i => i < 240 ? 30 + i / 4 : 90 - (i - 240) / 12, i => i < 240);   // charged to 90 over 4 h, then 5%/h
            mouse.Battery = withCharge.Last().P; e = Estimator.For(mouse, withCharge, now);
            Ok(e != null && e.LeftMinutes.HasValue && Math.Abs(e.PerHour - 5) < 0.5 && e.Since >= now.AddHours(-6.1), "the rate comes from this discharge only (after the charge): " + (e == null ? "none" : e.PerHour.ToString("0.0") + "%/h since " + e.Since.ToString("HH:mm")));
            var tooShort = Made(now.AddMinutes(-20), 3, i => 60 - i / 10); mouse.Battery = 58;
            Ok(Estimator.For(mouse, tooShort, now) == null, "under 30 min of history: no estimate");
            var flat = Made(now.AddHours(-3), 19, i => 60); mouse.Battery = 60;
            Ok(Estimator.For(mouse, flat, now) == null, "a flat battery (not draining): no estimate");
            var wobble = Made(now.AddHours(-2), 13, i => 60 - (i / 30) + (i / 10 % 2)); mouse.Battery = 56;
            Ok(Estimator.For(mouse, wobble, now) == null || Estimator.For(mouse, wobble, now).LeftMinutes > 0, "a wobbling reading doesn't crash or go negative");
            var slow = Made(now.AddHours(-72), 433, i => 100 - i / 1440 * 3); mouse.Battery = 91;
            e = Estimator.For(mouse, slow, now); Ok(e != null && e.Text.EndsWith("days left"), "a very slow drain reads in days: " + (e == null ? "none" : e.Text));
            var asleep = mouse.Clone(); asleep.Asleep = true; var away = mouse.Clone(); away.Connected = false; var known = mouse.Clone(); known.LastKnown = true; var kb = new GearDevice { Key = "k", Kind = "keyboard", HasBattery = false };
            Ok(Estimator.For(asleep, drain, now) == null && Estimator.For(away, drain, now) == null && Estimator.For(known, drain, now) == null && Estimator.For(kb, drain, now) == null, "no estimate when asleep, not connected, last known, or without a battery");
            var gap = Made(now.AddHours(-30), 7, i => 90 - i / 10).Concat(Made(now.AddHours(-1), 7, i => 50 - i / 10)).ToList(); mouse.Battery = 44;
            e = Estimator.For(mouse, gap, now); Ok(e == null || e.Since >= now.AddHours(-1.1), "a gap of more than 12 h starts a new stretch");
            // charging
            var chg = Made(now.AddHours(-1), 7, i => 40 + i / 2, i => true); var head = new GearDevice { Key = "h", Kind = "headset", Battery = 70, Charging = true, Updated = now };
            e = Estimator.For(head, chg, now);
            Ok(e != null && e.FullMinutes.HasValue && Math.Abs(e.FullMinutes.Value - 60) <= 2 && e.Text == "full in ~1 h" && e.LeftMinutes == null, "charging 30% an hour at 70%: " + (e == null ? "none" : e.Text));
            head.Battery = 92; var c2 = Made(now.AddMinutes(-20), 3, i => 76 + i * 8 / 10, i => true); e = Estimator.For(head, c2, now);
            Ok(e != null && e.Text == "full in ~10 min", "almost full: " + (e == null ? "none" : e.Text));
            var unmarked = Made(now.AddHours(-2), 13, i => i < 60 ? 70 - i / 10 : 64 + (i - 60) / 3); head.Battery = unmarked.Last().P;
            e = Estimator.For(head, unmarked, now); Ok(e != null && e.FullMinutes.HasValue && e.Since >= now.AddHours(-1.25), "charging without marks (an older history): the rise since the low point (a one-point wobble allowed)");
            head.Full = true; Ok(Estimator.For(head, chg, now) == null, "fully charged: nothing to estimate");
            head.Full = false; head.Battery = 100; Ok(Estimator.For(head, chg, now) == null, "charging at 100%: nothing");
            var wired = new GearDevice { Key = "w", Kind = "mouse", Battery = 80, Wired = true, External = true }; Ok(Estimator.For(wired, drain, now) == null, "on its cable, not charging: no time left");
            var many = Made(now.AddDays(-7), 1008, i => 100 - (i / 10) % 90); sw = Stopwatch.StartNew(); for (int i = 0; i < 200; i++) Estimator.For(mouse, many, now); sw.Stop();
            Ok(sw.ElapsedMilliseconds < 3000, "200 estimates over a full week of points: " + sw.ElapsedMilliseconds + " ms");

            // ---- the facts under the graph
            var f = HistoryFacts.Of(withCharge);
            Ok(f.Lowest == 30 && f.Charges == 0 && f.DrainPerHour.HasValue && Math.Abs(f.DrainPerHour.Value - 5) < 0.6, "facts: lowest 30%, drain about 5%/h (the charge started before the window: not counted)");
            var two = Made(now.AddDays(-2), 288, i => { int m = i % 1440; return m < 1200 ? 95 - m / 20 : 35 + (m - 1200) / 4; }, i => i % 1440 >= 1200);
            f = HistoryFacts.Of(two); Ok(f.Charges == 2, "two charges marked: " + f.Charges);
            var twoOld = two.Select(p => new History.Pt { T = p.T, P = p.P }).ToList(); f = HistoryFacts.Of(twoOld); Ok(f.Charges == 2, "two charges without marks (rises of 10+ points): " + f.Charges);
            Ok(HistoryFacts.Of(new List<History.Pt>()).Line("today") == null && HistoryFacts.Of(drain).Line("today").StartsWith("Lowest 60%") && HistoryFacts.Of(two).Line("this week").Contains("charged twice this week"), "facts line: " + HistoryFacts.Of(two).Line("this week"));

            // ---- the tray glyph
            var g = TrayGlyph.Spec(new GearDevice { Key = "m", Name = "PRO X SUPERLIGHT 2", Battery = 64, Kind = "mouse" }, 20, 10, new BatteryEstimate { LeftMinutes = 360 });
            Ok(g.Text == "64" && g.Color == "green" && !g.Bolt && !g.Dim && g.Tip == "PRO X SUPERLIGHT 2: 64% \u00B7 about 6 h left", "64%: green, the number, the tip with the time left: " + g.Tip);
            Ok(TrayGlyph.Spec(new GearDevice { Key = "m", Battery = 18, Kind = "mouse" }, 20, 10, null).Color == "amber" && TrayGlyph.Spec(new GearDevice { Key = "m", Battery = 9, Kind = "mouse" }, 20, 10, null).Color == "red" && TrayGlyph.Spec(new GearDevice { Key = "m", Battery = 25, Kind = "mouse" }, 30, 10, null).Color == "amber", "amber at low, red at very low - by the device's own level");
            var gc = TrayGlyph.Spec(new GearDevice { Key = "h", Name = "A50", Battery = 45, Charging = true, Kind = "headset" }, 20, 10, new BatteryEstimate { FullMinutes = 40 });
            Ok(gc.Bolt && gc.Color == "green" && gc.Tip.Contains("charging") && gc.Tip.Contains("full in ~40 min"), "charging: green, marked: " + gc.Tip);
            var gn = TrayGlyph.Spec(new GearDevice { Key = "x", Name = "X", Connected = false, Kind = "headset" }, 20, 10, null);
            Ok(gn.Text == "\u2013" && gn.Color == "grey" && gn.Dim && gn.Tip.Contains("not connected"), "not connected: a dash, grey");
            Ok(TrayGlyph.Spec(new GearDevice { Key = "y", Name = new string('n', 80), Battery = 5 }, 20, 10, null).Tip.Length <= 63, "the tip fits Windows' 63 characters");
            var want = TrayGlyph.Wanted(new[] { new GearDevice { Key = "a", Battery = 50 }, new GearDevice { Key = "b", Battery = 50 }, new GearDevice { Key = "k", HasBattery = false } }, new List<string> { "a", "k", "gone" }, d => 20, d => 10, d => null);
            Ok(want.Count == 1 && want[0].Key == "a", "only devices switched on, shown and with a battery get a tray icon");
            Ok(g.Signature != TrayGlyph.Spec(new GearDevice { Key = "m", Name = "PRO X SUPERLIGHT 2", Battery = 63, Kind = "mouse" }, 20, 10, null).Signature, "a new level is a new picture (redrawn), the same one isn't");
            foreach (var size in new[] { 16, 20, 24, 32 })
                foreach (var light in new[] { false, true })
                    using (var bmp = TrayGlyph.Draw(g, size, light))
                    {
                        int top = 0, bar = 0, corner = bmp.GetPixel(size - 1, 0).A;
                        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { var px = bmp.GetPixel(x, y); if (px.A > 100) { if (y < size * 0.6) top++; else if (px.G > px.R + 30) bar++; } }
                        Ok(bmp.Width == size && top > size && bar > 0 && corner < 50, "glyph " + size + " px " + (light ? "light" : "dark") + " taskbar: a number on top (" + top + " px), a green level below (" + bar + " px), transparent around");
                    }
        }
    }
}
