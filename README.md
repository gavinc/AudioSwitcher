# AudioSwitcher routing development

A development fork of Audio Switcher with editable, ordered playback and microphone rules, live routing explanations, and optional VR and processing adapters.

The Routing tab exposes device selectors, conditions, priority editing, and per-rule results. Automatic routing, NVIDIA Broadcast processing, and Bigscreen amplification are opt-in for new installations. A new installation starts with no machine-specific rules. Existing saved rules are retained.

## Build and verify

On Windows with the .NET 8 SDK and .NET Framework 4.8 targeting support:

    dotnet build FortyOne.AudioSwitcher.sln -c Release
    powershell -NoProfile -ExecutionPolicy Bypass -File tests\verify-routing.ps1

The executable and managed dependencies are written to FortyOne.AudioSwitcher/bin/Release/net48.

The current routing adapter also requires the unmodified SoundVolumeView.exe beside AudioSwitcher. Obtain it from [NirSoft](https://www.nirsoft.net/utils/sound_volume_view.html). It is not bundled in this repository.

The optional Bigscreen adapter additionally requires Voicemeeter Banana and a local bigscreen-amplified-mic.xml profile beside AudioSwitcher. Configure and verify that profile before enabling amplification. The optional NVIDIA Broadcast source adapter currently supports version 1.4 native controls.

## Configure routing

Open Routing, add a rule, and select its condition, playback device, and microphone source. Enable the rule and save it. Rules are evaluated from top to bottom. Use Move up and Move down to change priority.

Automatic routing is controlled separately. The Steam Remote Play pause suspends changes after the current routing cycle. Stream detection can also suspend routing automatically.

The live panel shows the selected rule, actual Windows defaults, microphone processing path, and connection-detection status. Each rule explains why it was selected or skipped.

## Review and roadmap

[Fork review and integration plan](docs/FORK_REVIEW.md) records source comparisons, candidate improvements, and current limitations. The running local prototype has passed user-confirmed Buds and VD transition tests. Broader compatibility, reboot, and generic installation coverage remain release work.

This branch is a development foundation. It retains upstream's Microsoft Public License. See [LICENSE](LICENSE), the [original README](docs/UPSTREAM_README.md), and Git history for upstream attribution.
