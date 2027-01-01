# Changelog

## 3.0.2

- Restore the original device artwork in the WinUI Devices list, Overview routes, General routing standard pair and overrides, and Application routing. Segoe MDL2 glyphs remain the fallback if artwork cannot be rendered.
- Share the original artwork renderer from the core library so the Windows Forms checks and the WinUI presentation use the same icons. Icons for locally installed software are still read from those installations at runtime and are not bundled.
- Honour ShowDPDeviceIconInTray by showing the current default playback device artwork in the notification area, and fall back to the application icon when the setting is off or no default playback device is available.
- When background routing is disabled with --no-routing, still enumerate audio devices for display without applying routes.

## 3.0.1

- Show the saved Standard pair and selected-rule device names on General routing. Editable combo boxes in Windows App SDK 2.7.2 kept the bound text but did not paint it until the control was clicked, so those fields looked empty.
- Keep the Standard pair mapped to the last "Devices available" fallback rule, and leave Routing.json unchanged when the page is opened without edits.

## 3.0.0

- Migrate the desktop presentation layer from Windows Forms (.NET Framework 4.8) to WinUI 3 and Windows App SDK 2.7.2 on .NET 10 LTS (unpackaged, self-contained win-x64, supporting Windows 10 1809+ and Windows 11).
- Extract a UI-free `AudioSwitcher.Core` library and observable `AudioSwitcher.Presentation` layer so device monitoring, routing evaluation and optional integrations run off the UI thread and update views incrementally without flicker or focus loss.
- Introduce Fluent navigation with dedicated Overview, General routing, Devices, Application routing, Integrations, Diagnostics, and Settings & updates views.
- Clearly distinguish desired routes, actual Windows defaults, verified integration sources, failed or unavailable routes, and Steam Remote Play yielding.
- Add safe configuration loading with corrupt-file preservation and automatic `.bak` recovery while retaining full compatibility with v2.0.2 settings files in `%LOCALAPPDATA%\AudioSwitcher`.
- Retain Velopack packaging, GitHub Releases updates, single-instance window activation, Win32 system tray quick-switching, global hotkeys, and startup registration.
- Add xUnit test coverage for core routing, Broadcast 1.4 retry/readback, configuration recovery, and incremental ViewModel updates alongside existing verification checks.

## 2.0.2

- Fix Broadcast 1.4 microphone-source selection using explicit microphone control identity.
- Retry failed source changes with bounded delay instead of caching failure as completion.
- Verify the selected source during routing checks and repair source drift without repeatedly writing matching state.
- Show the source synchronization failure reason while using a direct-microphone fallback.

## 2.0.1

- Remove unrelated project references from documentation and packaged release material.
- Keep documentation, project identity and update ownership scoped to this fork.

## 2.0.0

First maintained gavinc release of AudioSwitcher.

- Editable general routing rules with a base device pair and prioritized conditional overrides.
- Generic per-application playback/microphone rules, persistent ownership and explicit release to Windows defaults.
- Virtual Desktop connection conditions, Steam Remote Play coexistence, and configurable microphone-activity overrides for communications.
- Independent choice between transition-based handoff and keeping Windows defaults on the selected rule.
- Internal Windows audio adapter; no separately downloaded audio utility required.
- Recognizable device artwork, local software icons and reliable routing-tab reopening.
- Optional NVIDIA Broadcast 1.4 source synchronization; external processors remain optional.
- Velopack installer and GitHub Releases updates. Automatic checks run on startup and every six hours by default; installation is requested explicitly to avoid restarting during calls or VR.
- Existing LocalAppData routing settings are retained. The separate personal microphone helper is not part of the public package.

Verified on Windows 10 Pro 22H2 x64. Windows 11 live testing remains outstanding. Some Windows audio policy interfaces are private and can change with Windows updates. The installer is not Authenticode-signed; no code-signing certificate is bundled or reused from upstream.
