# Screen Swap

Switch your monitor between two PCs from the PC itself: no reaching for the monitor's buttons.
Also controls the monitor's picture settings (picture mode, brightness, contrast, sharpness, Eye Saver,
color tone, white balance, screen ratio) from a small pop-up panel.

Screen Swap is a tiny Windows tray app (under 100 KB, no install, no dependencies). It sends the monitor the
"change input" command over **DDC/CI**, the control channel built into HDMI and DisplayPort cables.

<img src="assets/panel.png" alt="Screen Swap panel" width="320" align="right">

## How to use

- Press **Ctrl+Alt+S** anywhere to switch the monitor to the other PC.
- **Left-click** the tray icon to open the monitor controls:
  - **Switch** button
  - **Picture mode** (Eco, Game Standard, FPS, Custom, ...)
  - **Brightness**, **Contrast** and **Sharpness** sliders (drag, mouse wheel or arrow keys)
  - **Eye Saver**: Off / Low / High
  - **Color tone**: Cool / Standard / Warm 1 / Warm 2
  - **Advanced**: Red / Green / Blue white balance and screen ratio
  - **Monitor info**: model, resolution, panel type, control chip and DDC/CI version
  - Settings the monitor locks (e.g. while Eye Saver is on) are greyed out, as in its own menu.
- **Right-click** for the menu: switch, monitor controls, show a specific input, *Start with Windows*,
  *Settings...*, *Exit*.
- The icon shows the input this PC is plugged into. **Blue** = the monitor is showing this PC,
  **gray** = it's showing the other one.

The app detects which HDMI port this PC is plugged into from the monitor's identification data (EDID).

**One PC or both?** On the Samsung S3, one is enough to switch in both directions: the monitor also obeys the
PC that isn't on screen, so it can bring the screen back. Install it on both if you want the shortcut on each.
Other monitors may ignore the hidden PC, and then it has to run on both.

## Install

1. Download [`dist/ScreenSwap.exe`](dist/ScreenSwap.exe) and put it somewhere permanent
   (e.g. `C:\Users\<you>\Apps\ScreenSwap\`).
2. Run it. An icon appears in the tray (check the `^` overflow area).
3. Right-click → **Start with Windows** so it's always there.
4. Optional: repeat on the other PC.

Windows SmartScreen may warn about an unknown app the first time, since the exe isn't signed.
You can build it yourself instead (see below).

## Settings

Right-click → **Settings...** opens `%APPDATA%\ScreenSwap\settings.ini`:

| Key | Default | Meaning |
| --- | --- | --- |
| `InputA` / `InputB` | `5` / `6` | The monitor's input codes (DDC/CI VCP `0x60`). |
| `LabelA` / `LabelB` | `HDMI 1` / `HDMI 2` | Names shown in the menu. |
| `Hotkey` | `Ctrl+Alt+S` | E.g. `Ctrl+Shift+F12`, `Win+Alt+1`. |
| `LeftClick` | `panel` | `panel` opens the controls; `switch` switches right away. |
| `ThisPcInput` | detected | The input this PC is connected to. |

Save the file and open the tray menu again to apply.

**Input codes:** Samsung monitors use `5` = HDMI 1 and `6` = HDMI 2. Most other brands follow the
standard: `17` = HDMI 1, `18` = HDMI 2, `15` = DisplayPort 1, `16` = DisplayPort 2.

## Build from source

Uses the C# compiler that ships with Windows (.NET Framework 4.x), so there's nothing to install:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Output: `dist\ScreenSwap.exe`.

Other tools:
- `tools\make-icon.ps1` regenerates `assets\icon.ico` (the app icon is drawn in code).
- `tools\vcp-scan.ps1` lists every DDC/CI setting your monitor answers (read-only), useful for
  finding input codes or other controls. Change a setting in the monitor's menu, scan again, and compare
  to find which code it is.
- `tools\vcp-diff.ps1` snapshots all values and shows what changed since the last run. This is how the
  codes below were mapped: change **one** setting in the monitor's menu, run it, repeat.
- `tools\vcp.ps1 -Code 0x10 [-Value 30]` reads or writes one setting.
- `ScreenSwap.exe --panel` opens the controls on startup (e.g. for a desktop shortcut).

## DDC/CI codes used

Mapped on a **Samsung S3 24" (LS24F320GANXZA, which Windows shows as LS24F32xG)**. Other monitors will differ.

**Read and write:**

| Menu setting | Code | Values |
| --- | --- | --- |
| Source | `0x60` | HDMI 1 = 5, HDMI 2 = 6 |
| Picture Mode | `0x2D` | Entertain 0, Graphic 1, Eco 2, Game Standard 3, RPG 4, RTS 5, FPS 6, Sports 7, Original 8, Custom 9 |
| Brightness | `0x10` | 0–50 |
| Contrast | `0x12` | 0–50 |
| Sharpness | `0x87` | 0–20 |
| Color Tone | `0x14` | Cool 0, Standard 1, Warm 1 = 2, Warm 2 = 3 |
| White Balance R / G / B | `0x16` / `0x18` / `0x1A` | 0–100 (= menu -50…+50) |
| Eye Saver Mode | `0x0A` | Off 0, Low 1, High 2 |
| Screen Ratio | `0xDB` | Auto 0, Wide 1 |
| Language | `0xCC` | DDC/CI standard values: English 2, Spanish 10, ... |

**Read-only** (the monitor ignores writes):

| Menu setting | Code | Values |
| --- | --- | --- |
| Display Time | `0x23` | 5 sec 0, 10 sec 1, 20 sec 2, 200 sec 3 |
| Save Energy | `0xF7` | Off 0, On 1 |
| Off Timer Plus > Turn Off After | `0x25` | hours, up to 23 |
| PC/AV Mode | `0xE4` | PC 0, AV 1 (for the input on screen) |
| Power LED On | `0x2C` | Working 0, Stand-by 1 |
| (panel type) | `0xB6` | 3 = LCD |
| (control chip) | `0xC8` | 5 = MStar |
| (DDC/CI version) | `0xDF` | 512 = 2.0 |

Notes:
- A setting the monitor has greyed out reads as **253**.
- **Eye Saver** locks Picture Mode, Brightness, Color Tone and White Balance (White Balance doesn't read 253,
  so the app locks it itself), and applies its own Contrast and Sharpness until it's turned off.
- **Save Energy** locks Brightness.
- In **AV mode**, Picture Mode has another list, and `0x2D` follows its order: Dynamic 0, Standard 1, Eco 2, Movie 3,
  Game Standard 4, RPG 5, RTS 6, FPS 7, Sports 8, Original 9, Custom 10. Only Eco and Game Standard were tested;
  the rest is inferred from the order.
- Each **Picture Mode** keeps its own brightness, contrast, sharpness, color tone and white balance.
- `0xDC` (standard "display mode") mirrors Picture Mode but **ignores writes**; `0x2D` works both ways.
- **Not exposed** over DDC/CI: Color, Tint (even blind writes to `0x8A`/`0x90` are ignored), Contrast Enhancer,
  Gamma, Shadow Detail, Color Space, Dynamic Brightness, Black Level, Response Time, menu Transparency and
  Position, Display Time Info, the Off Timer and Eco Timer switches, Auto Source Switch, Key Repeat Time,
  Accessibility, Setup Custom Key.
- The **Support** menu has no settings. `0xC9` should be the firmware version but always reads 1. During Self
  Diagnosis's test picture, and for 1-3 seconds while changing inputs, the monitor doesn't answer at all.
- `0x2F` (locked in Entertain and Graphic) is unidentified: nothing in the Picture, OnScreen Display or System
  menus moves it.

## Troubleshooting

- **"The monitor isn't answering"**: if the monitor's menu has a **DDC/CI** option, turn it
  on (the Samsung S3 doesn't have one; it's always on). Some docks, adapters and KVM switches block DDC/CI.
- **The switch works but nothing happens on the second PC**: check that `InputA`/`InputB` match your
  monitor (see input codes above).
- **The hotkey doesn't work**: another program uses it. Pick a different one in Settings.
