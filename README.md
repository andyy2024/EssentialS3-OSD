<div align="center">

<img src="assets/icon.png" alt="Monitor Control Panel logo" width="110">

# Monitor Control Panel for Samsung Essential S3

![Version](https://img.shields.io/badge/version-1.1.0-2563eb?style=flat-square)
![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011-2563eb?style=flat-square)
[![License](https://img.shields.io/badge/license-MIT-2563eb?style=flat-square)](LICENSE)

A small Windows app to control a **Samsung Essential S3 24" (LS24F320GANXZA)** monitor from the PC:<br>
switch the screen between two PCs and change the picture settings without using the monitor's joystick.

[**Download**](https://github.com/andyy2024/EssentialS3-OSD/releases/latest/download/EssentialS3-OSD-Setup.exe) · [Compatibility](#compatibility) · [Settings](#settings) · [Monitor findings](docs/monitor-findings.md)

<br>

<img src="assets/demo.gif" alt="Tour of the panel: picture mode, brightness, advanced controls, monitor info and colors" width="360">

</div>

---
<div align="center">
  
### Why, you may ask?

*Doesn't the monitor already come with a joystick button on the back to launch a menu?*<br>
**Yes**, but using the joystick is super annoying, plus the plastic buttons feel fragile.

### How does it work?

To figure out how to talk to the monitor, we changed one option at a time in its menu<br>
and checked which hex code's value moved in the [monitor's DDC/CI interface](docs/monitor-findings.md). Now <br> 
the app just sends those same codes from the PC to the Monitor itself.

</div>

<br>

> [!IMPORTANT]
> **Made for that monitor and only tested on it.**
> It could work on other monitors that support DDC/CI, but that isn't tested.








## What it does

- Switches the screen to the other PC with `Ctrl+Alt+S` or from the tray icon. One PC is enough: it can also bring the
  screen back while the other PC is showing.
- Changes picture mode, brightness, contrast, sharpness, Eye Saver, color tone, white balance and screen ratio.
- Detects which HDMI input the PC is plugged into.
- In English and Spanish.
- It's small (under 100 KB once installed) and doesn't use the network.

## Compatibility

| Monitor | Status |
| --- | --- |
| **Samsung Essential S3 24" (LS24F320GANXZA)**, shown by Windows as *LS24F32xG* | Built for it and tested on it |
| Other Samsung monitors | Not tested. Input switching may work; picture controls may differ |
| Other brands | Not tested. Set your [input codes](#input-codes) first; don't count on the picture modes |

You need Windows 10 or 11 (tested on 11) and a monitor that supports **DDC/CI**, the control channel built into HDMI
and DisplayPort cables.

## Install

1. [Download `EssentialS3-OSD-Setup.exe`](https://github.com/andyy2024/EssentialS3-OSD/releases/latest/download/EssentialS3-OSD-Setup.exe) and open it.
2. Choose the language, and whether to install it **for all users** (recommended, asks for admin permission) or only for you.
3. When it finishes, the app's icon appears in the tray; check the `^` area if you don't see it.

Windows may warn you because the file isn't signed: click **More info** → **Run anyway**. You can also
[build it yourself](#build-from-source).

- **Update**: run the new installer. Your settings are kept.
- **Uninstall**: right-click the icon → **Uninstall...**, or Windows Settings → Apps → **Monitor Control Panel**.
- **Start with Windows**: on by default. To turn it off, right-click the icon. When it's installed for all users, this
  only changes your own profile.

## Use

| Action | Result |
| --- | --- |
| `Ctrl+Alt+S` | Switch to the other PC, or bring the screen back |
| Left-click the icon | Open the controls |
| Right-click the icon | Choose an input, change the language, open the settings or exit |
| Click the circle at the top right of the panel | Change the color, or choose light or dark |

The icon is **blue** while the monitor shows this PC and **gray** while it shows the other one. Controls that the
monitor has locked, for example while Eye Saver is on, are grayed out.

## Settings

Right-click the icon → **Settings...** opens `%APPDATA%\EssentialS3-OSD\settings.ini`. Save it and open the tray menu again to
apply the changes.

| Key | Default | Meaning |
| --- | --- | --- |
| `InputA` / `InputB` | `5` / `6` | The monitor's input codes (DDC/CI VCP `0x60`). |
| `LabelA` / `LabelB` | `HDMI 1` / `HDMI 2` | Names shown in the menu. |
| `Hotkey` | `Ctrl+Alt+S` | E.g. `Ctrl+Shift+F12`, `Win+Alt+1`. |
| `LeftClick` | `panel` | `panel` opens the controls; `switch` switches right away. |
| `Theme` | `auto` | `auto` (same as Windows), `light` or `dark`. |
| `Color` | `Blue` | `Blue`, `Purple`, `Pink`, `Red`, `Orange` or `Green`. |
| `Language` | `auto` | `auto` (the one chosen in the installer), `en` or `es`. |
| `StartWithWindows` | `yes` | `yes` or `no`. Only used when the app is installed for all users. |
| `ThisPcInput` | detected | The input this PC is connected to. |

### Input codes

| | HDMI 1 | HDMI 2 | DisplayPort 1 | DisplayPort 2 |
| --- | --- | --- | --- | --- |
| Samsung Essential S3 | `5` | `6` | - | - |
| DDC/CI standard | `17` | `18` | `15` | `16` |

## Troubleshooting

- **"The monitor isn't answering"**: if the monitor's menu has a **DDC/CI** option, turn it
  on (the Samsung S3 doesn't have one; it's always on). Some docks, adapters and KVM switches block DDC/CI.
- **The switch works but nothing happens on the second PC**: check that `InputA`/`InputB` match your
  monitor (see input codes above).
- **The hotkey doesn't work**: another program uses it. Pick a different one in Settings.
- **A box with "Eye Saver Mode / Source / Features" appears after every switch**: that's the monitor's own button guide,
  and [we found no way to turn it off](docs/monitor-findings.md#the-button-guide-popup).

## Build from source

The app is built with the C# compiler that comes with Windows, so there's nothing to install:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The result is `dist\EssentialS3-OSD.exe`. It runs from any folder, and `--panel` opens the controls right away.

To build the installer too, install [Inno Setup 6](https://jrsoftware.org/isinfo.php) and add `-Installer` to that command.

## Contributing

If you try it on another monitor, open an issue saying what works and what doesn't. The [findings document](docs/monitor-findings.md)
has the full code map and explains how to map a monitor with the scripts in [`tools/`](tools).

## License

[MIT](LICENSE)

---

<sub>Not affiliated with or endorsed by Samsung. Samsung is a trademark of Samsung Electronics Co., Ltd.</sub>
