# G-Helper Omni Edition

Custom edition of [seerge/g-helper](https://github.com/seerge/g-helper) (GPL-3.0) extended with **real-time 2-way live sync** to [Omni Assistant](https://github.com/Nurdiansyah-Pratama/Omni-Assistant-AI-managemen-PC), a native **MyASUS Suite** control center, **Global Auto / Manual mode**, native **Target Mode**, and one-click **[AI Studio Camera](https://github.com/Nurdiansyah-Pratama/AI-Studio-Camera)** integration.

## What's Added in Omni Edition

### 1. Real-Time 2-Way Live Sync (`Omni Assistant ↔ G-Helper`)
- Local loopback HTTP/JSON bridge (`127.0.0.1:38422` ↔ Omni `127.0.0.1:38421`), zero Administrator URL ACL required.
- **Chat in Omni → G-Helper**: Commands sent in Omni Assistant chat or panel immediately update hardware and refresh G-Helper's UI live without restarting.
- **Click in G-Helper → Omni**: Any change made in G-Helper immediately updates Omni Assistant's System Control panel and AI context.
- **Global Control Mode (`Auto (Omni)` / `Manual`)**: Toggle from either G-Helper or Omni. In `Manual` mode, Omni pauses adaptive fan/battery/refresh-rate overrides so manual settings stay locked; switching back to `Auto` resumes adaptive control.

### 2. Built-in MyASUS Suite (`app/Omni/`)
Accessible via the **MyASUS Suite** button directly inside the G-Helper popup:
- **Fan Profile (3-Mode ATKACPI):** Whisper / Silent, Standard / Balanced, Performance / Turbo.
- **ASUS OLED Care:**
  - OLED Pixel Refresh (30-minute idle `OLED Care Screensaver.scr`)
  - Automatically hide Windows taskbar in desktop mode (`SHAppBarMessage`)
  - Windows taskbar transparency effect (`EnableTransparency`)
  - Flicker-Free Dimming, Visual Mode (Splendid), Color Gamut, and Pixel Shift indicator.
- **Tru2Life Video Enhancement:** Native Intel IGCL media enhancement via `AsusSplendid.exe` (`3 0` / `4 0`).
- **Target Mode (`TargetModeOverlay.cs`):** Ultra-lightweight native Win32 click-through dimming overlay keeping the active window at full brightness while dimming non-active areas (no MyASUS process required).
- **Input Device & Keyboard Backlight Sleep:**
  - Touchpad Lock / Unlock (Windows Precision Touchpad)
  - Function Key (`Locked Fn` / `Normal Fn` via ATKACPI `FnLock`)
  - Keyboard Backlight Sleep Mode (*Do nothing*, *While on battery or AC power*, *While on battery power only* + `1–30` min timeout).
- **AI Studio Camera & Audio:**
  - One-click **AI Studio Cam** launcher (`AI_Studio_Camera.exe`) with live active status indicator.
  - Camera AI effect presets (`Off`, `Lighting Optimization`, `Background Blurring`, `Motion Tracking`) synced to `AI_Studio_Camera`'s `config.json`.
  - Native Windows Audio input/output device listing, Mic/Speaker mute toggles, live read-only status mirror of MyASUS Realtek AI Noise-Canceling (`Customization.ini`), and quick **Open MyASUS** shortcut.

### 3. Upstream Update Protection
- Upstream GitHub auto-updater is disabled (`v0.295-omni`) so official G-Helper updates do not overwrite the Omni Edition customizations.

## Download / Build

- **Prebuilt Binary:** Download `GHelper.exe` or `GHelper.zip` from the [Releases](../../releases) page (requires [.NET 10 Windows Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)).
- **Build from Source (.NET SDK):**
  ```powershell
  dotnet publish app/GHelper.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:Platform=x64
  ```

## License & Attribution

Based on the open-source [G-Helper](https://github.com/seerge/g-helper) project by **Serge** (`seerge`). Licensed under the **GNU General Public License v3.0** — see [LICENSE](LICENSE).
