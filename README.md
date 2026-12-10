# Screen Swap

Switch your monitor between two PCs from the PC itself: no reaching for the monitor's buttons.

Screen Swap is a tiny Windows tray app (≈20 KB, no install, no dependencies). It sends the monitor the
"change input" command over **DDC/CI**, the control channel built into HDMI and DisplayPort cables.

## How to use

- **Left-click** the tray icon, or press **Ctrl+Alt+S**, to switch the monitor to the other PC.
- **Right-click** for the menu: show a specific input, *Start with Windows*, *Settings...*, *Exit*.
- The icon shows the input this PC is plugged into. **Blue** = the monitor is showing this PC,
  **gray** = it's showing the other one.

Run it on **both PCs**. Each PC learns which input it's on automatically (the monitor tells it), so
"switch" always means "go to the other PC".

> Many monitors (Samsung included) only accept commands from the PC currently on screen.
> That's why it needs to run on both: you always switch from the PC you're looking at.

## Install

1. Download [`dist/ScreenSwap.exe`](dist/ScreenSwap.exe) and put it somewhere permanent
   (e.g. `C:\Users\<you>\Apps\ScreenSwap\`).
2. Run it. An icon appears in the tray (check the `^` overflow area).
3. Right-click → **Start with Windows** so it's always there.
4. Repeat on the other PC.

Windows SmartScreen may warn about an unknown app the first time, since the exe isn't signed.
You can build it yourself instead (see below).

## Settings

Right-click → **Settings...** opens `%APPDATA%\ScreenSwap\settings.ini`:

| Key | Default | Meaning |
| --- | --- | --- |
| `InputA` / `InputB` | `5` / `6` | The monitor's input codes (DDC/CI VCP `0x60`). |
| `LabelA` / `LabelB` | `HDMI 1` / `HDMI 2` | Names shown in the menu. |
| `Hotkey` | `Ctrl+Alt+S` | E.g. `Ctrl+Shift+F12`, `Win+Alt+1`. |
| `ThisPcInput` | learned | The input this PC is connected to. |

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
  finding input codes or other controls.

## Troubleshooting

- **"The monitor isn't answering"**: turn on **DDC/CI** in the monitor's on-screen menu
  (on Samsung it's usually under *System*). Some docks, adapters and KVM switches block DDC/CI.
- **The switch works but nothing happens on the second PC**: check that `InputA`/`InputB` match your
  monitor (see input codes above).
- **The hotkey doesn't work**: another program uses it. Pick a different one in Settings.
