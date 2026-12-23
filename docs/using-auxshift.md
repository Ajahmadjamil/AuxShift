# Using AuxShift

## What you need

- 64-bit Windows 10 or 11
- An Android phone with Android 12 or later
- A USB data cable for the first setup

## First setup

1. On the phone, open **Settings > About phone** and tap **Build number** 7 times.
2. Open **Developer options** and turn on **USB debugging**.
3. Put `AuxShift.exe` in a folder of its own, for example in Documents, and open it.
4. Connect the phone by USB and tap **Allow** on the phone.

Closing the window keeps AuxShift running near the clock. Right-click its icon and choose **Exit** to quit.

## On and off

The **AuxShift** switch at the top of the window turns the whole feature on or off. The phone app has the same switch.

- **On:** AuxShift finds the phone and starts sound, as usual.
- **Off:** streaming, the helper, the phone microphone and muting all stop. Laptop apps are unmuted, volumes and the microphone go back to how they were, and the phone is free to play. AuxShift stays open so you can turn it on again.

The last on or off choice is remembered.

## Modes

| Mode | Laptop apps | Phone | Shortcut |
|---|---|---|---|
| Laptop | Playing | Paused and muted | `Ctrl+Shift+L` |
| Phone | Muted | Playing | `Ctrl+Shift+P` |
| Both | Playing | Playing | `Ctrl+Shift+B` |

If the phone is not connected, laptop sound always stays on, whatever the mode is.

You can switch from the window, the shortcuts, the icon near the clock, the phone app, its Quick Settings tile or its notification. These work only while AuxShift is on.

## Other shortcuts

| Shortcut | Does |
|---|---|
| `Ctrl+Shift+F8` | Phone microphone on or off |
| `Ctrl+Shift+F9` | Previous track on the phone |
| `Ctrl+Shift+F10` | Play or pause the phone |
| `Ctrl+Shift+F11` | Next track on the phone |

Change them in **Settings > Shortcuts**. Backspace removes one. AuxShift tells you if another program already uses a shortcut.

## Volume

The **Phone** and **Laptop** sliders set each side separately. AuxShift puts the laptop apps' own volumes back when you exit or when the phone disconnects.

## Wireless

1. With the phone plugged in, turn on **Wireless (Wi-Fi)**.
2. Wait for "Ready. You can unplug the cable", then unplug it.

Both devices must be on the same Wi-Fi. To reconnect after a phone restart without the cable, click **Set up phone restart**, then tick **Always allow on this network** and tap **Allow** on the phone. This was made for Android 17.

| Delay setting | Buffer | Use it when |
|---|---|---|
| Low delay | 40 ms | Wi-Fi is strong |
| Balanced | 60 ms | Normally |
| Smoothest | 120 ms | You hear dropouts |

USB has the shortest delay.

**Before joining a public network,** turn off **Wireless** while the phone is still connected. Wireless mode opens the phone's debugging connection to the Wi-Fi network, although only computers you approved can use it.

## Microphone

- **Laptop** and **Headset** choose which one Windows uses. With headsets in the headphone jack, many laptops have a single microphone entry for both, so the two choices do the same.
- **Phone** needs the free [VB-CABLE](https://vb-audio.com/Cable/) driver. Install it as administrator and restart Windows. In apps with their own microphone setting, choose **CABLE Output**.

The phone microphone is always off when AuxShift starts.

## Settings

| Setting | What it does |
|---|---|
| Start with Windows | Starts AuxShift hidden near the clock |
| Pause the phone when I switch to the laptop | Pauses instead of only muting |
| Remember the last mode | Starts in the mode you used last |
| Make the phone my main microphone while it is on | Apps use the phone microphone without extra setup |
| Audible apps | These laptop apps keep playing in Phone mode, for example for calls |
| Phone remote | Lets the phone app, its tile and its notification control AuxShift |

## Phone app

Install `AuxShift.apk` on the phone (Android asks you to allow it first).

- The main screen has the modes, both volumes and the microphone choice.
- **Quick Settings tile:** tap **Add** in the app. Each tap goes to the next mode.
- **Notification:** turn on **Notification controls** and allow notifications. It has a button for each mode.

The app works while the phone is connected to AuxShift and **Phone remote** is on.
