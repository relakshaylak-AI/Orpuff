# Kiki

Kiki (formerly Radial Wheel) is a Windows tray launcher. Open your apps with a keyboard shortcut, organize them into groups and choose between Galaxy Burst and a compact radial menu.

## Install Kiki 1.5.0

[Download Setup.exe](Setup.exe) · [SHA-256 checksum](Setup.exe.sha256) · [Installation and removal](source/installer/INSTALL.md)

This unsigned preview targets Windows 11 x64 with .NET Framework 4.8.1 and Windows Script Host COM. Follow Windows security guidance. Independent clean-PC testing is pending.

1. Exit Kiki or Radial Wheel from the tray. Back up `%APPDATA%\RadialWheel` before switching. Both apps share that profile.
2. Open **Setup.exe** and select **Next**. Choose whether to start at sign-in, then select **Install** and **Finish**.
3. Open **Kiki** from Start. Your existing shortcut and groups are kept. On a new profile, choose an available shortcut.

To remove Kiki, use **Settings → Apps → Installed apps**. Personal settings are retained.

## Development

Open the [source folder](source/) and run the [build and test commands](source/README.md) from that directory. The local tests exercise the wizard with isolated files and simulated registration. Live sign-in, global shortcut registration and removal through Windows Settings still need independent verification.
