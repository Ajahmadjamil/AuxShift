# AuxShift

Hear your Android phone through the headphones plugged into your Windows laptop, and switch between phone and laptop sound with one shortcut.

## Download

| | Latest build |
|---|---|
| Windows 10 or 11 | **[AuxShift.exe](https://github.com/Ajahmadjamil/AuxShift/releases/download/latest/AuxShift.exe)** |
| Android app (optional) | **[AuxShift.apk](https://github.com/Ajahmadjamil/AuxShift/releases/download/latest/AuxShift.apk)** |

Both are rebuilt from the newest code on every change. [Checksums](https://github.com/Ajahmadjamil/AuxShift/releases/download/latest/SHA256SUMS.txt)

![The AuxShift window with Laptop, Phone and Both buttons](docs/screenshot.png)

- Uncompressed phone audio over USB or Wi-Fi
- Switch the microphone between phone, laptop and headset
- Control AuxShift from the phone
- Pauses the phone when you switch to the laptop, and resumes it when you switch back
- Volume sliders for phone and laptop, and play/pause, previous and next for the phone
- Global shortcuts and a small control window
- Reconnects by itself, including after a phone restart (Android 17)
- Nothing has to be installed on the phone; the Android app is optional

| Shortcut | Plays |
|---|---|
| `Ctrl+Shift+L` | Laptop |
| `Ctrl+Shift+P` | Phone |
| `Ctrl+Shift+B` | Both |

| Shortcut | Does |
|---|---|
| `Ctrl+Shift+F8` | Phone microphone on/off |
| `Ctrl+Shift+F9` | Previous track |
| `Ctrl+Shift+F10` | Play / pause |
| `Ctrl+Shift+F11` | Next track |

You can change every shortcut in **Settings**.

## Requirements

- 64-bit Windows 10 or 11
- An Android phone with Android 12 or later (tested on a Pixel 8 with Android 17)
- A USB data cable for the first setup

## Install

1. On the phone, open **Settings > About phone** and tap **Build number** 7 times. Then turn on **USB debugging** in **Developer options**.
2. Download [AuxShift.exe](https://github.com/Ajahmadjamil/AuxShift/releases/download/latest/AuxShift.exe), put it in a folder of its own that you want to keep, for example in Documents, and open it. It saves its settings and the files it needs next to itself. Windows may warn about an unknown publisher because the app isn't signed.
3. Connect the phone by USB and tap **Allow** on it.

Closing the window keeps AuxShift running near the clock. Right-click its icon and choose **Exit** to quit.

To update, choose **Exit**, then replace `AuxShift.exe` with the new one. Your settings stay.

### Build it yourself

Download this repository and run this in its folder:

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

It downloads [scrcpy](https://github.com/Genymobile/scrcpy), checks the download, builds `AuxShift.exe` and starts it. Visual Studio is not needed.

## Wireless

Turn on **Wireless (Wi-Fi)** while the phone is plugged in, wait for "Ready. You can unplug the cable", then unplug it. Both devices must be on the same Wi-Fi.

To reconnect without the cable after a phone restart, click **Set up phone restart**, then tick **Always allow on this network** and tap **Allow** on the phone.

| Delay setting | Buffer |
|---|---|
| Low delay | 40 ms |
| Balanced (default) | 60 ms |
| Smoothest | 120 ms |

USB uses a 50 ms buffer and has the shortest delay.

**Security:** wireless mode opens the phone's debugging connection to your Wi-Fi network. Only computers you approved on the phone can use it. Turn off **Wireless** while the phone is connected before you join a public network.

## Microphone

Choose **Phone**, **Laptop** or **Headset** under **Microphone**. AuxShift makes your choice Windows' default microphone.

- **Bluetooth and USB headsets** are switched directly. Bluetooth sound quality drops while a headset's microphone is in use.
- **Headsets in the headphone jack:** many laptops have one Windows microphone for both the jack and the built-in microphone. The sound driver then decides which one is used, and **Laptop** and **Headset** do the same thing.

### Phone

1. Install the free (donationware) [VB-CABLE](https://vb-audio.com/Cable/) driver as administrator and restart Windows. It is not part of AuxShift.
2. Choose **Phone** under **Microphone**.

While it is on, AuxShift makes the phone Windows' default microphone, and puts your old one back when you exit or press the shortcut again. In apps with their own microphone setting, choose **CABLE Output**.

The phone's microphone is always off when AuxShift starts, and Android shows its microphone indicator while it is on.

## Android app

<img src="docs/app.png" alt="The AuxShift app on the phone" width="260">

Switch between laptop, phone and both, change the volumes and pick the microphone from the phone. Download [AuxShift.apk](https://github.com/Ajahmadjamil/AuxShift/releases/download/latest/AuxShift.apk) on the phone and open it. Android asks you to allow installing apps from your browser first. It needs Android 11 or newer.

To build it yourself instead, install [Flutter](https://flutter.dev), connect the phone by USB or wireless debugging, then run:

```
cd flutter
flutter build apk --release
flutter install --release
```

To switch without opening the app:

- **Quick Settings tile**: tap **Add** in the app. Each tap goes to the next mode: Laptop, Phone, Both.
- **Notification**: turn on **Notification controls** in the app for Laptop, Phone and Both buttons. It shows while the phone is connected.

It works while the phone is connected to AuxShift and **Settings > Phone remote** is on. It uses the existing adb connection and is not reachable from the Wi-Fi network. Other apps on the phone or laptop could reach it; turn it off in the settings if you don't use it.

## Settings

![AuxShift settings](docs/settings.png)

- Start with Windows
- Pause the phone when switching to the laptop
- Remember the last mode
- Make the phone the main microphone while it is on
- Shortcuts
- Apps that stay audible in Phone mode, for example for calls

## Limits

- Regular phone calls are generally not captured.
- Some phone apps may ignore pause or media keys.
- If the phone leaves Wi-Fi range, laptop audio returns after about 3 seconds.

## How it works

More detail is in the [guides](docs/README.md).

`adb` connects to the phone, scrcpy captures and plays its sound, and AuxShift keeps the stream running and mutes either side in the Windows volume mixer. A small helper runs on the phone while it is connected, to pause apps and send media keys. It is written in C# with Windows Forms and built with the compiler included in Windows.

| File | Purpose |
|---|---|
| `src/AuxShift.cs` | Startup, shortcuts, tray icon |
| `src/Window.cs` | Control window |
| `src/SettingsWindow.cs`, `src/Settings.cs` | Settings |
| `src/WebRemote.cs` | Connection for the Android app |
| `flutter/` | Android app |
| `src/Ui.cs` | Colours, icons and controls |
| `src/Phone.cs` | Phone connection and wireless |
| `src/Remote.cs`, `phone/AuxHelper.java` | Pausing, media keys and lost-phone detection |
| `src/Mic.cs` | Phone microphone |
| `src/Mixer.cs` | Muting and volume of apps |
| `src/Audio.cs`, `src/AdbLink.cs` | Windows audio and adb access |
| `src/Unpack.cs` | Files carried inside the downloaded exe |

`phone/auxshift-helper.jar` is built from `phone/AuxHelper.java` with `phone/build.ps1`.

## Credits

Audio streaming by [scrcpy](https://github.com/Genymobile/scrcpy) (Apache License 2.0).

## Publishing

Every push to `main` runs [release.yml](.github/workflows/release.yml), which builds both files and replaces the ones under [Download](#download). Pushing a tag such as `v1.1.0` also publishes them as that version.

The APK must always be signed with the same key, or phones refuse the update. Once per repository, copy your key with this command, then paste it in **Settings > Secrets and variables > Actions > New repository secret** under the name `ANDROID_KEYSTORE`:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("$HOME\.android\debug.keystore")) | Set-Clipboard
```

Keep a private backup of that file, and never commit it.

## License

[MIT](LICENSE). The release also contains third-party software under its own licenses; see [THIRD-PARTY.md](THIRD-PARTY.md).
