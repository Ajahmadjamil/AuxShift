# Third-party software

AuxShift's own code is under the [MIT License](LICENSE). The `AuxShift.exe` download also contains an unmodified copy of the official scrcpy 5.2 Windows package. It writes it to the `scrcpy` folder next to itself on the first start. Its parts keep their own licenses:

| Component | License | Source |
|---|---|---|
| scrcpy 5.2 | Apache 2.0 (`scrcpy/LICENSE.txt`) | https://github.com/Genymobile/scrcpy/tree/v5.2 |
| FFmpeg 9.1 libraries | LGPL 2.1 or later | https://ffmpeg.org/releases/ffmpeg-9.1.tar.xz |
| SDL 3.4.22 | zlib | https://github.com/libsdl-org/SDL/tree/release-3.4.22 |
| libusb 1.0.30 | LGPL 2.1 or later | https://github.com/libusb/libusb/tree/v1.0.30 |
| adb (Android Debug Bridge) | Apache 2.0 | https://android.googlesource.com/platform/packages/modules/adb |

scrcpy's build scripts for these libraries are in https://github.com/Genymobile/scrcpy/tree/v5.2/app/deps. The library DLLs are separate files, so you can replace them with your own builds.
