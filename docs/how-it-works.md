# How AuxShift works

## The parts

```
Phone                                          Laptop
-----                                          ------
Playing apps --> scrcpy server --+         +--> scrcpy.exe --> headphones
                                 |         |
AuxShift helper (pause, keys) ---+-- adb --+--> AuxShift.exe (modes, volume, windows)
                                 |  (USB   |
AuxShift phone app (remote) -----+  or     |
                                    Wi-Fi) |
Phone microphone ----------------+         +--> VB-CABLE --> laptop apps
```

`adb` is Android's debugging connection. All traffic between phone and laptop goes through it, over the cable or Wi-Fi.

## On and off

The master switch is in the window and in the phone app. When it is off, AuxShift stops the stream, the helper and the phone microphone, and puts the Windows mixer and default microphone back. It still watches for the phone so the phone app can turn it on again. When it is on, it finds the phone and starts the service.

## Sound from the phone

1. AuxShift looks for the phone, by USB first and then by Wi-Fi.
2. It starts `scrcpy.exe` without video or control, only for uncompressed sound.
3. scrcpy plays the sound as a normal Windows app. While it does, the phone itself is silent.
4. If the stream stops, AuxShift tries again about every 2 seconds.

## Switching

AuxShift does not start or stop the stream when you switch. It mutes apps in the Windows volume mixer:

- **Laptop** mutes scrcpy and asks the phone to pause.
- **Phone** mutes every other laptop app, except those under **Audible apps**.
- **Both** mutes nothing.

That is why switching is immediate. If you unmute an app by hand in Phone mode, AuxShift leaves it alone.

Windows remembers mutes and volumes for each app. AuxShift therefore writes down what it changed before changing it, so it can undo everything even after a crash.

## The phone helper

`AuxHelper` runs on the phone while it is connected:

- To pause, it takes audio focus, as a phone call does. Giving focus back lets the app resume.
- It sends the previous, play/pause and next keys.
- It answers a ping about every 0.7 seconds. On Wi-Fi, 3 seconds without an answer means the phone is out of reach, and laptop sound comes back. After 10 seconds AuxShift reconnects.

If Android stops the helper, AuxShift starts it again after about 2 seconds.

## The phone microphone

A second scrcpy server records the phone's microphone. AuxShift plays it into VB-CABLE's "CABLE Input", and laptop apps hear it as the microphone "CABLE Output". About 60 ms is kept in reserve to avoid dropouts.

Installing VB-CABLE can make it Windows' main speaker, which causes silence. AuxShift checks this about every 5 seconds and moves the sound back to the headphones or speakers.

## Remote control from the phone

See [Connection between the apps](connection.md).
