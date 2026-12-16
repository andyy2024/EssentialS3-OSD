# What the monitor's DDC/CI interface can do

Findings from mapping a **Samsung Essential S3 24" (LS24F320GANXZA)** setting by setting. Windows shows this
monitor as *LS24F32xG*; its firmware was M-F3200SCZZ-1004.0. Other models and firmware versions may differ.

**DDC/CI** is the control channel built into HDMI and DisplayPort cables. Each setting has a *VCP code*
(such as `0x10` for brightness) that the PC can read and sometimes write.

- [How it was mapped](#how-it-was-mapped)
- [Code map](#code-map)
- [How settings affect each other](#how-settings-affect-each-other)
- [Two PCs on one monitor](#two-pcs-on-one-monitor)
- [What can't be controlled](#what-cant-be-controlled)
- [The button guide popup](#the-button-guide-popup)
- [Unidentified codes](#unidentified-codes)

## How it was mapped

One setting at a time: snapshot every code, change **one** thing in the monitor's own menu, snapshot again and see
what moved. Then write the code from the PC and check that the monitor follows. The scripts are in [`tools/`](../tools):

| Script | What it does |
| --- | --- |
| `vcp-scan.ps1` | Lists every code the monitor answers (read-only). |
| `vcp-diff.ps1` | Takes a snapshot and shows what changed since the last one. |
| `vcp.ps1 -Code 0x10 [-Value 30]` | Reads or writes one setting. |

> [!WARNING]
> Don't write to codes you haven't identified unless you accept the risk. The manufacturer's range (`0xE0` and up)
> may include service functions, and not everything can be undone by writing the old value back.

## Code map

### Read and write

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

### Read-only

The monitor ignores writes to these.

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

`0xC9` should be the firmware version, but it always reads 1.

## How settings affect each other

- A setting the monitor has greyed out reads as **253**.
- **Eye Saver** locks Picture Mode, Brightness, Color Tone and White Balance, and applies its own Contrast and
  Sharpness until it's turned off. White Balance doesn't read 253 while locked, so software has to work it out.
- **Save Energy** locks Brightness.
- Each **Picture Mode** keeps its own brightness, contrast, sharpness, color tone and white balance.
- In **AV mode**, Picture Mode has another list, and `0x2D` follows its order: Dynamic 0, Standard 1, Eco 2, Movie 3,
  Game Standard 4, RPG 5, RTS 6, FPS 7, Sports 8, Original 9, Custom 10. Only Eco and Game Standard were tested; the
  rest is inferred from the order.
- `0xDC` (the standard's "display mode") mirrors Picture Mode in PC mode but ignores writes. Use `0x2D`.

## Two PCs on one monitor

- The monitor answers **both** PCs, including the one that isn't on screen. So one PC can switch the input in both
  directions and change the picture while the other one is showing.
- This also means that "the monitor answers" doesn't mean "the monitor is showing this PC". Compare `0x60` with the
  port the PC is plugged into.
- That port is in the monitor's EDID, which is different on each input: the HDMI vendor block holds a physical
  address of `1.0.0.0` on HDMI 1 and `2.0.0.0` on HDMI 2.
- The monitor doesn't answer for 1-3 seconds while it changes inputs, nor while Self Diagnosis shows its test picture.
  Retry before reporting an error.
- DDC/CI doesn't work from an SSH session on Windows: it runs in a session with no monitors. The registry copy of the
  EDID can still be read.

## What can't be controlled

These menu settings don't show up in any code:

- **Picture:** Color, Tint (blind writes to `0x8A` and `0x90` are ignored too), Contrast Enhancer, Gamma, Shadow Detail,
  Color Space, Dynamic Brightness, Black Level, Response Time.
- **OnScreen Display:** Transparency, Position, Display Time Info.
- **System:** the Off Timer and Eco Timer switches, Auto Source Switch, Key Repeat Time, Accessibility, Setup Custom Key.
- **Support:** this menu has no settings. Reset All wasn't tested.

## The button guide popup

The box with *Eye Saver Mode / Source / Features* appears in the bottom right corner after every input change. It also
appears when Windows changes the display mode, such as when a game goes full screen, even if the resolution and refresh
rate that reach the monitor stay the same.

**No way to turn it off was found.** None of these made a difference:

| Tried | Result |
| --- | --- |
| `0xCA` (the standard's switch for on-screen menus) | accepts "off" and keeps it, but the popup still appears |
| `0xE5`, `0xF2` on | no difference |
| `0x2F` at minimum | no difference |
| `0x2B` | ignores writes |
| Display Time at 5 sec in the monitor's menu | no difference |

For games, **borderless** mode avoids it, because the display mode doesn't change.

## Unidentified codes

Tested one at a time in the Original picture mode, always inside the range the monitor reports. The first three rows
were checked by eye at both extremes with a test picture.

| Code | Range | Result |
| --- | --- | --- |
| `0x2F` | 0-10 | Writable, no visible effect. Locked in the Entertain and Graphic picture modes. |
| `0x0D` | 0-6 | Writable, no visible effect. Goes back to 3 on every display mode change. |
| `0x0F` | 0-6 | Same as `0x0D`. |
| `0xE5`, `0xF2` | 0-1 | Writable, purpose unknown. |
| `0x62` | 0-100 | Writable. It's the standard's volume code. |
| `0x2B`, `0x2E`, `0x0C` | | Ignore writes. |
| `0xEA`, `0xEB`, `0xEC`, `0xFC`, `0xFD`, `0xFE` | | Readable. Writing wasn't tested, on purpose. |
