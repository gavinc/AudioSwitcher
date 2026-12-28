# Internal Windows audio adapter

AudioSwitcher no longer requires SoundVolumeView or another separately installed audio utility. This replaces endpoint enumeration, Windows default changes, application preferences, and application preference reset. Saved endpoint IDs, names, rules and ownership records retain their existing format.

## API boundaries

- Enumeration, device properties and reading defaults use the documented [MMDevice API](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nn-mmdeviceapi-immdeviceenumerator). Friendly-name properties follow [Windows Core Audio device properties](https://learn.microsoft.com/en-us/windows/win32/coreaudio/device-properties).
- Writing Windows defaults uses private `IPolicyConfig` with IID `F8679F50-850A-41CF-9C72-430F290290C8`. This is an interoperability contract, not a public Microsoft-supported setter API.
- Per-app preferences use the private WinRT activation class `Windows.Media.Internal.AudioPolicyConfig`. The adapter probes the known downlevel IID `2A59116D-6C4F-45E0-A74F-707E3FEF9258`, then IID `AB3D4648-E242-459F-B02F-541C70306324`. It only calls the known interface after activation succeeds. On these layouts Set/Get are vtable slots 25/26, including IInspectable. Interface references and endpoint-interface path conventions can be compared with [EarTrumpet's interop declarations](https://github.com/File-New-Project/EarTrumpet/tree/cbb786862c25755b5fbbde574dd2423494583a8f/EarTrumpet/Interop/MMDeviceAPI) and [audio policy service](https://github.com/File-New-Project/EarTrumpet/blob/cbb786862c25755b5fbbde574dd2423494583a8f/EarTrumpet/DataModel/WindowsAudio/Internal/AudioPolicyConfigService.cs). The adapter implementation is local to this project.

Private interfaces can change with Windows updates. Removing the external executable does not turn those interfaces into public APIs. Unsupported activation and HRESULT failures are visible; ordinary default-device rules continue if app policy fails. There is no external-utility fallback and no registry editing.

## Behavior and resource handling

Console, Multimedia and Communications are role values 0, 1 and 2. Input and output are separate flows. Application rules affect only matching executable processes and the selected direction. A null HSTRING resets that app direction and role to the system default; the adapter never clears all application preferences.

Each app preference write/reset is read back. A successful command without matching readback is an error, not a cached successful transition. A process must have an audio identity: a newly started or silent background process can return E_INVALIDARG until it opens audio. Such rules display a waiting status and retry. Applications may still ignore Windows preferences through their internal device choices. Readback verifies the preference, not audible audio or the app's current capture stream.

COM apartments are initialized on the calling thread. COM objects, raw interface pointers, HSTRINGs and PROPVARIANT values are released in finally/Dispose paths. No COM interface is shared across timer/UI threads. The existing transition tracker still prevents unchanged successful writes; explicit repeated enforcement remains opt-in.

## Platform coverage

The build targets .NET Framework 4.8, Windows x64. The actual live verification environment was Windows 10 Pro 22H2, build 19045. The adapter enumerated 125 endpoints, including archived/not-present devices. All 39 endpoints present in the prior local snapshot retained matching endpoint and adapter names. Both input and output app preferences were written, read back and reset for all three roles on a disposable process. Preferences were also verified after restarting that process with the same executable identity. The default setter was exercised using each existing default, then all six defaults were checked unchanged.

Windows 11 and other Windows builds have not been live-tested in this change. IID probing is a capability check, not proof of compatibility on every build. Older Windows without the WinRT audio-policy infrastructure are outside this branch's verified platform coverage.

## Verification

Build and run ordinary routing tests, then adapter tests:

```powershell
dotnet build FortyOne.AudioSwitcher.sln -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File tests\verify-routing.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\verify-windows-audio.ps1
```

The adapter tests without `-Live` do not change system audio. For an interactive Windows machine with working input/output defaults:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\verify-windows-audio.ps1 -Live
```

The live test creates a disposable executable with a zero-valued PCM playback session. It plays no tones and does not capture a microphone. It tests only that process's app preferences and writes existing default devices back to their own roles, with finally-based cleanup. Do not use `-Live` on a headless CI runner or without working audio devices. No helper audio executable is used by the test or adapter.
