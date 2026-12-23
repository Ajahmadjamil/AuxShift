# Phone app

A Flutter app for Android only, in `flutter/`. It is a remote control: sound never passes through it. It uses no extra Flutter packages for its features.

- App ID: `com.codewithaj.aux_shift`. Do not change it, or phones treat it as a different app.
- Oldest supported version: Android 11 (`minSdk = 30`). The sound itself needs Android 12.

## Flutter code in `flutter/lib/`

| File | Purpose |
|---|---|
| `main.dart` | Start of the app |
| `home_page.dart` | The screen: on/off, modes, volumes, microphone, help |
| `quick_controls.dart` | The switches for the notification and the tile |
| `remote.dart` | Keeps the screen in step with the laptop |
| `desktop.dart` | Sends requests to the desktop app |
| `theme.dart` | Colours |

How `remote.dart` behaves:

- It asks for the state every second, but only while the app is on screen.
- A tap shows at once and is corrected by the laptop's answer.
- While you drag a slider, only the newest value is sent.
- One missed answer is ignored. Two in a row show "Not connected".

## Kotlin code

In `flutter/android/app/src/main/kotlin/com/codewithaj/aux_shift/`:

| File | Purpose |
|---|---|
| `MainActivity.kt` | Connects the switches in Flutter to Android, asks for the notification permission |
| `ModeTile.kt` | Quick Settings tile |
| `ModeNotification.kt` | Notification with its buttons, and `LaptopReceiver` |
| `Laptop.kt` | Requests to the desktop app, for the tile and notification |

The app does not run in the background. The laptop tells it about each mode change, and repeats that every minute. If the reports stop, the notification removes itself after two and a half minutes. Only adb is allowed to send these reports.

## Run it while developing

Connect the phone, then in `flutter/`:

```powershell
flutter run
```

Press `r` for hot reload, `R` to restart and `q` to stop. If several devices are listed, choose one with `flutter run -d <device>`. Changes to Kotlin files need a new `flutter run`.

## Tests

```powershell
flutter analyze
```
```powershell
flutter test
```

`test/desktop_test.dart` checks the requests, and `test/widget_test.dart` checks the screen with a simulated laptop. The Kotlin tile and notification have no automated tests, so try them on a phone after changing them.
