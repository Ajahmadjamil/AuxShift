# Desktop app

Written in C# with Windows Forms for .NET Framework 4.8. It is compiled with the compiler included in Windows, which supports **C# 5 only**: no `?.`, no `$"..."` and no `nameof`. No Visual Studio and no packages are needed.

## Files in `src/`

| File | Purpose |
|---|---|
| `AuxShift.cs` | Start of the program, shortcuts, tray icon, and `Sync()`, which ties everything together |
| `Window.cs` | Main window, including the on/off switch, and `View`, the state it shows |
| `SettingsWindow.cs` | Settings window |
| `Settings.cs` | Reads and writes `settings.txt`; default shortcuts |
| `Ui.cs` | Colours, icons and the drawn buttons, sliders and switches |
| `Phone.cs` | Finds the phone, runs scrcpy, handles Wi-Fi and reconnecting |
| `Remote.cs` | Runs the phone helper: pause, media keys, "is the phone still there" |
| `WebRemote.cs` | Small server the phone app talks to |
| `Mixer.cs` | Mutes laptop apps and sets their volume |
| `Audio.cs` | Lists sound devices, sets the default microphone, plays sound |
| `Mic.cs` | Uses the phone as a microphone |
| `AdbLink.cs` | Talks to adb directly |
| `Unpack.cs` | Writes out the files carried inside the downloaded exe |
| `build.cmd` | Compiles everything |

`phone/AuxHelper.java` is the helper's source and `phone/auxshift-helper.jar` the built version. After changing the source, run `phone/build.ps1`.

## The main loop

A timer calls `Sync()` 5 times a second. It applies the current mode to the mixer, updates the microphone, refreshes the window and icon, and keeps the phone app's connection ready. Most changes only set a value and call `Sync()`.

Work that can take time, such as anything with adb, runs on background threads. Do not call `phone.Adb(...)` from the window's thread, or the window freezes meanwhile. The only exception is the last report to the phone when you exit.

## Files it writes

They are next to `AuxShift.exe` and are not committed.

| File | Contents |
|---|---|
| `settings.txt` | Your settings, one `name=value` per line |
| `log.txt` | What happened since the last start |
| `wireless.txt` | The phone's network address and serial number |
| `wifi-delay.txt` | The chosen wireless delay |
| `muted-apps.txt`, `app-volumes.txt` | What must be put back in the Windows mixer |

Do not share `wireless.txt` or `log.txt` publicly: they contain details about your phone and network.

"Start with Windows" is stored in the registry, under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Common changes

- **A new setting:** add a row in `SettingsWindow.General` with a key, then read it with `settings.Is("key", true)`.
- **A new shortcut:** add it to `Settings.Shortcuts` and handle it in `AuxShift.Do`.
- **Colours and sizes:** `Ui.cs`. Use the same colours in `flutter/lib/theme.dart`.
- **A new command for the phone app:** see [Connection between the apps](connection.md).
