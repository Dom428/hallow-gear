// Hallow Gear 1.5 tests: Bluetooth charging state from Battery Level Status (0x2BED). Only made-up bytes and made-up devices -
// no Bluetooth, no HID device, no registry, nothing on the network.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowGear.Tests
{
    public static partial class Run
    {
        static void BtStatusTests()
        {
            // ---- parsing (flags byte, then Power State as a little-endian uint16, then the flagged fields)
            Ok(BtStatus.Characteristic == new Guid("00002bed-0000-1000-8000-00805f9b34fb"), "Battery Level Status is the 16-bit UUID 0x2BED");
            var p = BtStatus.Parse(B("02 23 02 2D"));
            Ok(p != null && p.Known && p.Charging && !p.Full && p.External && p.BatteryPresent && p.Level == 45 && p.Word == "charging", "battery present, wired power, charging (constant current), level 45%: charging");
            p = BtStatus.Parse(B("00 41 00"));
            Ok(p != null && p.Known && !p.Charging && !p.Full && !p.External && p.Level == null && p.Word == "not-charging", "discharging (active), no external power, no level: not charging");
            p = BtStatus.Parse(B("00 61 00"));
            Ok(p != null && p.Known && !p.Charging && !p.Full && p.Word == "not-charging", "discharging (inactive), no power: not charging");
            p = BtStatus.Parse(B("00 23 08"));
            Ok(p != null && p.Known && p.Full && !p.Charging && p.Word == "full", "charging type 'float' (topped up only): fully charged");
            p = BtStatus.Parse(B("02 63 00 64"));
            Ok(p != null && p.Known && p.Full && !p.Charging && p.External && p.Level == 100, "wired power, not charging, level 100%: fully charged");
            p = BtStatus.Parse(B("02 63 00 50"));
            Ok(p != null && p.Known && !p.Full && !p.Charging && p.External && p.Level == 80, "wired power, not charging, level 80%: not charging (not full)");
            p = BtStatus.Parse(B("00 43 00"));
            Ok(p != null && !p.Full && BtStatus.Parse(B("00 43 00"), 100).Full && !BtStatus.Parse(B("00 43 00"), 99).Full && !BtStatus.Parse(B("00 43 00"), 250).Full, "no level in the status: the Battery Level (0x2A19) read alongside decides full (100% yes, 99% / 250 no)");
            p = BtStatus.Parse(B("00 41 00"), 100);
            Ok(p.Known && !p.Full && !p.Charging, "not charging at 100% without external power: not charging (on battery), not 'full'");
            p = BtStatus.Parse(B("00 29 00"));
            Ok(p != null && p.External && p.Charging, "wireless power source connected (a charging pad), charging: charging, external power");
            p = BtStatus.Parse(B("00 45 00"));
            Ok(p != null && !p.External && p.Known, "external power 'unknown' (2) is not counted as connected");
            p = BtStatus.Parse(B("00 21 0A"));
            Ok(p != null && p.Charging && !p.Full, "charging type RFU (5): still charging");
            p = BtStatus.Parse(B("00 21 70"));
            Ok(p != null && p.Charging, "charging fault bits set: the charge state still decides (charging)");
            // unknown / no battery: not known (the card stays as before 1.5)
            p = BtStatus.Parse(B("00 03 00"));
            Ok(p != null && !p.Known && !p.Charging && !p.Full && p.External && p.Word == "unknown", "charge state unknown (0): not known");
            p = BtStatus.Parse(B("02 22 00 32"));
            Ok(p != null && !p.Known && !p.BatteryPresent && !p.Charging && p.Level == 50, "battery not present: not known (even with the charging bits set)");
            // the flagged fields
            p = BtStatus.Parse(B("03 41 00 34 12 32"));
            Ok(p != null && p.Known && p.Level == 50, "identifier (0x1234) then level: 50%");
            p = BtStatus.Parse(B("07 41 00 34 12 32 01"));
            Ok(p != null && p.Level == 50, "identifier, level and additional status: 50%");
            p = BtStatus.Parse(B("06 41 00 4B 00"));
            Ok(p != null && p.Level == 75, "level and additional status, no identifier: 75%");
            p = BtStatus.Parse(B("01 41 00 34 12"));
            Ok(p != null && p.Level == null && p.Known, "identifier only: no level");
            // short and odd payloads
            Ok(BtStatus.Parse(null) == null && BtStatus.Parse(new byte[0]) == null && BtStatus.Parse(B("02")) == null && BtStatus.Parse(B("02 23")) == null, "null / empty / 1 byte / 2 bytes: nothing (null)");
            p = BtStatus.Parse(B("02 41 00"));
            Ok(p != null && p.Known && p.Level == null, "level flagged but cut off: no level, the state still read");
            p = BtStatus.Parse(B("03 41 00 34"));
            Ok(p != null && p.Known && p.Level == null, "identifier flagged but cut off (1 of 2 bytes): no level is read from the wrong byte");
            p = BtStatus.Parse(B("03 41 00 34 12"));
            Ok(p != null && p.Level == null, "identifier present, level flagged but missing: no level");
            p = BtStatus.Parse(B("02 41 00 C8"));
            Ok(p != null && p.Level == null && p.Known, "a level above 100 (200): ignored");
            p = BtStatus.Parse(B("02 63 00 65"), 100);
            Ok(p != null && p.Level == null && p.Full, "a level of 101 in the status is ignored; the 0x2A19 level (100%) is used instead");
            p = BtStatus.Parse(B("F8 41 00"));
            Ok(p != null && p.Known && p.Level == null, "RFU flag bits (3-7) are ignored");
            p = BtStatus.Parse(B("02 23 02 2D FF FF FF FF"));
            Ok(p != null && p.Charging && p.Level == 45, "extra trailing bytes are ignored");
            p = BtStatus.Parse(B("02 23 82 2D"));
            Ok(p != null && p.Charging && p.Level == 45, "the RFU bit 15 is ignored");
            // every flags byte x every power state, lengths 0-7, and random bytes: never throws, level only 0..100
            int bad = 0, total = 0; var rnd = new Random(1505);
            for (int f = 0; f < 256; f++)
                for (int ps = 0; ps < 65536; ps += 7)
                    for (int len = 0; len <= 7; len++)
                    {
                        var v = new byte[len]; if (len > 0) v[0] = (byte)f; if (len > 1) v[1] = (byte)ps; if (len > 2) v[2] = (byte)(ps >> 8);
                        for (int i = 3; i < len; i++) v[i] = (byte)rnd.Next(256);
                        total++;
                        try
                        {
                            var q = BtStatus.Parse(v, rnd.Next(-5, 300));
                            if (len < 3 && q != null) bad++;
                            if (q != null && (q.Level.HasValue && (q.Level < 0 || q.Level > 100) || (q.Charging && q.Full) || (!q.Known && (q.Charging || q.Full)))) bad++;
                        }
                        catch { bad++; }
                    }
            Ok(bad == 0, "every flags byte x " + (65536 / 7 + 1) + " power states x lengths 0-7 (" + total + " values): no exception, null under 3 bytes, level 0-100, never charging and full at once");

            // ---- the card
            var now = new DateTime(2026, 12, 22, 12, 0, 0);
            Func<string, BtEntry> Pad = hex => new BtEntry { Address = "c1d2e3f4a5b6", Name = "Xbox Wireless Controller", Kind = "controller", Le = true, Connected = true, Battery = 45, Source = hex == null ? BtProto.GattSource : BtProto.GattSource + " + " + BtStatus.SourceText, Power = hex == null ? null : BtStatus.Parse(B(hex), 45) };
            var d = BtProto.ToDevice(Pad("02 23 02 2D"), null, now);
            Ok(d.Charging && !d.Full && d.External && d.PowerKnown && d.State == "charging" && d.StateLabel == "Charging \u00B7 Bluetooth", "a controller reporting 0x2BED charging: state charging, 'Charging \u00B7 Bluetooth'");
            d = BtProto.ToDevice(new BtEntry { Address = "c1", Name = "Pad", Kind = "controller", Le = true, Connected = true, Battery = 100, Power = BtStatus.Parse(B("00 23 08"), 100) }, null, now);
            Ok(d.Full && !d.Charging && d.State == "full" && d.StateLabel == "Fully charged \u00B7 Bluetooth", "...float charging: 'Fully charged \u00B7 Bluetooth'");
            d = BtProto.ToDevice(Pad("00 41 00"), null, now);
            Ok(!d.Charging && !d.Full && d.PowerKnown && d.State == "on-battery" && d.StateLabel == "Not charging \u00B7 Bluetooth", "...discharging: 'Not charging \u00B7 Bluetooth' (state on-battery for Overlay)");
            d = BtProto.ToDevice(Pad(null), null, now);
            Ok(!d.Charging && !d.Full && !d.PowerKnown && d.StateLabel == "Connected \u00B7 Bluetooth", "no 0x2BED: as before 1.5 ('Connected \u00B7 Bluetooth', never charging)");
            d = BtProto.ToDevice(Pad("00 03 00"), null, now);
            Ok(!d.Charging && !d.PowerKnown && d.StateLabel == "Connected \u00B7 Bluetooth", "0x2BED with an unknown charge state: as before 1.5");
            var away = Pad("02 23 02 2D"); away.Connected = false;
            d = BtProto.ToDevice(away, null, now);
            Ok(!d.Charging && !d.PowerKnown && d.State == "not-connected" && d.StateLabel == "Not connected", "not connected: an earlier 'charging' is not shown");
            var noLevel = new BtEntry { Address = "c2", Name = "Pad", Kind = "controller", Le = true, Connected = true, Power = BtStatus.Parse(B("02 23 02 3C")) };
            d = BtProto.ToDevice(noLevel, null, now);
            Ok(d != null && d.Battery == 60 && d.Charging && d.Source == BtStatus.SourceText && noLevel.Battery == null, "no Battery Level read but the status carries one: 60% from the status (the entry itself isn't changed)");
            Ok((bool)Controller.DeviceJson(BtProto.ToDevice(Pad("02 23 02 2D"), null, now))["charging"] && Controller.DeviceJson(BtProto.ToDevice(Pad("02 23 02 2D"), null, now))["state"] as string == "charging", "status.json: a charging Bluetooth device says charging / state charging");

            // ---- a percentage heard by notification keeps the 0x2BED state; a full reading (HID++) still replaces it
            d = BtProto.ToDevice(Pad("02 23 02 2D"), null, now);
            d.Apply(new BatteryReading { Percent = 47, Source = BtProto.GattSource, LevelOnly = true }, now.AddMinutes(1));
            Ok(d.Battery == 47 && d.Charging && d.PowerKnown && d.Source.Contains("0x2BED"), "a Battery Level notification (47%) keeps 'charging' and the source");
            var plain = BtProto.ToDevice(Pad(null), null, now);
            plain.Apply(new BatteryReading { Percent = 44, Source = BtProto.GattSource, LevelOnly = true }, now.AddMinutes(1));
            Ok(plain.Battery == 44 && !plain.Charging && plain.Source == BtProto.GattSource, "...a device without 0x2BED: as before (source = Battery Service)");
            var mouse = new GearDevice { Key = "mouse:x", Kind = "mouse", Name = "X", Charging = true };
            mouse.Apply(new BatteryReading { Percent = 50, Source = "HID++ Unified Battery (0x1004)" }, now);
            Ok(!mouse.Charging && mouse.Battery == 50, "a HID++ reading still sets the state (not charging)");

            // ---- alerts: the same rules as wired gear
            var r = new AlertRules(); var a = new BatteryAlerts();
            var pad = BtProto.ToDevice(Pad("00 41 00"), null, now); pad.Battery = 30;
            Ok(a.Update(pad, r, now).Count == 0, "Bluetooth, not charging at 30%: no alert");
            var chg = BtProto.ToDevice(Pad("02 23 02 1E"), null, now); chg.Battery = 30;
            var al = a.Update(chg, r, now);
            Ok(al.Count == 1 && al[0].Kind == "charging" && al[0].Title == "Controller is charging", "...starts charging (0x2BED): 'Controller is charging'");
            var full = BtProto.ToDevice(new BtEntry { Address = "c1d2e3f4a5b6", Name = "Xbox Wireless Controller", Kind = "controller", Le = true, Connected = true, Battery = 100, Power = BtStatus.Parse(B("00 23 08")) }, null, now);
            al = a.Update(full, r, now);
            Ok(al.Count == 1 && al[0].Kind == "full", "...float: 'fully charged' alert");
            var low = BtProto.ToDevice(Pad("02 23 02 0A"), null, now); low.Battery = 10;
            Ok(new BatteryAlerts().Update(low, r, now).Count == 0, "charging at 10%: no low-battery alert (as for wired gear)");

            // ---- the made-up devices for --snap / tests are unchanged unless a status is given
            var fb = new FakeBtSource();
            Ok(fb.Read().All(e => e.Power == null), "made-up Bluetooth devices carry no 0x2BED status by default");
            fb.Entries[1].Power = BtStatus.Parse(B("02 23 02 2D"));
            Ok(fb.Read()[1].Power != null && fb.Read()[1].Power.Charging, "...a status given to one is copied by each read");
        }
    }
}
