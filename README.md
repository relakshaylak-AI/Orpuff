<p align="center"><img src="source/Kiki.png" alt="Kiki" width="320"></p>

# Kiki

Kiki is a Windows tray launcher. Open your apps with a keyboard shortcut, organize them into groups and choose between Galaxy Burst and a compact radial menu.

## Install Kiki 1.6.2

[Download Setup.exe](Setup.exe) · [SHA-256 checksum](Setup.exe.sha256) · [Installation and removal](source/installer/INSTALL.md)

This unsigned preview targets Windows 11 x64 with .NET Framework 4.8.1 and Windows Script Host COM. Follow Windows security guidance. Independent clean-PC testing is pending.

1. Exit Kiki or Radial Wheel from the tray. Back up `%APPDATA%\RadialWheel` before switching. Both apps share that profile.
2. Run the downloaded **Setup.exe** outside the installed folder and select **Next**. Use **Browse** or type a new or empty folder. Setup shows the required and available space. Choose whether to add a desktop shortcut or start at sign-in.
3. Select **Install** for a new installation. If Kiki is already installed, keep the existing folder to update in place or choose a different folder and select **Move and update**. Select **Finish**.
4. Open **Kiki** from Start. Your existing shortcut and groups are kept. On a new profile, choose an available shortcut.

To remove Kiki, use **Settings → Apps → Installed apps**. Personal settings are retained.

## Development

Open the [source folder](source/) and run the [build and test commands](source/README.md) from that directory. The local tests exercise the wizard with isolated files and simulated registration. Live sign-in, global shortcut registration and removal through Windows Settings still need independent verification.
