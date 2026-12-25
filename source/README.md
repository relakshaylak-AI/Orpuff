# Orpuff

Orpuff is a Windows tray launcher. Press a shortcut to open a wheel of
app groups, then select an app with the mouse or keyboard. Choose the
full-screen Galaxy Burst layout or a compact radial menu. Animations are
optional.

**2.1.2 is an unsigned release candidate.** The local test suite uses
simulated profiles. Independent clean-PC testing is still pending.
See [installation and removal](installer/INSTALL.md) for the per-user setup EXE.

## Build

The 2.1.2 candidate uses -MerchantFile with -LicenseOnly to embed only
the public verification key. Sales require a separate future build.
The default build has payments disabled. See [merchant setup](payments/README.md)
for the optional ₹45 browser checkout. Node.js 24 is needed to run the payment
tests and the separate checkout service. End users only need Windows.

Use a Windows 11 x64 development machine with an interactive desktop,
PowerShell, .NET Framework 4.8.1 and the Framework64 C# compiler at
`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.
Use a trusted local checkout. .NET Framework can refuse to load the test
assembly from paths it treats as remote, including some virtualized temp
folders. Run from the repository root in a PowerShell session permitted
to run reviewed local scripts.

```powershell
.\Build-Release.ps1
.\Test-Release.ps1 -Version 2.1.2
```

The first command embeds Orpuff.ico and generates the window header from it,
compiles the x64 Windows Forms application and writes a standalone installer, portable ZIP and
SHA-256 sidecars to `dist/`. It refuses to overwrite an existing release.
Keep previous artifacts elsewhere before rebuilding the same version.
A rebuild can produce a different checksum. No external packages are fetched.

To use the app, extract the ZIP into a separate folder and open
`Orpuff.exe`. The optional batch file starts an adjacent EXE and
does not build from source. See [the portable guide](README.txt) for
installation, controls, discovery, privacy, upgrade, rollback and removal.

## Tests and scope

Only run the test script against a trusted local build. It loads the
packaged assembly and executes test programs. The script checks the
archive, version, hotkey parser, offscreen rendering and startup guard.
It runs the batch helper with no executable, then with a harmless stand-in.
The missing-EXE diagnostic is expected.

Separate builds with `DISCOVERY_TESTS` use isolated profiles and disable
global hotkey registration. They test simulated app installations, folder
watching, grouping, saved settings, navigation, animation and icons.
The icon suite expects local Windows package assets, including Paint,
Photos, Clock, Snipping Tool, Weather, Store, Sound Recorder and Calculator.
Shortcut tests use Windows Script Host COM. Restricted systems or missing
apps may affect these tests. Test outputs under `build/` are disposable.

The standard test command does not start the production tray app or change
sign-in settings. The optional standalone icon-test switches can open
Calculator or Character Map. The suite does not establish live hotkey
availability, startup at sign-in, publisher trust or clean-PC compatibility.

The installer checks use the compiled setup engine, a real shortcut in a private folder and simulated registration. Temporary QA directories are removed after the suite.

## Source map

- `RadialWheel.cs` contains the launcher, settings, discovery and rendering.
- `Build-Release.ps1` and `Test-Release.ps1` drive packaging and checks.
- `BurstTests.cs`, `DiscoveryTests.cs` and `IconTests.cs` exercise app behavior.
- `tools/` contains the icon exporter, batch probe and additional checks.

## Privacy and review

Normal launches use the same per-user profile across copies of the app.
Keep the entire `%APPDATA%\RadialWheel` folder private. It can contain
application names, paths, arguments and keyboard preferences. Do not
commit local builds, shortcuts, credentials, logs or personal screenshots.
The ignore rules allow only reviewed paths. Update them deliberately when
adding source files and inspect staged changes before committing.



## Quick access in 2.0

The launcher embeds AppCatalog.tsv. To extend it without recompiling, put
AppCatalog.tsv in %APPDATA%\RadialWheel with one line per category. Use
the exact group name, one tab and one or more app names separated by |.
For example, the following row recognizes two product labels.

~~~text
Code	Example Editor|Example IDE
~~~

Only names are read. Commands, installers and web addresses are never run
by the catalog. Local files up to 256 KiB are refreshed on the next scan.
Changes affect future matches. Existing placements remain in the profile.
QuickAccess.cs contains offline ranking, eligibility checks, pinning and UI.
QuickAccessTests.cs exercises crowded profiles with local synthetic data.
Confidence levels are rules, not measured probabilities. File and package
checks cannot predict missing dependencies, licensing or Windows policy.
