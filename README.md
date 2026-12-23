# AuxShift

Hear your Android phone through the headphones plugged into your Windows laptop, and switch between phone and laptop sound with one shortcut.

![The AuxShift window with Laptop, Phone and Both buttons](docs/screenshot.png)

- Uncompressed phone audio over USB or Wi-Fi
- Global shortcuts and a small control window
- Reconnects by itself, including after a phone restart (Android 17)
- Nothing is installed on the phone

| Shortcut | Plays |
|---|---|
| `Ctrl+Shift+L` | Laptop |
| `Ctrl+Shift+P` | Phone |
| `Ctrl+Shift+B` | Both |

## Requirements

- 64-bit Windows 10 or 11
- An Android phone with Android 12 or later (tested on a Pixel 8 with Android 17)
- A USB data cable for the first setup

## Install

1. On the phone, open **Settings > About phone** and tap **Build number** 7 times. Then turn on **USB debugging** in **Developer options**.
2. Download the zip from the [latest release](https://github.com/Ajahmadjamil/AuxShift/releases/latest), extract it to a folder you want to keep, and open `AuxShift.exe`. Windows may warn about an unknown publisher because the app isn't signed.
3. Connect the phone by USB and tap **Allow** on it.

Closing the window keeps AuxShift running near the clock. Right-click its icon and choose **Exit** to quit.

### Build it yourself

Download this repository and run this in its folder:

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

It downloads [scrcpy](https://github.com/Genymobile/scrcpy), checks the download, builds `AuxShift.exe` and starts it. Visual Studio is not needed.

## Wireless

Tick **Wireless (Wi-Fi)** while the phone is plugged in, wait for "Ready. You can unplug the cable", then unplug it. Both devices must be on the same Wi-Fi.

To reconnect without the cable after a phone restart, click **Set up reconnecting after a phone restart**, then tick **Always allow on this network** and tap **Allow** on the phone.

| Delay setting | Buffer |
|---|---|
| Low delay | 40 ms |
| Balanced (default) | 60 ms |
| Smoothest | 120 ms |

USB uses a 50 ms buffer and has the shortest delay.

**Security:** wireless mode opens the phone's debugging connection to your Wi-Fi network. Only computers you approved on the phone can use it. Untick **Wireless** while the phone is connected before you join a public network.

## Limits

- Sound only goes from phone to laptop. No microphone is used.
- Regular phone calls are generally not captured.
- Switching mutes the other device; it does not pause it.

## How it works

`adb` connects to the phone, scrcpy captures and plays its sound, and AuxShift keeps the stream running and mutes either side in the Windows volume mixer. It is written in C# with Windows Forms and built with the compiler included in Windows.

| File | Purpose |
|---|---|
| `src/AuxShift.cs` | Startup, shortcuts, tray icon |
| `src/Window.cs` | Control window |
| `src/Phone.cs` | Phone connection and wireless |
| `src/Mixer.cs` | Muting and unmuting apps |

## Credits

Audio streaming by [scrcpy](https://github.com/Genymobile/scrcpy) (Apache License 2.0).

## License

[MIT](LICENSE). The release also contains third-party software under its own licenses; see [THIRD-PARTY.md](THIRD-PARTY.md).
