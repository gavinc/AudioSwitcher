# Fork review and integration plan

The source baseline is xenolightning/AudioSwitcher_v1 at da95b8837316069e4464ad2c6a79ebc84331f06c. Ahead counts measure source history, not quality or successful testing. The local prototype has user-confirmed Buds and Virtual Desktop transitions. The public branch needs broader compatibility work before release.

## Candidates

| Fork | Ahead | Recommendation |
|---|---:|---|
| [SPluzh](https://github.com/SPluzh/AudioSwitcher_v1/tree/82e94076b0eaaef00f565c0390b38b6e0255706e) | 33 | First source for DPI layout, Windows-key hotkeys, persistence, tray responsiveness, and obsolete network/update cleanup. Volume hooks need further work. |
| [R4b1t](https://github.com/R4b1t/AudioSwitcher_v1/tree/b88d1c9a6128880c4d29248b6c8870da963682d2) | 7 | Strong candidate for profiles, device rebinding, orphan-hotkey visibility, debounced UI refresh, and pure hotkey tests. |
| [AudioSwitcher Reloaded](https://github.com/jrgrafisk/AudioSwitcher_reloaded/tree/0b8c50cbc9be4cff30b8605e9520f3b9fe8578c7) | 52 | Reference for SDK projects, .NET 8 migration, device naming/hiding, release automation, and explicit per-app routing. Review COM compatibility before reuse. |
| [SevenOperation](https://github.com/SevenOperation/AudioSwitcher_v1/tree/9c808724019e23f52195dd0018fd1ebf71073d96) | 12 | Explore saved dark theme after accessibility and DPI testing. Exclude IDE databases. |
| [frrrost](https://github.com/frrrost/AudioSwitcher_v1/tree/5b09229f3322bf812122f9de457da3adc1b5699f) | 36 | Device-cycle hotkeys are useful. Reconstruct builds from packages instead of adopting vendored binaries. |
| [JessQwest](https://github.com/JessQwest/AudioSwitcher_v1/tree/fc7423863a9d73d66daf559316a7365db8e43e22) | 13 | Multi-device mic mute is an optional feature. Its changed purpose and removed switching functions make a complete merge unsuitable. |
| [Funbit](https://github.com/Funbit/AudioSwitcher_v1) | 7 | Consider device-change toasts. Its automatic rules use personal device GUIDs and require a generic model. |
| [macadanb](https://github.com/macadanb/AudioSwitcher_v1) | 4 | Further hotkey/icon review is worthwhile. Exclude its IDE indexes. |

Fredericodgv, xronlius, and PaPaChk had no commits ahead on their default branches in the comparisons performed. ShurHub adds an executable without corresponding source improvements, so it supplies no reviewed source to port.

## SPluzh findings

The [Windows modifier change](https://github.com/SPluzh/AudioSwitcher_v1/commit/b649b8a504dbca0acce64210de292f68bb7be27d) changes two files and is a suitable independent port. DPI work also changes form layout, so the manifest alone does not establish complete DPI support.

The [volume hook](https://github.com/SPluzh/AudioSwitcher_v1/blob/82e94076b0eaaef00f565c0390b38b6e0255706e/FortyOne.AudioSwitcher/Helpers/VolumeHook.cs) starts an independent task for each key event. Rapid presses can read the same initial volume and lose increments. Serialize volume operations before importing it.

The [settings writer](https://github.com/SPluzh/AudioSwitcher_v1/blob/82e94076b0eaaef00f565c0390b38b6e0255706e/FortyOne.AudioSwitcher/Configuration/JsonSettings.cs) writes a temporary file, deletes the original, then moves the temporary file. A crash between deletion and move can leave the settings path absent. Preserve atomic replacement and backups when combining persistence improvements.

## R4b1t findings

[HotKeyBindingSync](https://github.com/R4b1t/AudioSwitcher_v1/blob/b88d1c9a6128880c4d29248b6c8870da963682d2/FortyOne.AudioSwitcher/HotKeyData/HotKeyBindingSync.cs) keeps bindings visible when devices disappear and supports unique-name rebinding after endpoint IDs change. Its pure functions and tests are a stronger starting point for persistent identity than selecting the first matching name.

Its debounce helper uses a WinForms timer. Use it for UI refreshes while keeping the routing engine independent. Device-list UI work previously delayed routing in the local prototype.

## Reloaded findings

Its SDK project and release workflow are useful modernization references. The project targets x86. The earlier local prototype had a 64-bit VoiceMeeter connector, which has since been removed from this generic branch. Check remaining architecture dependencies before changing the build target.

[AppAudioRouter](https://github.com/jrgrafisk/AudioSwitcher_reloaded/blob/0b8c50cbc9be4cff30b8605e9520f3b9fe8578c7/FortyOne.AudioSwitcher/AppAudioRouter.cs) uses an undocumented policy COM interface and HSTRING handling. The force-all method iterates every process. Prefer explicit application rules with ownership-aware restoration, and test COM compatibility and resource lifetimes before adoption.

## Integration order

1. Establish one normal solution build, opt-in generic rules, editable selectors, and migration/decision tests.
2. Port focused hotkey corrections with attribution. Combine persistence fixes with atomic saves and disconnected-device tests.
3. Adopt device rebinding and coalesced UI refresh after reviewing interactions with rule selectors.
4. Port DPI layout and tray fixes. Validate multiple scaling factors and restore-from-tray behavior.
5. Separate selection, connection detection, processing, and app overrides. Expose provider paths and configuration.
6. Evaluate modern .NET using Reloaded as a reference, after defining supported Windows versions and architectures.
7. Add optional themes, notifications, cycle hotkeys, and serialized volume control once the routing core is stable.

## Release limitations

- VD detection uses observed streaming ports and needs a provider boundary and compatibility tests.
- Steam suspension uses client processes and the host streaming log. Unusual layouts need testing.
- Broadcast source selection supports version 1.4 native controls. Later versions need separate adapters.
- Bigscreen-specific routing and VoiceMeeter automation have been replaced by generic application preferences without a mixer dependency. External processed endpoints remain selectable. See [integration boundaries](INTEGRATIONS.md).
- Duplicate device labels need stable IDs and unambiguous fallback matching.
- The legacy endpoint library remains a prerelease dependency and needs an isolated replacement evaluation.

Retain applicable licenses and authorship notices for all ports. This is a development foundation, not a validated general-purpose release.
