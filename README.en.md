# Keisai (罫彩)

[日本語](README.md) | English

Keisai is a simple, ruled-notebook-style sticky note for Windows. It opens directly into an editable note and provides rich-text formatting, ten paper backgrounds, and monitor-configuration-aware window placement. It is a free Windows application for both personal and commercial use.

- Official download page: https://ytec.cloudfree.jp/forge/en/projects/keisai/
- Microsoft Store: https://apps.microsoft.com/detail/9PB166N90KQ8
- Supported systems: Windows 10 and Windows 11, 64-bit
- Distribution: Microsoft Store edition (recommended) and self-signed portable ZIP (supplementary)
- Portable installation: None; extract the ZIP and run `Keisai.exe`
- Network communication: None
- Source code: https://github.com/ytec-forge-commits/ytec-sticky-note
- Current Store edition: [1.6.0](https://apps.microsoft.com/detail/9PB166N90KQ8)
- Current direct edition: [1.7.0 (self-signed)](https://ytec.cloudfree.jp/forge/en/projects/keisai/)

This README and its screenshots describe **Keisai 1.7.0**.

![Keisai note and the history preview for restoring a selected page](docs/screenshots/overview-en.png)

## Display language

Keisai opens in Japanese when the Windows display language is Japanese, and in English otherwise. Choose **Settings → Language ▾** to select English, Japanese, or **Use Windows language**. Exit Keisai from the notification area and reopen it to apply the choice. The preference is local to this PC and edition. Notes, formatting, and recovery files retain their original content.

By default, long notes scroll inside a fixed window. In Settings, select “Expand the note downward as I type” to grow the note while keeping its top edge and width in place. When the bottom reaches the edge of the display’s work area, the text scrolls.

![Keisai settings](docs/screenshots/settings-en.png)

[Download the English user guide](output/pdf/Keisai-Manual-en.pdf). The portable ZIP also includes a plain-text copy.

## Features

- Bold, italic, underline, strikethrough, center alignment, and bulleted lists
- Multiple pages in one window, with independent content, rich formatting, and background per page
- Each page keeps its own undo (Ctrl+Z) and redo (Ctrl+Y) history while the note is open.
- Press Ctrl+F to search the current page, or check **All pages** to search every page. Choose a page excerpt to jump to the match. Enter / Shift+Enter moves to the next / previous match in the search field.
- Click the clock button (Insert date and time) on the toolbar or press Ctrl+Shift+D in the editor to insert the PC’s local date and time (e.g. 2026/12/02 14:35). Selected text is replaced. One undo restores it.
- Clear character formatting and paste as plain text (Ctrl+Shift+V).
- Every font installed on the PC, with frequently used fonts starred and listed first
- Five font sizes and ten text colors
- Ten backgrounds: Lemon, Sakura, Mint, Sky, Ivory, Lavender, Peach, Aqua, Gray, and Mocha
- Fixed line spacing that naturally aligns text baselines with the horizontal ruling
- An editable area that starts to the right of the red margin line
- Toolbar controls that follow the font, size, and color at the caret or selected text
- Natural wrapping for bulleted items and `Shift+Enter` for a line break within an item
- Automatic saving of text, formatting, background, window position, and window size
- Separate window placement profiles for different monitor configurations
- Configurable note storage, with the portable edition defaulting to the `data` directory beside the executable
- A `.bak` copy of the previously saved note
- A dedicated application icon and system-tray operation without a taskbar button

## System tray behavior

At startup, Keisai displays the note at its saved position and places its icon in the Windows notification area instead of the taskbar. Minimizing the window or clicking the close button hides the note without terminating the application. Double-click the tray icon to show it again. To exit completely, right-click the tray icon and select **Exit**.

## Portable data and window placement

By default, the portable build stores all pages, rich-text formatting, and page-specific backgrounds in `data/sticky-note.json` beside the executable. By default, the Microsoft Store build uses the app-specific Windows LocalState directory instead of the read-only package installation directory. Both channels use the same data format, but their storage locations remain separate and are not copied automatically.

### Choosing a folder and moving between editions (1.7.0)

In **Settings → Storage ▾**, choose **Copy to an empty folder and switch…** to copy all pages, formatting, backgrounds, backups and note history to an empty folder. Keisai verifies the copy before switching and retains the source. Exit via the tray. In the other edition choose **Open existing note…**, select that folder and confirm the page count. Both directions use the same steps. Window placement stays at the default location. Each PC and edition remembers its own selection. Copy Store-local data and recovery notes out before uninstalling.

If the note file is temporarily in use while you edit, Keisai shows **Unsaved**, keeps your text, paper color and pin setting in the window, and retries automatically. If another PC has changed the note, Keisai stops the write. If the file was already locked when Keisai opened and could not be read, release the lock and choose **Storage ▾ → Reload current note…**.

When sharing through Google Drive, use the updated build on each PC and wait for Drive to finish syncing before editing on another PC. Keisai checks the whole note file before saving. A conflict keeps your input on screen. Copy it to an empty folder or choose **Reload current note…** to reopen the current data. Offline PCs can each save before receiving the other's edits. Each keeps separate JSON revisions under `sticky-note-history`. Preserve both folders and open **Open note history…** to compare saved times, page counts and text excerpts. Select a row for excerpts from every page, or use **Add history files…** to include files from the other PC. Select a page and choose **Append selected page** to append it to the current note with its formatting, or choose **Restore all pages to another folder…** and an empty folder to restore the whole note. The history folder count and total size include JSON files that cannot be previewed. History includes earlier and deleted text and grows with use.

Windows shutdown preserves pending edits in a local recovery folder. Use **Choose a shutdown recovery copy…** to compare recovery copies by time and content, then append one page or restore the whole note to an empty folder.

The JSON file is not encrypted. Every page stores a Base64-encoded XAML package, RTF compatibility data, and searchable plain text. Single-page data created by version 1.5.4 or earlier is migrated into the first page without losing its formatting or background.

Updates are written through a temporary file, and the previous save is preserved as `.bak` before replacement. The first migration from the version 1 format also creates `sticky-note.json.v1.bak`, which is not overwritten by later saves.

Open **Position ▾** at the bottom right. The current display is preselected. Choose a display and press one of the nine positions to place the note inside its work area. A maximized note returns to its normal size, and a large note shrinks to fit. After connecting or disconnecting a display, reopen the picker once the layout has settled.

Window position and size are stored separately in `data/window-state.json`. Keisai creates a monitor-configuration identifier from monitor count, arrangement, resolution, work area, and display scaling, and retains up to twelve placement profiles. This allows, for example, a three-monitor home setup and a two-monitor workplace setup to restore different positions. The previous placement data is preserved as `window-state.backup.json`.

When an external monitor sleeps, disconnects, or reconnects, Keisai pauses placement saving until the monitor layout is stable. Temporary Windows-initiated moves or resizes do not overwrite the saved profile. Once the layout stabilizes, Keisai restores the position and size stored for that configuration.

When carrying the portable edition, copy the entire application folder. If your notes use a custom storage folder, preserve that folder too and select **Open existing note…** on the other PC.

## Starting with Windows

The Microsoft Store build uses the Windows package StartupTask. For the portable build, Keisai verifies a Y-TEC-signed runtime manifest and the SHA-256 of every EXE, DLL, runtime JSON, and DAT file before copying the self-contained application to `%LOCALAPPDATA%\Y-TEC\StickyNote\app`. It then registers that local Keisai executable directly with Windows Run. The former `YTEC-Sticky-Note-Startup.exe`, which triggered an antivirus heuristic, has been omitted since 1.6.0.

For safety, a saved state file is limited to 64 MiB and 1,000 pages. If oversized or damaged data is detected, Keisai leaves the original file untouched and disables editing and saving while it displays a warning.

Keisai changes Windows startup settings only when the user explicitly enables **Settings → Start at sign-in**. At that point it verifies the application signature and SHA-256 values before creating the local cache and Run entry. Normal startup does not rewrite a correct registration. Disabling the option is also performed only after an explicit user action.

At Windows sign-in, Keisai runs only the verified local copy; it does not execute application code from Google Drive. The startup copy uses the selected notes folder and the original portable location for window placement.

Keisai does not treat the presence of a Google Drive process as proof that the drive is ready. It waits until the selected note location, the default placement location and their existing files are readable and writable for three continuous seconds. The wait is limited to ten minutes; if readiness is not reached, that startup attempt is silently skipped.

After installing a legitimate update, turn **Start at sign-in** off and on once from the new version to refresh the signed local cache. The portable data location and format do not change.

If the application folder is moved, enable **Start at sign-in** again from the new location. On managed workplace PCs, follow the administrator's and security product's policies. Even this explicit registration may be detected by some endpoint-security configurations.

When Keisai detects the retired helper-based registration, it asks whether to replace it with the local Keisai executable or remove it. Windows Run settings are changed only after the user answers that migration prompt.

For the safest update from an older version, turn off **Start at sign-in** in the old version before replacing the application folder, then start the new version manually and enable it again. If the files were already replaced, manually start a verified copy of the new version and finish the migration prompt before the next Windows restart.

## Development

Requirements:

- Windows
- .NET 10 SDK

To regenerate the guides and overview images from the current Windows UI, run these commands from the project root. They use sample notes and require Yu Gothic, Python, ReportLab and Pillow.

```powershell
dotnet run --project tests/YtecStickyNote.VisualTest -c Release -- --manual-images ja
dotnet run --project tests/YtecStickyNote.VisualTest -c Release -- --manual-images en
python scripts/build-manual.py
```

```powershell
dotnet build src/YtecStickyNote/YtecStickyNote.csproj -c Release
dotnet run --project tests/YtecStickyNote.Tests/YtecStickyNote.Tests.csproj -c Release
dotnet run --project tests/YtecStickyNote.VisualTest/YtecStickyNote.VisualTest.csproj -c Release -- 520 620 artifacts/visual-test/520x620.png
```

To open a test instance without touching real user data:

```powershell
dotnet run --project src/YtecStickyNote/YtecStickyNote.csproj -c Release -- --test-mode
```

## Packaging

```powershell
powershell -ExecutionPolicy Bypass -File scripts/package.ps1
powershell -ExecutionPolicy Bypass -File scripts/package-self-signed-direct.ps1
```

The first command creates an unsigned development candidate. The second creates the self-signed portable ZIP published on Forge and GitHub, a public-only CER, the Japanese manual, and `SHA256SUMS.txt`. Personal `data` is never included. A self-signed signature helps detect tampering but is not CA-backed identity verification and does not remove Windows or SmartScreen warnings. Keisai never installs the certificate into the user's trust store.

The Store MSIX must be built with the Identity Name and Publisher supplied by Partner Center; these values are never guessed.

```powershell
powershell -ExecutionPolicy Bypass -File scripts/package-msix.ps1 `
  -PackageIdentityName '<Partner Center Identity Name>' `
  -Publisher '<Partner Center Publisher>' `
  -CreateUpload
```

The application package is self-contained, so the destination PC does not require a separate .NET runtime or Visual C++ Redistributable installation. Keep the application folder together when carrying Keisai. For compatibility with older startup registrations, the ZIP also contains `YTEC-Sticky-Note.exe`, which launches the same application; new users should run `Keisai.exe`.

## Out of scope

Keisai intentionally does not include multiple notes, cloud synchronization, authentication, encryption, printing, PDF export, image attachments, or sharing features.

## Code signing policy

The Store edition has passed certification and is officially distributed through Microsoft Store's signing and update channel. Direct Forge and GitHub downloads use a Y-TEC self-signed signature plus SHA-256. The SignPath Foundation application was not accepted, so the current distribution paths are the Microsoft Store and the self-signed direct build. See [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md) for the limitations of self-signing, private-key protection, and future provider migration.

## License and credits

Keisai source code is available under the [Apache License 2.0](LICENSE.txt). See [NOTICE](NOTICE) for attribution and copyright notices, [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for third-party software, and [the English privacy policy](PRIVACY.en.md) for data handling.

The application icon is original artwork generated and refined specifically for this project. Keisai uses no external UI library or external visual asset. Microsoft .NET and WPF provide the application runtime and UI framework.
