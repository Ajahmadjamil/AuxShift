# Troubleshooting

Look in `log.txt` next to `AuxShift.exe` first. It shows what happened since the last start.

## Connection

| Problem | Try this |
|---|---|
| "Phone not connected" | Use a data cable, turn on **USB debugging**, unlock the phone |
| "Unlock the phone and tap Allow" | Unlock the phone and accept the debugging question |
| Wi-Fi does not connect | Check that both are on the same Wi-Fi. If the phone restarted, plug it in once |
| Sound drops out on Wi-Fi | Choose **Smoothest**, move closer to the router, or use the cable |
| "Phone audio failed, see log.txt" | Check that the phone has Android 12 or later, then read the last lines of the log |

## Sound

| Problem | Try this |
|---|---|
| No laptop sound | You may be in Phone mode. Press `Ctrl+Shift+L` |
| No phone sound | Press `Ctrl+Shift+P`, check the **Phone** slider and the phone's own volume |
| No sound at all after installing VB-CABLE | Wait 5 seconds; AuxShift moves the sound back. Otherwise choose your headphones in Windows' sound settings |
| Apps stay muted after a crash | Start AuxShift again, then choose **Exit** from its icon |
| One laptop app must stay audible | Turn it on in **Settings > Audible apps** |

## Phone app

| Problem | Try this |
|---|---|
| "Not connected" | Check that AuxShift runs on the laptop, the phone is connected, and **Settings > Phone remote** is on |
| The tile is gray | Same as above, then open Quick Settings again |
| No notification | Turn on **Notification controls** in the app and allow notifications. If you swiped it away, open the app |
| The update does not install | It was signed with another key. Uninstall the app, then install the new one |

## GitHub build

| Problem | Try this |
|---|---|
| Download link shows 404 | The first build has not finished, or it failed. Look in the **Actions** tab |
| "Add the repository secret ANDROID_KEYSTORE first" | Add the key as described in [Building and releasing](building-and-releasing.md#the-signing-key), then re-run the failed jobs |

## Windows warns about the exe

The app is not signed with a paid certificate, so Windows may say the publisher is unknown. Choose **More info > Run anyway** if you downloaded it from this repository.

## Known limits

- Regular phone calls are generally not captured.
- Some phone apps do not allow their sound to be captured, or ignore pause and media keys.
- With a headset in the headphone jack, the **Laptop** and **Headset** microphones are often the same.
- If the phone leaves Wi-Fi range, laptop sound returns after about 3 seconds.
- If two phones are plugged in by USB, AuxShift uses the first one it finds.
- AuxShift has mainly been tested on Windows 11 with a Pixel 8 on Android 17.
