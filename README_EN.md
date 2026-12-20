# CozyTing Link · Windows and Android

[简体中文](README.md) · [日本語](README_JA.md) · [Downloads](https://github.com/matrix-matrix/cozyting/releases/tag/link-v0.6.3) · [Build instructions](docs/link/build.md)

This unofficial fork of [JasirVoriya/cozyting](https://github.com/JasirVoriya/cozyting) builds on [v0.9.14](https://github.com/JasirVoriya/cozyting/releases/tag/v0.9.14) plus the upstream projection fix at [a0e3357](https://github.com/JasirVoriya/cozyting/tree/a0e3357e9baa71d9eb1594a17f46366be7857fbb). It adds a Windows sender and a local phone-to-PC mixer. Most new controls use Chinese labels.

[Windows 0.6.1 x64](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/CozyTing-Windows-0.6.1-x64-Setup.exe) · [Android 0.9.14+smart.14.3 arm64](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/CozyTing-Link-Android-0.9.14-smart14.3-arm64-v8a.apk) · [SHA-256](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/SHA256SUMS.txt)

CozyTing Link uses `io.github.matrixmatrix.cozyting.link` and installs alongside the original `com.cozyting.app`. Keep the original app installed. Pair and grant permissions separately in Link. One ongoing notification handles casting and PC control in Link. Stop the other app before casting to the same room. The Windows installer is unsigned. Verify the files before installing.

The Link launcher now has a blue background. On the home screen and the casting notification panel, tap the control row or the gear on its right to open PC settings. [View previews](docs/link/android.md#图标和电脑协同入口). You can install this APK over the previous Link version.

## Getting started

1. Connect your computer, phone and MiPlay receivers to the same trusted home network. Windows 10 version 2004 or later requires [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0). Choose system loopback, or install [VB-CABLE](https://vb-audio.com/Cable/) separately for the virtual output.
2. On Android 10 or later, use global playback capture with system consent. Android 11 and later can use a paired wireless debugging helper. Single-app isolation requires Android 13 or later. This fork recognizes the Google Play edition of Fanqie Reader and can recover audio tracks that were already playing at switch time.
3. Open 电脑协同 on the phone and 手机协同 on Windows. Check the certificate fingerprint on both devices before entering the temporary code on the phone. Remote control and audio reception have separate permissions. Choose 加入混音 to send phone audio to the PC.
4. Windows mixes both sources and sends one stereo program to the selected rooms. Adjust source levels independently. Setting the master volume overwrites the level in every selected room. Use per-room delay for speakers that play early. 手机接管 returns casting to the phone.

The optional volume-key accessibility service handles volume keys during casting. You can enable it manually in Android settings. On-demand toggling of that service and wireless debugging requires the powerful `WRITE_SECURE_SETTINGS` permission and compatible system behavior. These controls are optional. [Setup and revocation guide in Chinese](docs/link/android.md).

The mix was heard on one real Xiaomi Smart Home Screen 10. Two simulated receivers were used to check group timing and recovery. Only MiPlay-compatible receivers are supported. See [source and changes](docs/link/changes.md) and [AGPL-3.0-only](LICENSE).

## Optional Android permission

**Manual** · Enable background volume controls in Link. If needed, enable the Link volume-key service under Android Accessibility and turn it off there when finished. For seamless capture, pair wireless debugging and toggle it in Developer options. These manual controls need no additional ADB grant.

**Automatic** · Only if you trust the installed APK and this computer, connect one USB-debugging phone and confirm the USB dialog. The commands below use PowerShell in the [Platform-Tools](https://developer.android.com/tools/releases/platform-tools) directory. [WRITE_SECURE_SETTINGS](https://developer.android.com/reference/android/Manifest.permission#WRITE_SECURE_SETTINGS) can change multiple protected system settings. Link uses it to manage its own accessibility service and wireless debugging. It does not replace wireless pairing or user consent.

```powershell
.\adb.exe -d shell pm grant io.github.matrixmatrix.cozyting.link android.permission.WRITE_SECURE_SETTINGS
.\adb.exe -d shell "dumpsys package io.github.matrixmatrix.cozyting.link | grep 'android.permission.WRITE_SECURE_SETTINGS: granted='"
```

Check for `granted=true`. In Link, separately enable the on-demand switches you need. For temporary volume keys, start with the accessibility service off and background volume controls on. For wireless debugging, keep Developer options enabled and connect to trusted Wi-Fi.

**Revoke** · End casting and remote control, turn off both automatic switches, and check the services in Android settings. Revoking alone will not turn off active services. Run the following command and repeat the check above.

```powershell
.\adb.exe -d shell pm revoke io.github.matrixmatrix.cozyting.link android.permission.WRITE_SECURE_SETTINGS
```
