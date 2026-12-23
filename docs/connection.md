# Connection between the apps

The desktop app runs a small web server (`src/WebRemote.cs`) that only this laptop can reach. adb makes it available on the phone as `http://localhost:8765`. Nothing is opened to the Wi-Fi network.

## Reading the state

`GET /state` answers:

```json
{
  "on": true,
  "mode": "Phone",
  "connected": true,
  "status": "Phone connected by USB",
  "phone": 100,
  "laptop": 100,
  "mic": "Laptop",
  "micNote": "Using the laptop's own mic",
  "cable": true
}
```

`on` is the master switch. `phone` and `laptop` are volumes from 0 to 100. `cable` says whether VB-CABLE is installed.

## Sending a command

`POST /do` with the header `X-AuxShift: 1` and one of these as the body:

| Body | Values |
|---|---|
| `on=` | `1` or `0` |
| `mode=` | `Laptop`, `Phone`, `Both` |
| `mic=` | `Phone`, `Laptop`, `Headset` |
| `phone=` | 0 to 100 |
| `laptop=` | 0 to 100 |

While AuxShift is off, only `on=1` is accepted.

The answer is the new state. The body can have at most 100 bytes, and its length must be sent.

| Answer | Meaning |
|---|---|
| 200 | Done |
| 400 | Unknown command or value, or the phone microphone without VB-CABLE |
| 403 | Wrong `Host`, or the header is missing |
| 404, 405 | Unknown address or method |

## Protection

- `Host` must be `localhost:8765`, and commands need the `X-AuxShift` header. This keeps websites open in a browser from controlling AuxShift.
- Other apps on the phone or laptop could still use it. Turn off **Settings > Phone remote** if that matters to you.

## Reports to the phone

After each mode change, the desktop app sends an Android broadcast through adb to `LaptopReceiver`, with `mode`, `connected` and `fresh`. `fresh` marks a new connection and brings back a notification that was swiped away.

## Adding a command

1. Handle it in `FromPhone` in `src/AuxShift.cs`. Return `false` for invalid values.
2. If the phone must see the value, add it to `State()` in `src/WebRemote.cs`.
3. Add it to `DesktopState` in `flutter/lib/desktop.dart`, then to `remote.dart` and `home_page.dart`.
4. Extend the tests in `flutter/test/`.

Update both apps together: the phone app shows "Not connected" if a field it expects is missing.
