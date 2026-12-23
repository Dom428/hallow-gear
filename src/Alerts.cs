// Hallow Gear - the battery alert rules and the battery history (7 days since 1.6).
//   low (Low1, default 20%) and very low (Low2, default 10%): once per discharge each (charging re-arms them; so does the level
//   climbing 10 points above a threshold, e.g. a fresh battery); charging started; fully charged; wired <-> wireless (off by default).
//   While a game runs nothing pops up: alerts are held and shown after the game; a low battery goes to Hallow Overlay as a quiet line.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace HallowGear
{
    public class GearAlert
    {
        public string Key, Kind, Title, Text; public DateTime At; public bool Low { get { return Kind == "low" || Kind == "critical"; } }
        public override string ToString() { return Kind + ": " + Text; }
    }
    public class AlertRules
    {
        public bool Low = true, Charging = true, Full = true, Wired; public int Low1 = 20, Low2 = 10;
        public static AlertRules From(GearSettings s) { return new AlertRules { Low = s.AlertLow, Charging = s.AlertCharging, Full = s.AlertFull, Wired = s.AlertWired, Low1 = s.Low1, Low2 = s.Low2 }; }
        // 1.6: a device with its own "low at" (Settings > Per device); its "very low" stays the general one, or 5 points under its own low if that is lower
        public static AlertRules For(GearSettings s, string key) { var r = From(s); r.Low1 = s.LowAt(key); r.Low2 = s.VeryLowAt(key); return r; }
    }

    public class BatteryAlerts
    {
        class St { public bool Known, Charging, Full, Wired; public HashSet<int> Fired = new HashSet<int>(); }
        readonly Dictionary<string, St> st = new Dictionary<string, St>();
        public static string Word(GearDevice d) { return BtProto.Word(d.Kind); }   // Headset, Mouse, Keyboard, Earbuds, Controller, Device
        public void Rearm(string key) { St s; if (key != null && st.TryGetValue(key, out s)) s.Fired.Clear(); }   // 1.6: its "low at" changed

        public List<GearAlert> Update(GearDevice d, AlertRules r, DateTime now)
        {
            var list = new List<GearAlert>();
            if (d == null || !d.HasBattery || !d.Connected || d.Asleep) return list;
            St s; if (!st.TryGetValue(d.Key, out s)) st[d.Key] = s = new St();
            Func<string, string, string, GearAlert> A = (k, t, x) => new GearAlert { Key = d.Key, Kind = k, Title = t, Text = x, At = now };
            var name = d.Name ?? Word(d);
            bool charging = d.Charging, full = d.Full;
            if (s.Known)
            {
                if (charging && !s.Charging && r.Charging) list.Add(A("charging", Word(d) + " is charging", name + " started charging" + (d.Battery.HasValue ? " at " + Fmt.Pct(d.Battery, "") + "." : ".")));
                if (full && !s.Full && r.Full) list.Add(A("full", Word(d) + " is fully charged", name + " is fully charged" + (d.Kind == "headset" ? " - ready to go." : ".")));
                if (d.Wired != s.Wired && r.Wired) list.Add(A(d.Wired ? "wired" : "wireless", Word(d) + (d.Wired ? " switched to wired" : " switched to wireless"), name + (d.Wired ? " is on its USB cable now." : " is wireless again.")));
            }
            if (charging || full) s.Fired.Clear();
            else if (d.Battery.HasValue)
            {
                int p = d.Battery.Value;
                s.Fired.RemoveWhere(t => p >= t + 10);   // a fresh battery / it was charged while we weren't looking
                var levels = new[] { r.Low1, r.Low2 }.Where(t => t > 0).Distinct().OrderByDescending(t => t).ToList();
                var hit = levels.Where(t => p <= t && !s.Fired.Contains(t)).ToList();
                if (hit.Count > 0)
                {
                    int worst = hit.Min(); bool critical = worst == levels.Min() && levels.Count > 1;
                    foreach (var t in levels.Where(t => p <= t)) s.Fired.Add(t);
                    if (r.Low) list.Add(A(critical ? "critical" : "low", Word(d) + " battery " + (critical ? "very low" : "low") + ": " + Fmt.Pct(p), name + " is at " + Fmt.Pct(p) + (d.Estimated ? " (estimated)" : "") + ". " + Advice(d)));
                }
            }
            s.Known = true; s.Charging = charging; s.Full = full; s.Wired = d.Wired;
            return list;
        }
        static string Advice(GearDevice d)
        {
            if (d.Bluetooth) return d.Kind == "earbuds" ? "Put them in their case to charge." : d.Kind == "controller" ? "Plug it in, or change its batteries." : "Charge it soon.";
            return d.Kind == "headset" ? "Put it on the base station to charge." : d.Kind == "mouse" ? "Plug in its cable or put it on its charger." : "Charge it soon.";
        }
    }

    // during a game (1.2 and the 1.3 default): alerts wait, low battery becomes Overlay's quiet line; after the game they're shown (at most 3).
    // 1.3: each alert type / device can instead go to the Overlay line only, Gear's pop-up on another monitor, or a Windows notification.
    public class AlertRouter
    {
        public readonly List<GearAlert> Held = new List<GearAlert>();
        public GearAlert OverlayLine;   // the newest low-battery alert held during this game (for Overlay), null otherwise
        // returns what to show now
        public List<GearAlert> Route(IEnumerable<GearAlert> alerts, bool gameRunning)
        {
            return RouteWays(alerts, gameRunning, null).Where(r => r.Way == Way.Toast).Select(r => r.A).ToList();
        }
        // 1.3: during a game each alert goes the way the user chose (decide; null = hold everything, 1.2's behaviour):
        //   Hold - kept for after the game (a low battery also becomes Overlay's line); Overlay - Overlay's line only (not held);
        //   Popup / PopupSame / Toast - shown now by the caller. Outside a game everything is a Toast (a normal notification).
        public List<Routed> RouteWays(IEnumerable<GearAlert> alerts, bool gameRunning, Func<GearAlert, Way> decide)
        {
            var now = new List<Routed>();
            foreach (var a in alerts)
            {
                var w = !gameRunning ? Way.Toast : decide == null ? Way.Hold : decide(a);
                if (w == Way.Hold)
                {
                    Held.RemoveAll(x => x.Key == a.Key && (x.Kind == a.Kind || (x.Low && a.Low) || (IsCharge(x) && IsCharge(a))));
                    Held.Add(a);
                    if (a.Low) OverlayLine = a;
                }
                else if (w == Way.Overlay) OverlayLine = a;
                now.Add(new Routed { A = a, Way = w });
            }
            return now;
        }
        static bool IsCharge(GearAlert a) { return a.Kind == "charging" || a.Kind == "full" || a.Kind == "wired" || a.Kind == "wireless"; }
        // the game closed: what to show now (at most 3 toasts - more become one summary)
        public List<GearAlert> GameEnded(DateTime now)
        {
            OverlayLine = null;
            var all = Held.OrderBy(a => a.At).ToList(); Held.Clear();
            if (all.Count <= 3) return all;
            var low = all.Where(a => a.Low).ToList(); var keep = low.Take(2).ToList();
            var rest = all.Except(keep).ToList();
            keep.Add(new GearAlert { Key = "summary", Kind = "summary", Title = "While you played", Text = string.Join(" \u00B7 ", rest.Select(a => a.Title)), At = now });
            return keep;
        }
    }

    // each device's battery: a point when it changes, and at least every 10 minutes; %APPDATA%\HallowGear\history.json
    // 1.6: kept for 7 days (was 24 h), with a charging mark ([time, percent, 1]; an older Gear reads the first two and ignores it), and capped
    // so the file stays small: at most 2000 points per device (the oldest go first) and 24 devices (the one heard from longest ago goes)
    public class History
    {
        public const int KeepDays = 7, MaxPoints = 2000, MaxDevices = 24;
        public class Pt { public DateTime T; public int P; public bool C; }
        public readonly Dictionary<string, List<Pt>> Points = new Dictionary<string, List<Pt>>();
        public bool Dirty;
        public void Add(string key, int pct, DateTime t, bool charging = false)
        {
            List<Pt> l; if (!Points.TryGetValue(key, out l)) Points[key] = l = new List<Pt>();
            var last = l.LastOrDefault();
            if (last != null && last.P == pct && last.C == charging && (t - last.T).TotalMinutes < 10) return;
            if (last != null && t < last.T) return;
            l.Add(new Pt { T = t, P = Math.Max(0, Math.Min(100, pct)), C = charging }); Dirty = true;
            if (l.Count > MaxPoints) l.RemoveRange(0, l.Count - MaxPoints);
            // only this device's list is trimmed here (cheap: the list is in time order); the device cap only when a new device came
            int old = 0; while (old < l.Count && (t - l[old].T).TotalDays > KeepDays) old++; if (old > 0) l.RemoveRange(0, old);
            if (Points.Count > MaxDevices) foreach (var k in Points.Where(kv => kv.Key != key).OrderByDescending(kv => kv.Value.Count > 0 ? kv.Value[kv.Value.Count - 1].T : DateTime.MinValue).Skip(MaxDevices - 1).Select(kv => kv.Key).ToList()) Points.Remove(k);
        }
        public void Trim(DateTime now)
        {
            foreach (var l in Points.Values) { l.RemoveAll(p => (now - p.T).TotalDays > KeepDays); if (l.Count > MaxPoints) l.RemoveRange(0, l.Count - MaxPoints); }
            foreach (var k in Points.Where(kv => kv.Value.Count == 0).Select(kv => kv.Key).ToList()) Points.Remove(k);
            if (Points.Count > MaxDevices)
                foreach (var k in Points.OrderByDescending(kv => kv.Value[kv.Value.Count - 1].T).Skip(MaxDevices).Select(kv => kv.Key).ToList()) Points.Remove(k);
        }
        public List<Pt> For(string key) { List<Pt> l; return Points.TryGetValue(key, out l) ? l.ToList() : new List<Pt>(); }
        // the points from a time on, with the one just before it (so a graph's line starts at its left edge)
        public List<Pt> Since(string key, DateTime from)
        {
            List<Pt> l; if (!Points.TryGetValue(key, out l)) return new List<Pt>();
            int i = l.FindIndex(p => p.T >= from); if (i < 0) return l.Count > 0 ? new List<Pt> { l[l.Count - 1] } : new List<Pt>();
            return l.Skip(Math.Max(0, i - 1)).ToList();
        }
        public string ToJson()
        {
            var d = Points.ToDictionary(kv => kv.Key, kv => kv.Value.Select(p => p.C ? new object[] { p.T.ToString("yyyy-MM-ddTHH:mm:ss"), p.P, 1 } : new object[] { p.T.ToString("yyyy-MM-ddTHH:mm:ss"), p.P }).ToList());
            return new JavaScriptSerializer().Serialize(d);
        }
        public static History FromJson(string json, DateTime now)
        {
            var h = new History();
            try
            {
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json ?? "");
                if (d != null)
                    foreach (var kv in d)
                    {
                        var arr = kv.Value as System.Collections.ArrayList; if (arr == null) continue;
                        var l = new List<Pt>();
                        foreach (var o in arr)
                        {
                            var pair = o as System.Collections.ArrayList; DateTime t;
                            if (pair == null || pair.Count < 2 || !DateTime.TryParse(pair[0] as string, out t) || !(pair[1] is int)) continue;
                            l.Add(new Pt { T = t, P = Math.Max(0, Math.Min(100, (int)pair[1])), C = pair.Count > 2 && pair[2] is int && (int)pair[2] == 1 });   // 1.6: the charging mark
                        }
                        h.Points[kv.Key] = l.OrderBy(p => p.T).ToList();
                    }
            }
            catch { }
            h.Trim(now); return h;
        }
        public static string FilePath { get { return Path.Combine(GearSettings.Dir, "history.json"); } }
        public static History Load() { try { return File.Exists(FilePath) ? FromJson(File.ReadAllText(FilePath), DateTime.Now) : new History(); } catch { return new History(); } }
        public void Save()
        {
            if (GearSettings.Frozen) return;
            try
            {
                Directory.CreateDirectory(GearSettings.Dir); var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, ToJson(), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
                Dirty = false;
            }
            catch { }
        }
        // made-up history for --snap (1.6: a week): the mouse drains about 1.2% an hour and is charged at 15%, the headset drains faster
        // and sits on its base station, the earbuds drain over an evening - generated backwards from the levels the made-up gear shows now
        public static History Fake(DateTime now)
        {
            var h = new History();
            h.Points["mouse:pro x superlight 2"] = Sim(now, 64, false, 1.2, 45, 15, 0);
            h.Points["headset:astro a50"] = Sim(now, 100, false, 5.5, 32, 18, 2);
            h.Points["bt:0a1b2c3d4e01"] = Sim(now, 80, false, 9, 60, 20, 0);
            h.Points["bt:0a1b2c3d4e02"] = Sim(now, 45, false, 7, 38, 12, 0);
            return h;
        }
        // backwards from "now" at "level": discharging at drain %/h until it was full, before that charging at charge %/h from "low", and so on;
        // fullHours = how long it has sat full at the end; charging = it is charging now. A point every 10 minutes for 7 days.
        static List<Pt> Sim(DateTime now, int level, bool charging, double drain, double charge, int low, double fullHours)
        {
            var l = new List<Pt>(); double p = level; bool c = charging; double full = fullHours;
            for (int i = 0; i <= KeepDays * 144; i++)
            {
                var t = now.AddMinutes(-10 * i);
                l.Add(new Pt { T = t, P = (int)Math.Round(Math.Max(0, Math.Min(100, p))), C = c && p < 100 });
                if (full > 0) { full -= 1 / 6.0; if (full <= 0) c = true; continue; }
                double night = (t.Hour >= 1 && t.Hour < 8) ? 0.25 : 1;   // asleep at night: it barely drains
                if (c) { p -= charge / 6; if (p <= low) { p = low; c = false; } }
                else { p += drain * night / 6; if (p >= 100) { p = 100; c = true; } }
            }
            l.Reverse(); return l;
        }
    }
    static class DictExt
    {
        public static List<History.Pt> GetOrAdd(this Dictionary<string, List<History.Pt>> d, string k) { List<History.Pt> l; if (!d.TryGetValue(k, out l)) d[k] = l = new List<History.Pt>(); return l; }
    }
}
