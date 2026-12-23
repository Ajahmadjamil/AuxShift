# Building and releasing

## Desktop app

In the project folder:

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

This downloads scrcpy if needed, builds `AuxShift.exe` and starts it.

| Option | Does |
|---|---|
| none | Builds, replaces and starts AuxShift |
| `-BuildOnly` | Builds and replaces it, closing a running AuxShift, but does not start it |
| `-Package AuxShift-download.exe` | Makes the single file for downloads, with scrcpy inside |

## Phone app

Install [Flutter](https://flutter.dev), then in `flutter/`:

```powershell
flutter build apk --release
```
```powershell
flutter install --release
```

## Publishing

[`.github/workflows/release.yml`](../.github/workflows/release.yml) does this on GitHub:

| You push | GitHub publishes |
|---|---|
| To `main` | Replaces the files in the release `latest`, which the main README links to |
| A tag such as `v1.1.0` | A separate release for that version, with the text from `docs/release-notes.md` |

It has three jobs. **windows** builds the exe, **android** tests and builds the APK, and **publish** uploads both. If one of the first two fails, nothing is published and the old downloads stay. Follow it in the repository's **Actions** tab.

To release a version, first update `docs/release-notes.md` and the `version:` line in `flutter/pubspec.yaml`, commit and push. Then:

```powershell
git tag v1.1.0
```
```powershell
git push origin v1.1.0
```

In `version: 1.1.0+2`, never lower the number after `+`: Android refuses to install a lower one over a higher one.

## The signing key

Android only installs an update that is signed with the same key as the installed app. The key is this file on the laptop where the app was first built:

```
%USERPROFILE%\.android\debug.keystore
```

GitHub has a copy as the repository secret `ANDROID_KEYSTORE`.

- **Back up the file** somewhere private. If it is lost, everyone must uninstall the app before installing a newer one.
- **Never commit or share it.** Anyone who has it can make an app that installs as an update of yours.
- To set the secret again, copy the key with the command below and paste it in **Settings > Secrets and variables > Actions**.

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("$HOME\.android\debug.keystore")) | Set-Clipboard
```

This is a debug key. Google Play does not accept it, so publishing there needs a proper release key first.

## Updating scrcpy

The version appears in several places that must change together:

1. `install.ps1`: `$version` and `$sha256`. The checksum is on scrcpy's release page.
2. `src/Mic.cs`: `ServerVersion`.
3. `THIRD-PARTY.md`: versions and links.

Then delete the `scrcpy` folder, run `install.ps1`, and test the phone's sound and microphone.

## Updating Flutter

The version GitHub uses is in `release.yml`, under **Get Flutter**. Keep it the same as on your laptop (`flutter --version`).
