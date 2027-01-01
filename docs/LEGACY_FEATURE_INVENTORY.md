# Legacy Feature Inventory (WinForms 2.0.2 -> WinUI 3 / 3.0.0)

| Legacy Feature | Status in 3.0.0 (WinUI 3) | Notes |
|---|---|---|
| General routing (ordered rules, base pair + conditional overrides) | **Ported & enhanced** | Dedicated **General routing** page + **Overview** summary; incremental live status updates without rebuilding controls or losing focus. |
| Virtual Desktop stream detection (TCP 38820/38830/38840, 38810 excluded) | **Ported (shared Core)** | Identical logic in `AudioSwitcher.Core.RoutingEngine`. |
| Application microphone capture activity override | **Ported (shared Core)** | Accurately labeled as capture activity, not an official call-state API. |
| Steam Remote Play yielding | **Ported (shared Core)** | Surfaced explicitly on Overview when yielding. |
| Default ownership (transition-based vs keep-defaults-on-rule) | **Ported (shared Core)** | Preserved via `RoutingTransitionTracker`. |
| Optional NVIDIA Broadcast 1.4 source sync (IDs 1006/1075, readback, 10s retry) | **Ported (shared Core)** | Dedicated **Integrations** page shows version guard, desired vs verified source, and failure fallback. |
| Application routing & persistent ownership journal | **Ported & enhanced** | Dedicated **Application routing** page with explicit release-to-Windows-default control. |
| Manual playback/recording default switching | **Ported** | **Devices** page + system tray submenus. |
| Dual switch mode (also set Communications default) | **Ported** | Honored by manual switching, startup devices, and Settings toggle. |
| Favourite devices | **Ported** | Persisted in `AudioSwitcher.json`; filters tray quick-switch submenus when non-empty. |
| Startup playback/recording devices | **Ported** | Applied on startup when configured in `AudioSwitcher.json`; toggleable on Devices page. |
| System tray icon, Close to tray, Start minimized, Quick switch menu | **Ported** | Native Win32 `Shell_NotifyIcon` + popup menu + `TaskbarCreated` recovery. |
| Single-instance "show existing window" | **Ported** | Preserves `Local\AudioSwitcher.Routing` mutex, `Local\AudioSwitcher.ShowEditor` event, and `0x8011` message fallback. |
| Auto-start with Windows (HKCU Run -> stable launcher) | **Ported** | Preserves `StartupApproved` state and reports registry errors honestly. |
| Global hotkeys (including Windows-key modifier fix) | **Ported** | Native Win32 `RegisterHotKey` / `UnregisterHotKey` honoring `DisableHotKeys` and existing `HotKeys` JSON; interactive key-capture dialog deferred to a follow-up if needed. |
| Device visibility filters (Show disabled / Show disconnected) | **Ported** | Persisted in `AudioSwitcher.json` and applied live on Devices page. |
| Velopack updates & headless diagnostics flags | **Ported** | User-controlled download/install/restart; `--update-check`, `--update-install`, `--installation-info` preserved. |
| ShowDPDeviceIconInTray (dynamic per-device tray icon) | **Setting preserved; static app icon used** | Setting round-trips in `AudioSwitcher.json`; WinUI 3 tray uses the crisp application icon with live tooltip summary. |
| Legacy SOAP AutoUpdater / embedded AutoUpdater.exe | **Retired (already removed in 2.0.0)** | Replaced by Velopack + GitHub Releases. |
