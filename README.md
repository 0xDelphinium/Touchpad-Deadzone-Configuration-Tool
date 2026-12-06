# Touchpad Deadzone Configuration Tool

<img width="64" height="64" alt="ico256" src="https://github.com/user-attachments/assets/34f9e876-72e5-46b5-a0b6-bd9dd0c8d090" />

### A lightweight Windows desktop utility (C# / WPF on .NET 8) for cropping the active area of a **Windows Precision Touchpad** with an interactive OpenTabletDriver-style preview.

## Features

- **HID Physical Dimension Auto-Detection**: On first launch (or via **Auto-Detect**), queries the Precision Touchpad's HID Report Descriptor using Windows Raw Input (`GetRawInputDeviceList`, `GetRawInputDeviceInfo`, `HidP_GetValueCaps`) to pre-fill physical width and height in `cm` or `mm`.
- **Interactive Active Area Preview**:
  - Preserves your trackpad's exact physical aspect ratio.
  - Drag **corners**, **side edges**, or **inside the active box** (to pan), or fine-tune via synchronized sliders and numeric inputs.
  - Highlights the active zone and shades disabled deadzones in real time with exact `cm`/`mm` and `%` readouts.
- **Aspect-Ratio Lock & Presets**: Lock the current active area proportions or snap to `Match Pad`, `16:9`, `16:10`, `4:3`, or `1:1`.
- **Himetric Registry DWORD Calculation**: Converts cropped margins to `SuperCurtainLeft`, `SuperCurtainRight`, `SuperCurtainTop`, and `SuperCurtainBottom` (`1000 = 1 cm`).
- **One-Click Apply & Live Reload**:
  - Writes DWORDs to `HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad` (with `requireAdministrator` manifest).
  - Enumerates active `HIDClass` devices via Windows SetupAPI and runs `pnputil /restart-device` silently so changes take effect immediately without a reboot when supported (falling back to a reboot reminder otherwise).
- **Fallbacks & Reset**: Includes **Reset to Default** (deletes `SuperCurtain*` values), **Copy PowerShell Command**, and **Export .reg**.

<img width="801" height="566" alt="image" src="https://github.com/user-attachments/assets/ae4be66b-c188-4c29-9732-141a7d32aa82" />

## Requirements

- Windows 10 or Windows 11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (for building from source; standalone published builds are self-contained)

## Build & Run

### Run Tests
```powershell
dotnet run --project .\Tests\PrecisionTouchpadConfiguratorV2.Tests.csproj
```

### Build & Run from Source
```powershell
dotnet build .\PrecisionTouchpadConfiguratorV2.csproj -c Release
```

### Publish Standalone Single-File `.exe`
Produces a self-contained single-file executable in `dist/` with embedded fonts, icon, and administrator manifest:

```powershell
dotnet publish .\PrecisionTouchpadConfiguratorV2.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o .\dist
```

## How It Works

Windows Precision Touchpads read edge-cropping margins from:

```text
HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad
```

| Value Name | Unit | Description |
| --- | --- | --- |
| `SuperCurtainLeft` | Himetric (`1000 = 1 cm`) | Disabled strip from left edge |
| `SuperCurtainRight` | Himetric (`1000 = 1 cm`) | Disabled strip from right edge |
| `SuperCurtainTop` | Himetric (`1000 = 1 cm`) | Disabled strip from top edge |
| `SuperCurtainBottom` | Himetric (`1000 = 1 cm`) | Disabled strip from bottom edge |

User physical dimension preferences are persisted locally per user under `%LocalAppData%\PrecisionTouchpadConfiguratorV2\settings.json`.


## Dev note

This tool is my first ever public project (i think) and it is almost completely vibe-coded (using agy) because i kept touching the top edges of my touchpad with my thumb XD. 

## Contributing & Feedback

Found a bug, have a feature idea, or want to suggest an improvement? Feel free to open an **Issue** or submit a **Pull Request**—all feedback and contributions are welcome!
