ORPUFF 2.1.1
Portable edition for Windows x64  |  Unsigned release candidate

Orpuff Free includes discovery, groups, shortcuts, themes and floating icons.
Orpuff Pro adds the interactive cloud for a single INR 45 payment.
In merchant-enabled builds, open Orpuff Pro in the tray menu to pay through
Razorpay in your browser. Download OrpuffPro.orpuff and import it in that window.
Keep a private backup. A valid license works offline without a subscription.
If charged without a download, use Retrieve license in the same browser
within 24 hours. Avoid paying twice. The unconfigured preview cannot charge you.

This is a local evaluation build. Independent clean-PC validation is pending.
No installer, administrator setup, compiler or Python is required to run it.

REQUIREMENTS AND SCOPE

Target environment: Windows 11 x64 with a graphical desktop, .NET Framework
4.8.1, a writable roaming profile and access to the Windows Shell. This is
a conservative target, not a verified minimum. The runtime is not bundled.
Other Windows builds, ARM64, 32-bit Windows, Windows 10,
managed environments and remote sessions have not been qualified. There is
no macOS or Linux build.

The app uses Windows Forms, GDI+, native Windows APIs, Explorer and local
package resources. Restricted Windows Script Host or Shell COM access may
limit shortcut resolution, discovery and icons. No online account is required.

FIRST RUN

1. Use only a trusted copy. This build has no publisher signature. Windows
   may warn or block it. Follow local policy and do not bypass protections.
   A SHA-256 comparison with a separately trusted checksum can detect changes
   but does not authenticate a publisher.
2. Extract the whole ZIP to a new, stable per-user folder outside the ZIP.
   Keep it separate from older versions. Do not run from a temporary preview.
3. Double-click Orpuff.exe. START-HERE.bat is an optional shortcut.
   It starts the adjacent executable and does not install or compile anything.
   If an older copy is running, use its tray menu to exit it first.
4. On a new profile, select your interests or choose Manual setup for no
   automatic additions. Orpuff opens Settings so you can choose
   the opening key. Ctrl+Alt+Space is the initial suggestion. Use an unused
   combination, then Save. A plain letter can interfere with normal typing.
   An existing profile keeps its saved shortcut if Windows accepts it.
   Shortcuts need a final key such as Q, Space or F8. Modifier-only
   combinations and invalid key codes are rejected before registration.
5. Look for the Orpuff cloud in the notification area, including hidden
   icons. Start with Windows is optional. It is separate from automatic
   discovery and needs a stable path to the executable.

USING THE WHEEL

Press the configured shortcut to toggle the wheel. Click a group, then an
app. A single-app group launches immediately. Use arrows and Enter, or
1-9 and 0 for the visible positions. Scroll or use Page Up / Page Down to
change group pages. Esc or Backspace goes back or closes. Right-click on
the wheel to dismiss it. Right-click the tray icon for Settings or Exit.

Settings controls the hotkey, startup, groups, apps, layout, theme, automatic
discovery and animations. Turning off animations disables the opening burst
and floating motion. The wheel shows ten groups per page and up to eight
apps per page inside a group. Scroll or press Page Up / Page Down inside
a group for more apps. A category can span several pages.

QUICK ACCESS

Right-click the tray icon and choose Quick access interests to adjust which
groups get automatic additions. Existing groups and apps stay in place.
The first run preselects Web, Code, AI, Office & Work and Chat.
Manual setup turns off automatic scans. Re-enable them in Settings if wanted.

Discover Apps shows available suggestions and overflow. Search by name or
group. Select an app, choose or type a group, click Add to group, then Save.
Include unclassified apps shows low-confidence entries only on request.
The registry is a source of suggestions only. Check the displayed target
before pinning an app. To change a placement, select an app in Settings,
choose Move, pick a destination, then Save. Manual choices take precedence.

Only high-confidence matches with a usable launch target are added
automatically. Automatic additions stop at eight entries per group and
ten groups. Manual additions can span pages. Missing local shortcuts and
known unavailable targets are hidden from the wheel on refresh, while
their saved entries are kept. A scan cannot guarantee a successful launch.

DISCOVERY AND LIMITATIONS

The initial scan checks known executable locations, both Start Menu Programs
trees, supported Steam game URL shortcuts and packaged entries exposed by
Windows AppsFolder. Automatic discovery is initially on. It checks at launch,
about five seconds after Start Menu activity settles and every ten minutes
while running. Scans may be deferred while Settings is open. Close Settings
and choose Rescan for new apps in the tray for a manual check. To disable
background scans, clear Automatically add newly installed apps and save.
That setting does not download or update Orpuff.

Local classification uses exact catalog names, shortcuts, installation
directories, Windows version information, package identifiers and available
category hints. It never downloads rules or sends an app list to a server.
Apps you launch may have their own internet requirements.

Automatic discovery prioritizes recognized apps. Editors and developer tools
go in Code. Standalone AI assistants and generation tools go in AI.
Unrecognized shortcuts, installers and background utilities are skipped.
Add missing apps manually in Settings. Browser-only sites require installed
shortcuts with recognized names.

For an existing wheel, choose Review app groups from the tray. Review
proposed moves and explicitly select any apps you want to hide. Custom
groups are skipped. Standard group names and numbered versions are eligible.
Applying saves a before-review backup next to config.txt. No app is uninstalled.

Grouping uses names, known aliases, target paths and selected game launch
arguments. It cannot identify every application or edition. Portable apps,
custom folders, games without shortcuts, localized names and restricted
folders can be missed. Different apps can be merged or duplicated. Existing
entries are not automatically reorganized or removed when uninstalled.
Review the groups, add missing apps manually and remove stale entries in
Settings. Removing an entry does not uninstall the application.

Icons come from local package assets and Shell resources. Missing resources
can result in generic icons. Restart after an icon changes. Fullscreen apps
may interfere with overlays and global shortcuts. Mixed display scaling,
large libraries and extended resource use need more testing.

DATA AND PRIVACY

The working profile is in %APPDATA%\RadialWheel for the current Windows user.
config.txt contains groups, names, target paths, shortcut and preferences.
removed-apps.txt can hold names, paths and launch arguments to prevent
unwanted re-additions. Older files and backups may also exist. Files are
plain text and the Windows profile may roam. Treat them as private. Only
use trusted shortcuts and configuration files because they control launches.

The launcher reads local app registrations, shortcuts and icon assets. It
uses Windows hotkey registration and has no built-in telemetry, cloud sync,
download service or automatic crash reporting. Windows, shortcut targets
and apps you open can have their own network and privacy behavior.
Start with Windows uses the RadialWheel value in the current user's
Software\Microsoft\Windows\CurrentVersion\Run registry key.

UPDATING OR MOVING

1. Back up the entire profile folder privately and keep the previous app
   folder. Save Settings, note the startup preference, turn off Start with
   Windows if enabled and choose Exit in the tray. Do not force-quit.
2. Extract the next version separately. Start its EXE under the same Windows
   account. Versions share the profile. A startup scan may add new entries.
3. Verify the hotkey, apps and settings before restoring Start with Windows.
   Moving the folder does not automatically update the sign-in path.
4. For a different PC, start with a fresh profile. Old absolute paths and
   hotkeys can be invalid there. The portable ZIP contains no user profile.

ROLLBACK AND RECOVERY

Disable startup for the new build and exit it. Keep a private copy of
the current profile, then restore the pre-update profile folder while
both versions are closed. Run the previous EXE and restore startup if
desired. Restoring an older profile discards changes made after that backup.
For a damaged profile, exit first and rename the folder to keep a backup.
The next launch creates a new profile. An old process that is still
running can prevent startup. Use its tray menu to exit normally.

UNINSTALL

Turn off Start with Windows first. Choose Exit in the tray and remove the
extracted program folder. Settings remain for future use. To erase them,
back up any needed files and remove only %APPDATA%\RadialWheel after all
versions have exited. This also affects any other copy under that account.
If the folder was deleted before disabling startup, restore the EXE to
its previous location, run it, disable startup and exit before removal.

SUPPORT

For a key conflict, open Settings from the tray and choose another shortcut.
For a missing app, verify its installation, rescan and try Add app. For
startup failures, check the runtime, folder permissions and local policy.
Contact the person who provided this build through your existing channel.
No public help desk is configured. Include version 2.1.1, Windows build,
display scaling, steps to reproduce and redacted errors. Do not send the
profile, private paths, unredacted screenshots or credentials.
