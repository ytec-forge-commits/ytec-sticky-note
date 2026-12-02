Keisai for Windows
Version 1.7.0 guide · Revised December 2, 2026
The screenshots show Keisai 1.7.0.

Getting started with Keisai

Getting started
Extract the entire portable ZIP and open Keisai.exe. Keep its supporting files together. The Store edition opens from Start. Type directly on the ruled page. Edits save automatically. Check the status beside the title before closing, especially when your storage folder is offline.

Language
Keisai follows the Windows display language on first launch. Japanese Windows uses Japanese; other languages use English. Open Settings > Language to choose English, Japanese, or Use Windows language. Right-click the Keisai icon in the notification area, choose Exit, and reopen the app. Each PC and edition remembers its own choice. Your note stays in its original language.

By default, long notes scroll inside a fixed window. In Settings, select “Expand the note downward as I type” to grow the note while keeping its top edge and width in place. When the bottom reaches the edge of the display’s work area, the text scrolls.

Editing and arranging your note

Text and formatting
Select text and use the toolbar to apply bold, italic, underline, strikethrough, alignment, bullets, font, size, or color. The paper colors below the note change the current page's background. Shift+Enter inserts a line break within a list item. Choose Clear character formatting to remove character styling.

Pages and shortcuts
Use the arrows to turn pages. The plus button inserts a page after the current one. The minus button asks for confirmation before deleting a page. The last page stays in the note. Ctrl+Z and Ctrl+Y undo and redo the active page's edits, even after visiting another page during the same session.

Ctrl+F opens Find. Check All pages to search the entire note and choose a page excerpt to jump to its match. Enter and Shift+Enter navigate matches in the search field. F3 and Shift+F3 also navigate while Find is open. Esc closes Find.

Ctrl+Shift+V pastes plain text. Click the clock button (Insert date and time) on the toolbar or press Ctrl+Shift+D to insert the local date and time at the cursor in yyyy/MM/dd HH:mm format. If text is selected, the timestamp replaces it. Press Ctrl+Z once to undo.

Window and notification area
Use the pin to keep the note on top. Drag the title bar to move it. Choose Position, select a display, and press one of the nine positions to fit the note inside its work area. Keisai remembers up to twelve monitor configurations. If the display setup changes while the picker is open, wait a moment and reopen Position.

Minimize and Close hide the note. Double-click its notification icon to show it again. Use Exit in the icon's menu to close Keisai completely.

Storage and startup

Moving data or changing editions
The portable edition defaults to data beside Keisai.exe. The Store edition uses its own LocalState. In Settings > Storage, choose Copy to an empty folder and switch. Keisai copies and verifies the note, formatting, backgrounds, backups, and history. Exit the source edition. In the destination edition, choose Open existing note and select that folder. The steps also work in reverse. The original folder retains its copy. Window placement and language are local settings.

Working on more than one PC
Use a build with storage and history support on both PCs. Wait for Drive to finish syncing before continuing on another PC. If the note changes on disk, Keisai warns you before overwriting it. Copy your edits to an empty folder to keep them, or use Reload current note to reopen the saved version.

When the file is in use
If the note is locked while you edit, Keisai shows Unsaved and keeps the text, paper color and pin setting in the window. It retries automatically after the lock clears. If a newer copy has arrived, the write stops so you can preserve your edits. If the note could not be read at startup, choose Storage > Reload current note after the lock clears.

Windows startup
In Settings, select Start at sign-in to enable automatic launch. The Store edition uses Windows Startup Apps. The portable edition verifies and copies its signed runtime locally before registration. It can wait up to ten minutes for the data folder to become available at sign-in. If Windows has disabled startup, check Settings > Apps > Startup. Turning off Start at sign-in disables the registration.

Backups and privacy
The most recent note backup is sticky-note.json.bak. On migration, earlier file formats also get versioned backups. Window positions stay in window-state.json at the default location. The language, selected folder and shutdown recovery copies belong to that PC and installation. Before removing Keisai, copy the data, backups, history, and recovery files you want to keep to a separate folder. Notes and old text in history are unencrypted. Keisai has no built-in network sync or telemetry. See the English privacy policy included with the app.

History and recovery

Choosing a version
Two offline PCs can both save edits. Preserve the complete folders from both PCs. Under Storage, choose Open note history. Compare timestamps, page counts, and text previews. Add history files lets you compare files from another PC. Choose a version and a page, then Append selected page to add it to the current note. To recover a whole note, choose Restore all pages to another folder and select an empty folder.

The history view reports the file count and size of the history folder, including unreadable files. If Windows closes while you are still typing, look under Choose a shutdown recovery copy the next time you open Keisai. Recovery copies support the same page and whole-note restore options.
