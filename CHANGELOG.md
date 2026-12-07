# Changelog <img src="assets/emblem.png" height="48" align="right" alt="tinnos-debloat"/>

![Version](https://img.shields.io/badge/version-2.9.0-dab467.svg)

<details>
<summary><strong>Index</strong></summary>

- [Unreleased](#unreleased)
- [2.9.0 — 2026-12-07](#290--2026-12-07)
- [Historical Release Notes](#historical-release-notes)

</details>

## Unreleased

## 2.9.0 — 2026-12-07

### Changed

- Organize the interface into Pickups, No More Wasps and Camera Mode, with a persistent preview/log workspace, measured CPU/RAM charts and a default-No deployment confirmation.
- Keep added local installers visibly checked; removal uses their X control. Wallpaper and lock-screen choices have independent previews and plain X controls.
- Preserve the first valid machine CPU/RAM reading in the baseline file and reuse it for BEFORE across runs.

### Fixed

- Show a single final completion summary for success, pending actions, errors or an invalid/missing report.
- Improve TranslucentTB acquisition, verification and startup handling, yellow-gold accent settings, dark Windows/apps/Office preferences and selected taskbar cleanup.

### Validation

- Compile the portable executable and verify read-only interface, baseline persistence and completion scenarios.
- Publish as a preview: local antivirus blocks the provisioning module import, so the full mocked provisioning suite and real-machine deployment remain unverified for this release.


### Documentation

- Simplify documentation presentation and remove project-origin narratives.

- Rename the repository, executable and displayed product to `tinnos-debloat`; retain existing runtime data paths, scheduled-task identifiers and run locks for compatibility.

- Standardize documentation with indexes, collapsible sections and root-level image assets.
- Document isolated VirtualBox execution, ISO requirements, snapshot preservation and portable VM distribution.

## Historical Release Notes

The following notes retain the existing project history; publication dates were not provided.

## Versions

<details>
<summary><strong>[See/Hide] Version 2.4.0 — Equip gear, remove wasps</strong></summary>

- Two explicit action lists replace App Action and Office options; unchecked actions stay untouched.
- Fixed Office exclusions for OneDrive, Access and both Outlook versions; Word, Excel, PowerPoint and OneNote remain included.
- Added Microsoft 365 Copilot's OfficeHub package to the selected Copilot removal and rechecks after Office installation.
- Waits for services to stop before disabling; final validation still requires stopped and Disabled.
- Small jade pendant reference, updated previews, scoped validation and configuration tests.

</details>

<details>
<summary><strong>[See/Hide] Version 2.3.2 — Remote Desktop Connection</strong></summary>

- Added a separate, opt-in removal for the built-in Remote Desktop Connection client (`mstsc`).
- Uses the Microsoft uninstaller on Windows 11 23H2+, with its restart prompt visible and no automatic-restart switch.
- Protects active client sessions and saved RDP files; reports pending removal until client binaries are absent.
- Remote Desktop Services (`TermService`) remains a separate checklist selection.

</details>

<details>
<summary><strong>[See/Hide] Version 2.3.1 — Startup and OEM utilities</strong></summary>

- GUI startup no longer sets console encoding; startup exceptions display a visible error dialog.
- Added a GUI-subsystem regression fixture with no console handles and a forced startup failure.
- Added Power Automate Store/desktop removal; Feedback Hub and Xbox Live remain covered.
- Added exact Dell/ASUS utility selections with publisher checks, registered MSI or signed quiet uninstallers, and final verification.
- Unsupported uninstallers and per-user desktop products receive manual instructions; Armoury Crate uses the official ASUS tool workflow.
- Updated documentation, error codes, previews and the portable executable.

</details>

<details>
<summary><strong>[See/Hide] Version 2.3.0 — Selectable cleanup and live activity</strong></summary>

- Fixed false ODT setup validation failures while retaining signed official tools.
- Expandable app/service checklist, protected app-data copies and all-user/provisioning verification.
- Services from the requested Services console list, with higher impact choices unchecked by default.
- Dark mode, hidden desktop icons, and hidden taskbar search/news/weather options.
- Drive-only shortcut configuration and verified installation outcomes.
- Live status, immediate errors, explicit success messages and elapsed installer time.
- Log and Errors replace the separate Results screen; independent tasks continue after failures.
- Updated error codes, tests, executable and interface previews.

</details>

<details>
<summary><strong>[See/Hide] Version 2.2.0 — Results inside the app</strong></summary>

- Fixed PT-BR Office configuration and removed language selectors.
- Only Start and Details action buttons, with Results, Errors and Log tabs.
- In-memory results replace saved deployment reports and launcher logs.
- Shared error catalog with recovery actions and native installer exit codes.
- Updated interface screenshot, tests and Tinnos Wasps naming reference.

</details>

<details>
<summary><strong>[See/Hide] Version 2.1.0 — Download and continue</strong></summary>

- Download-only default with optional app installation.
- Grouped action, language and Office settings; explicit mode choices and a clear primary action.
- Independent Office, Chrome and Drive operations; failures are skipped and reported.
- Official Microsoft archive fallback for unavailable Download Center discovery.
- PowerShell transfers with a Windows curl fallback and vendor signature checks.
- No automatic sign-in, activation or license-status query.
- Clear app outcomes and `CompletedWithIssues` status.

</details>

<details>
<summary><strong>[See/Hide] Version 2.0.0 — Tinnos</strong></summary>

- Independent project identity and portable executable.
- Minimal selection buttons with expandable execution details.
- Microsoft 365 Apps for Business and automatic official ODT downloads.
- Restore point verified before deployment changes.
- Process-scoped PowerShell setting for packaged scripts.
- Teams exclusion, data preservation, all-user checks and pending-action reports.

</details>


## Version 2.5.0 - Cleanup and appearance fixes

- Desktop icons, search and Widgets use each existing user's preference hive,
  including Windows Home and pre-24H2 builds. Effective conflicting policies are
  reported and preserved. Final verification re-reads the preferences.
- Dark mode, Yellow gold / Ouro Amarelo (`#FFB900`) accent and a solid Moss / Musgo
  (`#486860`) desktop background are selectable defaults. No wallpaper downloads
  or desktop file deletions are involved. Current-user refresh is requested;
  other active accounts may need sign-out/sign-in.
- Added Microsoft 365 companion apps (`Microsoft.M365Companions`), OneDrive,
  McAfee WebAdvisor and Dell Connected Service Delivery/Subagent. Expanded exact
  SupportAssist/Optimizer names; Optimizer and Remote Desktop Connection removal
  are now checked by default. Drivers and saved documents are preserved.
- Native vendor uninstallers can display their registered confirmation prompt if
  no supported quiet command exists. Remaining products are reported, not hidden.
- Per-user OneDrive uninstallers run through owning-user limited-token tasks,
  never as the administrator. Sign in and run Tinnos again to verify completion.
  OneDrive folders, online-only files and cloud contents are not deleted; files
  that are online-only remain accessible through the user's OneDrive account.
- Office installs Word, Excel and PowerPoint; OneNote is now explicitly excluded
  alongside Teams, OneDrive, Access and both Outlook variants. Existing matching
  Office is reconfigured when its exclusion list differs. No notebooks are deleted.

Use the rebuilt `tinnos-debloat.exe` and its checksum from this repository;
older downloaded executables contain older embedded scripts and catalogs.


## Interface and cleanup update (2.6)

The supplied Golden Compass Raider emblem appears in the header, window, taskbar and executable. Source artwork and the multi-resolution Windows icon live in `assets/`.

REMOVE WASPS now starts in Desktop mode, excluding Dell and ASUS actions. Laptop mode enables Other / None, ASUS and Dell. Choosing a vendor checks its catalog utilities, including MyASUS and Dell recovery helpers; review the list before Start because these can affect battery settings and recovery. Only that vendor is included in the generated configuration. Unknown products and drivers are not removed by broad name matching. Armoury Crate still reports the official complete uninstall-tool requirement rather than claiming a partial removal succeeded. CLI configurations continue to use explicit RemoveItems and are independent of GUI filtering.

Windows Search has separate indexing and full Search UI actions. Full blocking uses Microsoft's DisableSearch policy, with indexing stopped separately. It requires updated Windows 11 Pro/Enterprise/Education 24H2 (KB5062660, build 26100.4770) or newer and a restart. Unsupported editions/builds and conflicting existing policies are reported as errors. Verification proves the policy value, not that the currently running shell has reloaded it. After restarting, confirm Win+S and Start typing no longer open Search. Protected Windows binaries are preserved.

Policy reference: https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-search#disablesearch
To restore Search UI, remove the DisableSearch value at HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Search and restart (or change the centrally assigned policy). To restore indexing, set WSearch back to its prior startup mode and start the service.

Bing and Media Player cleanup: `Bing` removes the exact `Microsoft.BingSearch` app package; `MediaPlayer` removes `Microsoft.ZuneMusic` (Reprodutor Multimidia / modern Media Player, formerly Groove). Both are checked by default and included in the example CLI configuration. Movies & TV (`Microsoft.ZuneVideo`) remains a separate selection. These use existing all-user and provisioned-package removal with app-data backup and final absence verification. Media files outside app data are not targeted. Bing websites, Edge search-engine preferences and legacy Windows Media Player are separate from these Store apps.

Optional service cleanup: ASUS laptop mode exposes System Diagnosis, System Analysis, Switch, Software Manager, Optimization and App Service disable actions. AMD External Events Utility and AMD Crash Defender Service are available independently of manufacturer. Cryptographic Services (`CryptSvc`, Servicos de Criptografia) is also optional; this is not disk encryption or BitLocker. All nine actions remain unchecked, including after choosing ASUS, and are excluded from the example CLI defaults. The help button explains hotkey, battery, display, GPU recovery, Windows Update and signature-verification impacts. Existing service handling respects managed policy, does not force-stop dependencies, reports missing services as NotPresent, and verifies both stopped state and Disabled startup. Previous startup/state is retained in the operation result for manual restoration through services.msc. These changes do not disable any services on the development PC.


## Install and personalization options (2.7)

- **Install TranslucentTB** is an unchecked EQUIP GEAR option. Installation uses Microsoft's signed App Installer (`winget.exe`) and the exact Microsoft Store product `9PF4KZ2VN4W9`, then verifies the installed package identity and publisher for the account running this app. App Installer, Store access and applicable organization permissions are required. No application is downloaded from similarly named third-party websites. CLI `InstallItems` accepts `TranslucentTB`. Download mode saves the official GitHub `.appinstaller` bootstrap manifest; it is not offline application media and is not installed during download-only runs.
- **Wallpaper** and **Lock screen** are Equip Gear checklist entries. Checking Wallpaper opens the Windows image picker, then asks whether to use the same image on the lock screen. Check Lock screen separately to choose a different image. Unchecking clears the pending image choice (including a linked lock-screen image); rechecking opens the picker again. Cancelling the picker leaves the item unchecked. The desktop preview displays the chosen wallpaper; changes apply only after Apply changes. The worker validates/decodes the files and retains JPEG copies in the protected run's `Personalization` folder so deleting the source does not break the setting. Keep that run folder while using its wallpaper. These image choices apply to the account running the elevated app, not every local profile. Existing managed image restrictions are preserved and reported. A custom wallpaper takes precedence over the selected Moss solid background for the run. The lock screen uses the Windows LockScreen API and compares its image stream hash to the copied image; an unverified result is reported as an error. CLI configs can specify `WallpaperPath` and `LockScreenPath`; omit them or use empty strings to leave images unchanged. Download-only mode does not apply image changes.
- **Hide Start menu content** is an unchecked REMOVE WASPS option (`EmptyStartMenu`). It applies an empty pinned-app policy and hides Recommended and All apps for existing non-special local profiles; it does not uninstall programs or delete Start-menu shortcuts. It requires updated Windows 11 Pro/Enterprise/Education 24H2 with KB5062660 or later. Conflicting local/central policies and unsupported editions are reported rather than overridden. Sign out or restart after applying. Verification checks the policy/preferences, not the running shell's visual state. The text **Todas as seções Iniciar estão desativadas** is generated by Windows, and its wording/appearance depends on the installed Start menu version; older layouts may show an empty pinned area instead. Account and power controls remain available. To undo the Start policy, remove the values `ConfigureStartPins` and `HideRecommendedSection` under each affected user's `Software\Policies\Microsoft\Windows\Explorer`, and `NoStartMenuMorePrograms` under `Software\Microsoft\Windows\CurrentVersion\Policies\Explorer`, then sign out. This releases the policies but does not reconstruct your previous pin arrangement.

Official references:
- https://github.com/TranslucentTB/TranslucentTB
- https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-start
- https://learn.microsoft.com/en-us/uwp/api/windows.system.userprofile.lockscreen.setimagefileasync

Development checks use mocked installation, image-setting and policy operations. The live checks only downloaded the official TranslucentTB manifest and read the existing lock-screen stream; no apps, images, Start settings or services were changed on the development PC.



## Interface refresh (2.8)

The main window has three cards: **Equip Gear**, **Remove Wasps**, and a live **Desktop Preview**. The logo aligns with **TINNOS DEBLOAT**. The idle status line, unchanged-image labels, separate image buttons and header help button have been removed. Progress and errors remain available through **Activity** during and after a run.

Both action columns have **Select all** and **Clear all**. Equip Gear includes the program choices plus Wallpaper and Lock screen; selecting all runs the same image-picker/confirmation flow, while cancellation keeps an image unchecked. Image entries never enter `InstallItems`. Remove Wasps groups actions under expandable **Apps**, **Services**, **Windows & appearance**, and **Manufacturer apps**. Collapsing a section preserves its checked actions. Bulk selection applies to every available section, including collapsed sections, but never includes another manufacturer's hidden actions. Select all also selects optional/high-impact service and policy actions; review the sections before applying changes. Switching device or manufacturer retains your selections for when that profile is shown again, but only currently available actions are serialized.

The desktop preview shows the selected wallpaper and representative taskbar icons for the chosen programs, with a translucent-taskbar illustration when TranslucentTB is checked. It is a preview of the plan, not a live capture, an installation result, or a request to pin programs on the real taskbar. Checkboxes use custom drawing while retaining keyboard and accessibility behavior. Long cleanup labels can be read in full by hovering over the row. No image, installation or cleanup changes happen while selecting or previewing options.
