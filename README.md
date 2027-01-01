# AudioSwitcher

**A maintained Windows audio routing fork by gavinc.** Set your standard playback/microphone pair, then add prioritized overrides for devices, VR and communications. Based on [Audio Switcher](https://github.com/xenolightning/AudioSwitcher_v1), originally developed by Forty One Ltd. and contributors. Original attribution and the Microsoft Public License are retained.

[Download Windows x64 Setup](https://github.com/gavinc/AudioSwitcher/releases/latest/download/Gavinc.AudioSwitcher-win-Setup.exe) · [Releases](https://github.com/gavinc/AudioSwitcher/releases) · [Issues](https://github.com/gavinc/AudioSwitcher/issues)

## Install and update

Use **Gavinc.AudioSwitcher-win-Setup.exe** from Releases. Velopack installs the application and Start menu shortcut. .NET Framework 4.8 is required; Setup can install the prerequisite. No separately downloaded audio utility or audio-processing product is required.

Automatic stable-update checks run on startup and every six hours by default. Settings controls automatic checks and notifications independently; **Check for updates** works manually. Choose **Install update** to download, apply and restart. The app does not unexpectedly restart during a call or VR session. Updates use Velopack and this repository’s GitHub Releases feed.

Settings remain in `%LOCALAPPDATA%\AudioSwitcher` across updates. Setup supports a custom directory with `--installto`. Managed installations have Update.exe, a current directory and a stable root launcher. Loose development executables cannot update themselves.

The installer is unsigned. Windows 10 Pro 22H2 x64 is the verified live-test platform; Windows 11 testing remains outstanding. See [Windows audio compatibility](docs/WINDOWS_AUDIO.md).

## Standard setup and overrides

**General routing** contains ordered device-pair rules. Put conditional overrides above the standard pair. The first enabled rule with its condition met and both endpoints available wins. New installations contain no personal rules and start with automatic routing disabled.

- **Devices available:** use a selected pair when both endpoints are present.
- **VD connected:** use a pair while a Virtual Desktop stream is detected. Running Streamer alone is insufficient.
- **Application microphone active:** supply an executable name and use a pair while Windows reports active capture. This is activity detection, not a Discord call-status API. Mic tests or an app leaving capture open can keep it active.

A configuration can use a USB speakerphone as the base, stereo earbuds plus that mic when connected, and the earbuds' headset pair while a communications app captures. When the condition ends, normal priority resumes.

**Keep Windows defaults on matched rule** repairs drift in any default role, without writing when defaults already match. Turn it off for handoff mode, where manual/external choices remain until a routing transition. **Yield during detected Steam Remote Play** takes priority and lets Steam control its own devices.

## App routing and processing

**Application routing** selects existing input/output endpoints for executable names, with separate priorities by direction. Owned preferences are journaled, read back after writes, and released to Windows default when rules end. Cleanup waits for a closed app to run with an audio identity again. An application's internal device choice can ignore Windows preferences or require a restart.

Unchanged successful app preferences are left to Windows. **Keep enforcing** is an explicit per-app opt-in. Steam's own applications remain protected during streaming; unrelated rules may be configured to remain active.

AudioSwitcher does not amplify, translate or create virtual drivers. Select an existing processed microphone if desired. VoiceMeeter is one optional external processor, not a dependency. Bigscreen uses the same generic app rules as any executable. NVIDIA Broadcast 1.4 source synchronization is an optional adapter with direct-source fallback. See [integration boundaries](docs/INTEGRATIONS.md).

## Icons

Artwork distinguishes earbuds, call profiles, speakerphones, VR headsets, monitors, microphones, cables and digital connectors. Software endpoints use locally installed Broadcast, VoiceMeeter and Steam icons when available. Unknown hardware uses a category fallback. Branded assets are not downloaded or bundled. Tables, dropdowns, lists and tray menus share the resolver.

## Build and verify

On Windows with .NET SDK 8 and .NET Framework 4.8 targeting support:

```powershell
dotnet build FortyOne.AudioSwitcher.sln -c Release
powershell -NoProfile -File tests\verify-routing.ps1
powershell -NoProfile -File tests\verify-windows-audio.ps1
powershell -NoProfile -STA -File tests\verify-routing-ui.ps1
powershell -NoProfile -File tests\verify-device-artwork.ps1
powershell -NoProfile -File tests\verify-release-updates.ps1
powershell -NoProfile -File tests\verify-broadcast-sync.ps1
dotnet tool install --global vpk --version 1.2.161
powershell -NoProfile -File scripts\build-release.ps1
```

The optional `verify-windows-audio.ps1 -Live` test is for interactive machines, not headless CI. See [release instructions](docs/RELEASING.md), [fork review](docs/FORK_REVIEW.md), [credits](NOTICE.md), [license](LICENSE), and [original README](docs/UPSTREAM_README.md).

Broadcast source synchronization reads back the selected microphone on each routing check. A mismatched source is corrected; matching selections cause no writes. Failed attempts retry after a bounded delay, and source/rule/process changes can retry immediately. Source-control identification is version-guarded rather than based on enumeration position. Unsupported versions keep the direct microphone and show the reason.
