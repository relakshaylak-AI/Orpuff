# Orpuff 2.1.4 for Windows

This is an unsigned, per-user installer candidate. Target Windows 11 x64
with .NET Framework 4.8.1, an interactive desktop, Windows Script Host
COM (WScript.Shell), a writable user profile, Start Menu and HKCU.
No runtime is bundled. No administrator account or compiler is needed to
install. Managed systems, other Windows versions, alternate architectures
and independent clean PCs have not been qualified.

Orpuff upgrades registered Kiki installations in place and renames owned shortcuts.
Both use the same profile. Exit the older launcher before opening Orpuff.

## Install

1. Use a trusted local copy of Setup.exe.
   Compare Get-FileHash output with the SHA-256 sidecar. A checksum
   alone does not establish publisher identity. Respect Windows warnings
   and local policy.
2. If you already use the portable app, privately back up the entire
   %APPDATA%\RadialWheel folder. If switching sign-in to the installed
   app, disable startup in the portable app first. Exit from the tray.
   Leave the portable EXE where it is. Setup never imports or deletes it.
3. Run the setup EXE from outside its destination as the intended
   Windows user. Select Next. Type a new or empty local folder, or click
   Browse. Review the final path, required space and available space.
   Choose the optional desktop shortcut and check the startup
   box only if wanted. Select Install, then Finish. Setup preserves an existing
   matching entry and leaves another copy's entry alone.
4. Open Orpuff from Start. Setup does not launch it. Opening the
   app uses the same roaming profile as portable copies and may update
   discovery data. Existing keyboard preferences are read from that
   profile. On first use choose a free shortcut. Change startup later
   from the tray or Settings.

Setup places Orpuff.exe and Setup.exe in your selected folder, by default
%LOCALAPPDATA%\Programs\Orpuff. It adds Orpuff.lnk to the
current user's Start Menu Programs folder and registers Installed apps
under HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Kiki for upgrade compatibility.
Opt-in uses the RadialWheel value of HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
Windows startup policy can still prevent sign-in launch.

Use a writable local folder such as D:\Orpuff, up to 205 characters.
Drive roots, network shares and junctions are excluded. Browsing to a
drive root or a populated parent normally adds an Orpuff subfolder.
Space estimates include the two executables and 1 MiB of working space.
Keep the selected drive connected when running, updating or removing Orpuff.

## Update and recovery

Updates and repairs start with the registered location. To move
to a new or empty folder, exit Orpuff, run the downloaded Setup.exe from
outside the installed folder, select Next, browse or type the new path
and select Move and update. Keep both drives connected. Setup updates
owned shortcuts and sign-in registration. Your profile is retained.
The desktop shortcut is optional. Setup leaves unrelated shortcuts alone.

Back up the profile, exit via the tray and run the newer setup. Only
installations with the matching registration and destination are eligible
for in-place replacement. A portable build is a separate installation.
Setup checks existing executable hashes and shortcut target. It refuses
downgrades, unexpected files in place of owned binaries, and active
Orpuff, Kiki and RadialWheel processes. Same-version setup can replace missing binaries
and recreate a missing shortcut. Existing unrelated directories are
not adopted. Move personal files to safety before resolving a conflict.

Setup attempts rollback on ordinary write failures. It cannot guarantee
recovery from power loss, rollback errors, concurrent edits or corruption.
For manual rollback, uninstall, then use the retained earlier installer
or portable copy. Restore a matching profile backup with all copies closed.
Keep this installer for recovery. Running the original package with
/uninstall also prompts for removal if installed Setup.exe is missing.

## Uninstall

Exit the tray app. In Settings > Apps > Installed apps select Orpuff
and Uninstall, then confirm. This removes the registered files, shortcut,
owned sign-in entry and registration. Unknown files and the shared profile
remain. The installed uninstaller runs a temporary copy named
Orpuff-Remove-<GUID>.exe that may remain in %TEMP% after exit.
A policy blocking execution from Temp may require the original setup
package with /uninstall. If you want to erase the shared profile, first
verify no portable copy needs it and back it up privately.

## Scope and support

The setup code performs local operations only. The profile can reveal app
names, shortcuts, paths and arguments. See ../README.txt for controls,
app discovery limits, privacy and troubleshooting. Use the steps above
for installed copies. Browser checkout requires the production service to be available. Report problems
to orpuff.support@gmail.com with version, Windows build, failed step and redacted error.

## Build and verification

Follow ../README.md from the source root. Build-Release.ps1 creates the
installer and portable package from the same executable. Keep the version
in Setup.cs, RadialWheel.cs, README.txt and Test-Release.ps1 aligned.
LifecycleTests.cs references the actual setup assembly and exercises its
Installation class against private directories and an in-memory Registration.
The prior version is simulated by changing the registration version.
No setup entry point, live registry adapter, sign-in, Windows Settings
removal worker, Start Menu launch or global shortcut is exercised.

Before distribution, test a standard user on a clean Windows 11 x64 VM,
install through both startup choices, inspect Installed apps, launch from
Start, check discovery and hotkeys, sign out and back in, upgrade from a
real earlier installed build, then remove via Settings. Verify cleanup
and preserved user data. Validate publisher signing and policy behavior
separately.



## First use in 2.0

Choose interests on a new profile, or select Manual setup. Existing profiles
skip onboarding. Use the tray menu to open Discover Apps or Quick access
interests. Settings > Move saves manual group choices. Review app groups
is optional for older layouts. Back up the profile before updating.
