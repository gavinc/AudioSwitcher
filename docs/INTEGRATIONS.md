# Integration boundaries

## Core responsibility

AudioSwitcher selects existing playback and capture endpoints using ordered rules. It does not produce processed audio, amplify a microphone, translate speech, or install virtual audio drivers. No VoiceMeeter edition is required. A processed endpoint from any external product can be selected like a physical endpoint.

## Current integrations

These are optional built-in integrations, not dynamically loaded plugins. There is no plugin installer or third-party plugin API in this branch.

- **Steam Remote Play** is a routing-coexistence policy. When enabled, detected streaming suspends default-device writes. Running Steam alone is insufficient. Detection uses Remote Play client processes or the host's stream start/stop log since Steam started. Log formats and abnormal disconnects may make detection stale; the live status shows the result. This is not an official Steam session API.
- **Virtual Desktop** supplies a condition for rules. Streamer-owned established TCP streaming ports are a heuristic for a connected session, not an official connection API. Merely running Streamer does not satisfy this condition. A future detector can replace this implementation without changing saved device rules.
- **NVIDIA Broadcast** has an optional microphone-source adapter implementing `IMicrophoneSourceAdapter`. It changes the physical source selected in an already running Broadcast 1.4 UI and selects the available Broadcast capture endpoint. It does not create effects or provide gain. Native-control automation is version-specific. Missing or unsupported versions, unmatched sources, or timeouts retain the direct microphone and explain the fallback. The checkbox explicitly names the supported version. Without the adapter enabled, Broadcast remains an ordinary selectable audio endpoint.
- **Bigscreen** requires no special integration for ordinary default-device routing. It can use the Windows default microphone selected by a rule. An application explicitly configured to a different microphone may ignore that default. This branch does not force or reset application-specific preferences.

## External processing example

Configure and verify your processor separately, then select its capture endpoint in a routing rule. This works for an existing VoiceMeeter bus or another processor's virtual microphone. AudioSwitcher neither configures its upstream physical source nor guarantees its gain. Avoid selecting a processed endpoint whose input depends on that same Windows default, which could create a feedback loop.

The original local Bigscreen preset launched VoiceMeeter Banana, loaded a personal XML gain profile, and repeatedly assigned B1 to Bigscreen. That machine-specific automation has been removed from the public branch, including its native DLL dependency. Old `AmplifyBigscreen` JSON properties are ignored and do not activate it. Existing Windows app overrides are deliberately not reset by migration; users can change them in Windows or the application. The separately installed local prototype is unchanged.

## Extension direction

Keep session detection, routing policy, and microphone source selection separate. Additional processors should implement source selection only when they have an explicit capability and compatibility check. A future generic per-application routing feature needs user-selected app/device rules, ownership tracking, explicit reset behavior, and restart tests. A Bigscreen-specific checkbox or required mixer profile is not that feature.
