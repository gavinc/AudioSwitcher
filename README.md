# AudioSwitcher routing development

A development fork of Audio Switcher with editable, ordered playback and microphone rules, live routing explanations, and optional VR and processing adapters.

The Routing tab exposes device selectors, conditions, priority editing, and per-rule results. Automatic routing and NVIDIA Broadcast source synchronization are opt-in for new installations. A new installation starts with no machine-specific rules. Existing saved rules are retained.

## Build and verify

On Windows with the .NET 8 SDK and .NET Framework 4.8 targeting support:

    dotnet build FortyOne.AudioSwitcher.sln -c Release
    powershell -NoProfile -ExecutionPolicy Bypass -File tests\verify-routing.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File tests\verify-windows-audio.ps1

The executable and managed dependencies are written to FortyOne.AudioSwitcher/bin/Release/net48.

Routing uses the internal Windows audio adapter. No separately downloaded audio utility is required. Endpoint enumeration uses documented Core Audio APIs; changing defaults and per-app preferences uses isolated private Windows policy interfaces. See [Windows audio compatibility and live tests](docs/WINDOWS_AUDIO.md) for platform coverage and limitations.

AudioSwitcher does not require VoiceMeeter, launch a mixer, or load gain profiles. Bigscreen can use the same generic application rules as any other executable. Select any existing processed microphone endpoint in a rule if you want to use an external processor. AudioSwitcher switches devices; it does not amplify or translate audio.

The optional NVIDIA Broadcast source adapter supports version 1.4 native controls. It synchronizes the selected physical source in an already running Broadcast instance; Broadcast performs the processing. Unsupported versions or failed control access fall back to the direct source with a visible status. Broadcast endpoints also remain selectable normally without this adapter.

## Configure routing

Open Routing, add a rule, and select its condition, playback device, and microphone source. Enable the rule and save it. Rules are evaluated from top to bottom. Use Move up and Move down to change priority.

Automatic routing is controlled separately. Enable “Yield during detected Steam Remote Play” to suspend default-device changes only while a stream is detected. With this option off, Steam does not override your routing rules. Detection uses the Remote Play client process or host stream start/stop logs and is best-effort.

The live panel shows the selected rule, actual Windows defaults, microphone processing path, and connection-detection status. Each rule explains why it was selected or skipped.

See [integration boundaries](docs/INTEGRATIONS.md) for supported behavior, limitations, and extension design.

## Review and roadmap

[Fork review and integration plan](docs/FORK_REVIEW.md) records source comparisons, candidate improvements, and current limitations. The running local prototype has passed user-confirmed Buds and VD transition tests. Broader compatibility, reboot, and generic installation coverage remain release work.

This branch is a development foundation. It retains upstream's Microsoft Public License. See [LICENSE](LICENSE), the [original README](docs/UPSTREAM_README.md), and Git history for upstream attribution.

## Application routing

The Application routing tab supports ordered preferences for any executable filename. Add a rule, choose Capture (microphone) or Render (playback), choose an existing endpoint and condition, then save. Input and output have separate priority for each application. Automatic routing controls both tabs.

Keep during Steam lets unrelated app rules remain active while Remote Play owns Windows defaults. Steam's own applications are protected during streaming. New installations enable the Windows-default yield policy by default.

A matching running app receives its preference once when its rule, process identity, or device availability changes. Windows then maintains the saved preference. Manual changes are left alone until the next relevant transition. Checks still poll every five seconds, but unchanged checks do not write audio preferences. If a rule stops matching, is removed, or loses its device, AudioSwitcher returns its owned preference to Windows default. Ownership is recorded in ApplicationRouting.owned.json before writing the preference, allowing cleanup after an AudioSwitcher restart. If the app is closed, cleanup waits until it runs again. Pausing Automatic routing freezes all changes, including cleanup.

Release returns to Windows default rather than restoring an unknown prior custom preference. Apps that select a device internally may ignore the Windows preference or require a restart. The optional Keep enforcing checkbox repeats a specific app preference on every check for applications that override it. It is off by default, including when loading old settings. Windows defaults and Broadcast source synchronization also use transition-based writes. Command success does not prove audible capture. Status reports preference requests rather than claiming audio was verified.

For example, configure Bigscreen.exe, VD connected, Capture, your processed microphone endpoint. The processor is configured independently. The internal adapter sets and verifies the Windows preference and resets the selected app direction to system default when the rule releases it. Windows may need the application to open an audio session first; the rule waits and retries until then.

## Keeping Windows defaults on a rule

The Routing tab has a separate Keep Windows defaults on matched rule checkbox. When enabled, a mismatch in any of the three input/output default roles is repaired on the next check, even if the winning rule and available endpoints have not changed. Checks whose defaults already match make no writes. This is useful when another app or Windows changes defaults after a device transition.

It remains off for generic installations, preserving handoff behavior. In handoff mode, an external/manual default choice is retained until a routing transition; the live result explicitly explains a mismatch. With keep-rule mode on, manual default changes are also corrected: turn the option or Automatic routing off to keep a manual selection. Steam Remote Play yielding still takes priority. Per-app Keep enforcing remains a separate option.

## Microphone activity overrides

General routing supports the Application microphone active condition with a configurable executable filename. Windows Core Audio reports active capture sessions; merely running the app is not sufficient. Put a communications override above the usual earbuds rule and below VR rules to select headset playback and capture while that app uses the microphone. When capture ends, ordinary priority rules resume.

For example, a locally configured Discord.exe rule can select a Bluetooth headset profile during microphone use, leaving stereo earbuds plus a separate microphone as the normal setup. This is activity detection, not a Discord call-status API: mic testing or a microphone left open can also keep the override active. The detector reads session metadata without recording audio.

General routing and Application routing are pinned as the first two tabs. Reopening from the tray or Start menu restores them; a named show-editor event supports an already running hidden instance.

## Device and action icons

Playback, Recording, device selectors and tray menus use consistent recognizable artwork for earbuds, call headsets, Jabra SPEAK-style speakerphones, VR headsets, monitors, microphones, webcams, optical/digital ports and virtual cables. Stereo and call profiles remain distinct. Input badges distinguish microphone endpoints; default/favourite indicators remain separate from device identity.

Software endpoints use the installed NVIDIA Broadcast, VoiceMeeter and Steam application icons when available, with original device artwork as a fallback. No branded assets are downloaded or bundled. Unknown hardware uses a category fallback rather than pretending to identify an exact model. Matching depends on endpoint names and the driver's device category.

Navigation and actions use corresponding speakers, microphones, settings, keyboard, add, edit, delete, reorder, save and undo symbols. Device lists, routing tables and selector dropdowns share the same resolver. The application icon includes multiple sizes for Windows shortcuts and tray display. `DeviceArtwork.cs` contains the original drawing source.
