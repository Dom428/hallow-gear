﻿HALLOW GEAR - battery and charging of your Logitech gear and Bluetooth devices

A card for each piece of gear - a LIGHTSPEED mouse, an ASTRO A50 (Gen 5) headset, a Logitech
keyboard, Bluetooth earbuds / headsets / controllers - with its battery, charging / full / on
battery / wired / wireless / asleep, the time left and a week of history. It only READS: it can't change any
setting on your gear.

HOW TO INSTALL
1. Right-click the zip > Properties > tick "Unblock" > OK
2. Right-click the zip > Extract All
3. Double-click INSTALL.bat (no admin needed)

WHAT IT DOES
- Mouse (through its LIGHTSPEED receiver): name, battery %, charging / full / discharging,
  asleep, and "wired (charging)" when it's on its USB cable. Logitech HID++ 2.0 (read-only).
- ASTRO A50 (Gen 5): battery % and docked / charging, from the base station's battery question
  documented by the open-source HeadsetControl project. It can't tell whether the headset itself
  is switched on; the A50 X isn't supported.
- Wired keyboard (G713): present and wired.
- Alerts: low battery at 20% and 10% (configurable, once per discharge), charging started,
  fully charged, switched to wired / wireless (off by default).
- While you game, you choose what each alert does: wait until you're done, a quiet line in
  Hallow Overlay, Gear's own pop-up on another monitor (it never takes focus from the game), or
  a Windows notification anyway. During a game the mouse is asked for its battery at most once
  (when Gear starts; your choice) - otherwise Hallow Gear only listens to what it sends by
  itself.
- Runs next to Logitech G HUB. Checks every minute (every 5 min on battery power) and when gear
  is plugged in or out.
- Hallow family: Hallow Hub's tray menu, the Hallow accent, light and dark mode, status for
  Hallow Overlay, optional start at sign-in.

GOOD TO KNOW
- Every message it can send is on a fixed read-only list (battery, name, "are you there?",
  and the receiver's own list of what is paired).
  Nothing that changes DPI, lighting, profiles, pairing or sound can even be built.
- Notifications are Windows notifications: allow them for Hallow Gear (or Hallow Hub) in
  Settings > System > Notifications.
- Nothing is sent anywhere. History (7 days) and crash reports stay on this PC.
- Firmware updates are left to G HUB on purpose: Hallow Gear never writes to a device.
- Not supported: other brands' 2.4 GHz dongles (Razer, SteelSeries, Corsair...), the A50 Gen 4
  and the A50 X.

WHAT'S NEW IN 1.8
- A new look: neutral black or clean white, rounder corners, the pages as icons in a slim
  bar on the left (hover for the name).

WHAT'S NEW IN 1.7
- Switches, tabs and option buttons work for screen readers and other accessibility tools (before, they only looked switched: nothing was saved).

WHAT'S NEW IN 1.6
- Time left: each card says how long the battery should last at the rate it has been
  dropping ("About 6 h left at this rate"), and "Full in ~40 min" while it charges. An
  estimate from Gear's own history.
- Battery history: "History" on a card (or H) shows the last day or the last week, with
  charging in green and the low level as a dashed line. Kept 7 days in a small file.
- Low-battery alerts per device: Settings > Per device > Low at - a level of its own for each
  device (still once per discharge, still quiet during games).
- Optional tray icon per device: its level as a number over a small battery, next to the
  clock (Settings > Per device > Tray icon).
- Keys: F5 refresh, Ctrl+1/2/3 pages, H histories, Esc closes them.

WHAT'S NEW IN 1.5
- Charging state for some Bluetooth devices: a Bluetooth LE device that reports Battery Level
  Status (0x2BED) shows charging, not charging or fully charged on its card, like wired gear.
  Only some devices report it - most don't, and their cards stay as before. Gear only reads
  it (nothing is written, subscribed to, paired or connected).

WHAT'S NEW IN 1.4
- A cleaner, calmer look matching Hallow Hub: text tabs on top, calm cards without outlines,
  the battery as a slim bar with the charging state next to the name, quiet choice chips in
  Settings, a calmer pop-up while you game, slim scroll bars - in light and dark mode.
  Everything works as before.

WHAT'S NEW IN 1.3.2
- Percentages read 45% instead of 45 %.

WHAT'S NEW IN 1.3.1
- Your mouse shows up even when Hallow Gear starts during a game. Before, a mouse Gear hadn't
  read yet had no card until it happened to send a battery report by itself. Now Gear asks the
  receiver what is paired (a question the receiver answers itself - nothing goes to the mouse)
  and shows the card at once: "PRO X 2 - waiting for its battery report (game running)".
- One gentle battery question when Gear starts, even during a game (1-2 tiny messages), then it
  only listens again. Settings > While I'm gaming > Ask the mouse for its battery: once when
  Gear starts (default), every 5 min, or never.
- Gear remembers your gear between restarts (devices.json in its data folder) and shows every
  device straight away as "last known: 66% - 12 min ago" until fresh data arrives.

WHAT'S NEW IN 1.3
- Settings > While I'm gaming: for each kind of alert (low, very low, charging, fully charged,
  wired / wireless) choose Hold until after the game, Overlay line only, Pop-up on another
  monitor, or Windows notification anyway. By default a very low battery is a pop-up on the
  monitor without the game; everything else waits until the game closes, as before.
- The pop-up is Hallow Gear's own small notification with the device icon. It never takes focus
  from the game and has no taskbar button; click it to dismiss it. Pick the monitor (or "the one
  without the game"; Identify shows each screen's number), the corner and how long it stays.
  With one monitor it falls back to the Overlay line (your choice).
- Sound: Windows' sound, the Hallow sound or silent outside games; silent, a quiet Hallow
  sound or Windows' sound during games. Hallow Gear never changes the game's or Windows'
  volume - its own sound is made quieter before it plays.
- Per device: switch a device's alerts off, or give it its own game behaviour.

WHAT'S NEW IN 1.2.2
- Hallow Remote and Hallow Hub can ask Hallow Gear to check the batteries now (at most once
  every 30 seconds, and never during a game).
- The battery alert Hallow Overlay reads names a Bluetooth device by an id that can't be turned
  back into its Bluetooth address.

WHAT'S NEW IN 1.2.1
- Device-icon notifications now work from the first one: before Gear had shown any, Windows
  didn't know it yet, so 1.2 used the tray balloon instead.

WHAT'S NEW IN 1.2
- Notifications show the device's icon: mouse, headset, keyboard, earbuds, controller - red
  with a low-battery mark when it's low, green with a bolt when it's charging or full. They're
  real Windows notifications (Gear gives its own Start menu shortcut the ID Windows needs);
  click one to open Hallow Gear on that device. Without it, the tray balloon shows the icon.
- The device cards use the same icons; earbuds have an icon of their own.
- Unchanged: nothing pops up during a game, and the alert texts are the same.

WHAT'S NEW IN 1.1
- Bluetooth batteries: every paired Bluetooth device that tells Windows its battery (earbuds,
  headsets, controllers, keyboards, mice) gets a card with its battery, connected / not
  connected and when it was last seen. Read from what Windows already knows, at most every
  5 minutes and never during a game; nothing is paired, connected or changed. Charging isn't
  shown for most Bluetooth devices (they don't report it; since 1.5 the few LE devices with
  Battery Level Status do show it). Low battery alerts work the same way.
- Settings > Bluetooth devices: switch it off, hide a device, or turn its alerts off.
- Other Logitech devices: a wireless keyboard or a second mouse on any LIGHTSPEED, Unifying
  or Bolt receiver slot, and Logitech devices on their own cable or on Bluetooth, get cards too.

WHAT'S NEW IN 1.0.1
- A mouse that has gone to sleep now shows as "Asleep" (with its last battery reading), not
  "Not connected".

WHAT'S NEW IN 1.0
- The first version: your mouse, headset and keyboard's battery and charging, alerts that wait
  for your game to end, a 24-hour history, and the family link.

CREDITS
Logitech HID++ 2.0: Logitech's documents, Solaar and Linux's hid-logitech-hidpp.
ASTRO A50 Gen 5 battery query: HeadsetControl (https://github.com/Sapd/HeadsetControl).
Icons: Font Awesome Free 7.3.1 by Fonticons, Inc. (https://fontawesome.com), licensed CC BY 4.0 -
see FontAwesome-LICENSE.txt. Not affiliated with Logitech.
