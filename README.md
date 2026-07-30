# G435 Battery Tray

A tiny Windows tray app that shows **Logitech G435** LIGHTSPEED battery percentage.

G HUB does not expose G435 battery level (official check is the power-button LED). This fills that gap with a simple icon, tooltip, and optional “start with Windows”.

> **Not affiliated with Logitech.** Logitech names and hardware belong to them. This is an independent interoperability tool.

## Features

- Tray icon + hover text: `G435: N% (mV)`
- Right-click: **Refresh** · **Start with Windows** · **Exit**
- Polls about every 5 minutes (silent); Refresh shows a balloon tip
- **No installer**, **no Logitech DLL**, **no network / telemetry**
- Single `.exe` — double-click and go

Percentage is an **estimate** from battery voltage (LiPo curve), not a perfect fuel gauge. A USB charge cable can inflate the reading; wireless idle is usually more meaningful.

## Requirements

- Windows 10 or 11
- G435 **LIGHTSPEED USB dongle** plugged in (not Bluetooth-only)
- Headset powered on
- .NET Framework 4.x (already on modern Windows)

## Install

### Option A — release build

1. Download the latest release ZIP from this repo’s **Releases** page  
2. Extract anywhere  
3. Run `G435BatteryTray.exe`

### Option B — build from source

Needs `csc.exe` (usually  
`C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe`):

```bat
build.bat
```

Output: `dist\G435BatteryTray.exe`

## Usage

1. Plug in the LIGHTSPEED dongle and turn the headset on  
2. Start `G435BatteryTray.exe`  
3. Find the battery icon in the system tray (check the `^` overflow if needed)  
4. Optional: right-click → **Start with Windows**

Only one instance runs at a time.

## Troubleshooting

| Symptom | Try this |
|--------|----------|
| “G435 dongle not found” | Use the LIGHTSPEED USB receiver, not Bluetooth alone |
| “no battery reply” | Power the headset on, wait a few seconds, **Refresh** |
| Odd / stuck percentage | Unplug the USB charge cable, then **Refresh** |
| No icon | Check the tray overflow (`^`); exit any old copy and start again |

## How it works

The dongle exposes a vendor HID interface (64-byte input/output reports, no report IDs). The app opens that interface and sends a short command sequence; the headset replies with millivolts. Those mV values are mapped to an approximate percentage for the tray UI.

No third-party binaries are shipped. Protocol details were learned for interoperability so owners can read battery state without G HUB support.

## Privacy

- Local only — no internet access  
- Optional startup entry: `HKCU\...\Run` value `G435BatteryTray`  
- Nothing is uploaded anywhere  

## Disclaimer

Provided **as-is**, without warranty. Use at your own risk. If your vendor asks you not to use unofficial tools with your hardware, follow their guidance.




