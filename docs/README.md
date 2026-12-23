# AuxShift guides

AuxShift plays your Android phone's sound through the headphones plugged into your Windows laptop, and switches between phone and laptop sound with one shortcut or tap.

| Guide | Read it to |
|---|---|
| [Using AuxShift](using-auxshift.md) | Set it up and use every feature |
| [How it works](how-it-works.md) | Understand the parts and how sound travels |
| [Desktop app](desktop-app.md) | Find your way in the C# code |
| [Phone app](phone-app.md) | Find your way in the Flutter and Kotlin code |
| [Connection between the apps](connection.md) | See the requests the two apps exchange |
| [Building and releasing](building-and-releasing.md) | Build, test, publish, and look after the signing key |
| [Troubleshooting](troubleshooting.md) | Fix common problems and know the limits |

## The project in one minute

- **Desktop app:** C# with Windows Forms, in `src/`. It is one file, `AuxShift.exe`.
- **Phone app:** Flutter with some Kotlin, in `flutter/`. It is optional and only a remote control.
- **Phone helper:** a small Java program in `phone/`. The desktop app copies it to the phone and runs it there. Nothing is installed.
- **Tools used:** [scrcpy](https://github.com/Genymobile/scrcpy) captures the phone's sound, and `adb` carries everything between phone and laptop.
- **Downloads:** every push to `main` makes GitHub rebuild both apps and replace the files linked in the main README.
