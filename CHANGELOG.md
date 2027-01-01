# Changelog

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
