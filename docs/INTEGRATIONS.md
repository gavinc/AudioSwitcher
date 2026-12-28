# Integration boundaries

## Core responsibility

AudioSwitcher selects existing playback and capture endpoints using ordered rules. It does not produce processed audio, amplify a microphone, translate speech, or install virtual audio drivers. No VoiceMeeter edition is required. A processed endpoint from any external product can be selected like a physical endpoint.

## Current integrations

These are optional built-in integrations, not dynamically loaded plugins. There is no plugin installer or third-party plugin API in this branch.

- **Steam Remote Play** is a routing-coexistence policy. When enabled, detected streaming suspends default-device writes. Running Steam alone is insufficient. Detection uses Remote Play client processes or the host's stream start/stop log since Steam started. Log formats and abnormal disconnects may make detection stale; the live status shows the result. This is not an official Steam session API.
- **Virtual Desktop** supplies a condition for rules. Streamer-owned established TCP streaming ports are a heuristic for a connected session, not an official connection API. Merely running Streamer does not satisfy this condition. A future detector can replace this implementation without changing saved device rules.
- **NVIDIA Broadcast** has an optional microphone-source adapter implementing `IMicrophoneSourceAdapter`. It changes the physical source selected in an already running Broadcast 1.4 UI and selects the available Broadcast capture endpoint. It does not create effects or provide gain. Native-control automation is version-specific. Missing or unsupported versions, unmatched sources, or timeouts retain the direct microphone and explain the fallback. The checkbox explicitly names the supported version. Without the adapter enabled, Broadcast remains an ordinary selectable audio endpoint.
- **Bigscreen** is configured through generic Application routing rules, like any other executable. A rule can request its processed microphone while VD is connected and release the owned preference to Windows default outside VD. No Bigscreen-specific code or processor dependency is needed. Apps with internal device selection may ignore Windows preferences.

## External processing example

Configure and verify your processor separately, then select its capture endpoint in a routing rule. This works for an existing VoiceMeeter bus or another processor's virtual microphone. AudioSwitcher neither configures its upstream physical source nor guarantees its gain. Avoid selecting a processed endpoint whose input depends on that same Windows default, which could create a feedback loop.

The original local Bigscreen preset launched VoiceMeeter Banana, loaded a personal XML gain profile, and repeatedly assigned B1 to Bigscreen. That machine-specific automation has been removed from the public branch, including its native DLL dependency. Old `AmplifyBigscreen` JSON properties are ignored and do not activate it. Existing Windows app overrides are only changed when the user configures a matching application rule. Owned overrides are tracked separately for cleanup across restarts. The local installation uses a separate machine-specific processor helper that is not part of this generic fork.

## Extension direction

Keep session detection, routing policy, and microphone source selection separate. Additional processors should implement source selection only when they have an explicit capability and compatibility check. Application routing now provides user-selected app/device rules, persistent ownership tracking, explicit release to Windows default, and restart-related tests. Broader live compatibility testing remains necessary. A Bigscreen-specific checkbox or required mixer profile is not needed.

## Cooperating with Windows

State is polled every five seconds. Successful default-device and app-preference writes are cached by routing intent and relevant device/process identities, not by observed current defaults. An unchanged check makes no preference writes. Manual choices therefore remain until a relevant rule, device, process, or pause/resume transition. An AudioSwitcher restart applies current matching policy once. Failed writes remain eligible for retry.

Each application rule has an optional Keep enforcing checkbox, off by default. Only that explicit option repeats an unchanged application preference. App process identity includes start time to handle PID reuse. Returning from Steam yielding invalidates the relevant cached intent so the active policy applies once. Broadcast native UI source selection is likewise attempted on source/endpoint/process transitions rather than clicking its controls every check.

## Internal Windows adapter

Routing no longer launches an external audio utility. WindowsAudioAdapter handles endpoint enumeration and default selection, plus per-application input/output preferences. Per-app readback verifies each write/reset. An app without a Windows audio identity remains pending and is retried; a failed write is never recorded as a successful transition. App-policy errors do not prevent ordinary Windows-default rules from running. See [Windows audio implementation](WINDOWS_AUDIO.md) for ABI sources, platform coverage, tests, and private-interface limits.
