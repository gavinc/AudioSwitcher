# Releasing AudioSwitcher

The maintained repository is https://github.com/gavinc/AudioSwitcher. The original fork relationship and attribution remain. Updates belong to this repository, not the original project's retired service.

## Build and publish

1. Update assembly versions, CHANGELOG.md and the build-script default version together.
2. Run the README tests. Package with `scripts/build-release.ps1 -Version X.Y.Z` and Velopack CLI 1.2.161.
3. Review and merge the release PR, then tag the merged commit `vX.Y.Z`.
4. Publish every file in artifacts/velopack: Setup, full nupkg, RELEASES, releases.win.json, assets.win.json and SHA256SUMS.txt. Feed and package files are required for in-app updates; an installer-only release is incomplete.

Setup is the normal user installation path. Keep previous stable assets for recovery. No GitHub credential is embedded in the app. Public stable releases are read anonymously.

CI runs build/tests on pull requests and master pushes. The release workflow packages and publishes on v* tags or an explicit workflow_dispatch version. It validates that the committed source version matches the requested tag. Bump the source version before requesting a new release. Published assets are immutable: attempting the same tag again fails rather than silently replacing downloads. In-app updates read the resulting GitHub assets.

## Local migration

Setup supports `--silent --installto <directory>`. Do not target an unbacked-up loose installation. Stop the legacy UI, back up its directory and settings, then install into an empty managed root. Keep operator-owned helpers/profiles outside current, which updates replace.

For this operator, H:\Apps\AudioSwitcher remains the managed root. The separate microphone helper and gain profile stay in that root, settings remain in LocalAppData, and startup/Start menu entries target the stable root launcher.

## Update verification

VelopackApp.Build().Run() executes before mutexes, forms and routing. Stable checks are automatic; installation is explicitly requested to avoid interrupting calls.

Headless diagnostics run without initializing routing:

```text
AudioSwitcher.exe --update-check --output <absolute-json-path>
AudioSwitcher.exe --update-install --output <absolute-json-path>
```

Both use the fixed public GitHub source. The second downloads an available update, applies it and restarts into the first flag, leaving the final installed version in JSON. Neither acquires the UI mutex nor modifies routing settings.

A real smoke test packages an older local version in a separate artifacts directory, installs it into an isolated root, then invokes update-install after the stable release is published. Verify selection, download, apply, restart and no remaining update. Remove that test installation before installing the same package ID at the real path so uninstall registration is correct.

No Authenticode certificate is supplied. Do not reuse historical signing material from upstream. Releases include SHA-256 checksums and Velopack package validation over HTTPS; this is not Authenticode signing.

## Verified first-release update cycle

The isolated Velopack 1.9.9 installation selected the public v2.0.0 release, downloaded its package, applied it, restarted and reported Current=2.0.0 and Available=null. The operator was then migrated into the managed H:\Apps\AudioSwitcher root with routing settings unchanged. The local microphone helper was restored and restarted separately.
