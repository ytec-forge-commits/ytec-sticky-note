# Keisai privacy policy

Updated December 2, 2026.

## Data on your PC

Keisai stores note text, formatting, page backgrounds, and the always-on-top setting in `data/sticky-note.json`. The portable edition defaults to a folder beside the executable. The Microsoft Store edition defaults to the app’s LocalState folder. The two editions keep separate settings. Window positions and sizes for each display configuration are stored in `data/window-state.json` at the default location.

Choosing a different storage folder puts notes, backups, and `sticky-note-history` there. History may contain text from before an edit or deletion. Copies left in the previous location remain on disk. The storage folder selection, language preference, and recovery copies are kept in LocalState for the Store edition. The portable edition keeps them in a folder for that installation under `%LOCALAPPDATA%\Y-TEC\StickyNote\storage-locations`.

The note files are unencrypted. Anyone with access to them may be able to read them. Take this into account on shared computers, USB drives, and cloud folders.

## Network access

Keisai operates locally. It has no analytics, advertising, accounts, external APIs, or built-in cloud synchronization. If you choose a folder managed by Google Drive or another synchronization service, that service handles the transfer.

## Start at sign-in

Enabling startup in the portable edition registers a Windows Run entry for the current user and stores a signature-verified copy of the app and its registration information under `%LOCALAPPDATA%\Y-TEC\StickyNote`. The Store edition uses the Windows StartupTask mechanism. Disabling startup removes or disables the registration for the edition you are using.

## Removing data and contacting us

Back up any notes you want to keep. For the portable edition, exit Keisai from the notification area before removing its data folder. For the Store edition, use Windows Settings to reset or uninstall the app. Check any custom or previous storage locations, backups, history, and local recovery folders separately.

For questions or bug reports, open an issue in the [Keisai repository](https://github.com/ytec-forge-commits/ytec-sticky-note/issues). Keep note content, personal information, and actual data files out of public reports.
