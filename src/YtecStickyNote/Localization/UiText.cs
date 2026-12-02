namespace YtecStickyNote;

// Both languages ship in the main assembly, including the verified sign-in startup cache.
public static class UiText
{
    private static bool English => UiLanguage.IsEnglish;

    public static string Settings => English ? "Settings" : "設定";
    public static string AutoGrow => English ? "Expand the note downward as I type" : "行が増えたら付箋を下に広げる";
    public static string AutoGrowFailed => English ? "Could not save the height setting." : "高さの設定を保存できませんでした。";

    public static string UnexpectedError(string detail) => English
        ? $"An unexpected error occurred.\n\n{detail}"
        : $"予期しないエラーが発生しました。\n\n{detail}";

    public static string AppName => English
        ? "Keisai"
        : "罫彩";

    public static string AlreadyRunning => English
        ? "Keisai is already running.\nOpen it from the notification area."
        : "罫彩はすでに起動しています。\nタスクトレイのアイコンから表示できます。";

    public static string TrayUnavailable(string detail) => English
        ? $"The notification icon is unavailable. Keisai will appear on the taskbar.\n\n{detail}"
        : $"タスクトレイを準備できなかったため、タスクバーへ表示します。\n\n{detail}";

    public static string ShowNote => English
        ? "Show Keisai"
        : "罫彩を表示";

    public static string HideNote => English
        ? "Hide Keisai"
        : "罫彩を隠す";

    public static string Exit => English
        ? "Exit"
        : "終了";

    public static string CompareHistory => English
        ? "Compare and restore note history"
        : "保存履歴を比較して復元";

    public static string AddHistory => English
        ? "Add history files…"
        : "他の履歴を追加…";

    public static string SelectNote => English
        ? "Choose a note to restore"
        : "復元する付箋を選択";

    public static string RestoreCandidates => English
        ? "Restore candidates"
        : "復元候補";

    public static string SavedTime => English
        ? "Saved at"
        : "保存日時";

    public static string PagesColumn => English
        ? "Pages"
        : "ページ数";

    public static string PreviewColumn => English
        ? "Text preview"
        : "本文の先頭";

    public static string PagePreviews => English
        ? "Page previews"
        : "ページごとの本文の先頭";

    public static string Cancel => English
        ? "Cancel"
        : "キャンセル";

    public static string AppendPage => English
        ? "Append selected page"
        : "選んだページを末尾に追加";

    public static string RestoreAll => English
        ? "Restore all pages to another folder…"
        : "全ページを別の場所に復元…";

    public static string RecoveryCopies => English
        ? "Shutdown recovery copies"
        : "終了時の復旧コピー";

    public static string SelectRecovery => English
        ? "Choose a recovery copy"
        : "復旧コピーを選択";

    public static string AddOtherFiles => English
        ? "Add history or backups from another PC"
        : "他のPCの履歴・バックアップを追加";

    public static string HistoryFilter => English
        ? "Keisai history and backups|*.json;*.bak"
        : "罫彩の履歴・バックアップ|*.json;*.bak";

    public static string LoadingHistory => English
        ? "Loading note history…"
        : "保存履歴を読み込み中…";

    public static string HistoryFolder => English
        ? "History folder"
        : "履歴フォルダー";

    public static string RecoveryFolder => English
        ? "Recovery copies"
        : "復旧コピー";

    public static string FileUsage(string label, int count, string size) => English
        ? $"{label} · Files: {count:N0} · {size}"
        : $"{label}　{count:N0}件・{size}";

    public static string PartialTotal => English
        ? " (partial total)"
        : "（集計できた分）";

    public static string ByteCount(long bytes) => English
        ? $"{bytes:N0} bytes"
        : $"{bytes:N0} バイト";

    public static string NoRecovery => English
        ? "No readable recovery copies."
        : "開ける復旧コピーがありません。";

    public static string NoCandidates => English
        ? "No restore candidates. Use “Add history files…” to select files."
        : "候補がありません。「他の履歴を追加…」から選べます。";

    public static string CandidateCount(int count) => English
        ? $"Restore candidates: {count}"
        : $"復元候補　{count}件";

    public static string UnreadableCount(int count) => English
        ? $"  Unreadable files: {count}"
        : $"　読み込めなかったファイル　{count}件";

    public static string TopLeft => English
        ? "Top left"
        : "左上";

    public static string TopCenter => English
        ? "Top center"
        : "上中央";

    public static string TopRight => English
        ? "Top right"
        : "右上";

    public static string MiddleLeft => English
        ? "Middle left"
        : "左中央";

    public static string Center => English
        ? "Center"
        : "中央";

    public static string MiddleRight => English
        ? "Middle right"
        : "右中央";

    public static string BottomLeft => English
        ? "Bottom left"
        : "左下";

    public static string BottomCenter => English
        ? "Bottom center"
        : "下中央";

    public static string BottomRight => English
        ? "Bottom right"
        : "右下";

    public static string DisplayLabel(int number, int width, int height) => English
        ? $"Display {number} ({width}×{height})"
        : $"ディスプレイ {number}（{width}×{height}）";

    public static string PrimaryDisplay => English
        ? " · Main"
        : "・メイン";

    public static string CurrentDisplay => English
        ? " · Current"
        : "・現在";

    public static string PositionSaveErrorDetail(string detail) => English
        ? $"Could not save the window position. {detail}"
        : $"位置を保存できません。{detail}";

    public static string PositionSaveError => English
        ? "Could not save window position"
        : "位置を保存できません";

    public static string DisplayChanged => English
        ? "The display configuration is changing. Reopen Position in a moment."
        : "ディスプレイの構成を確認中です。少し待って「配置」を開き直してください。";

    public static string DisplayTooSmall => English
        ? "This display’s work area is too small for the note."
        : "このディスプレイの作業領域は付箋の最小サイズより小さいため、配置できません。";

    public static string PlacementFailed => English
        ? "Could not move the note to the selected position."
        : "指定した位置へ移動できませんでした。";

    public static string PositionFileError => English
        ? "The window settings file could not be updated."
        : "位置設定ファイルを更新できません。";

    public static string Searching => English
        ? "Searching…"
        : "検索中…";

    public static string PageExcerpt(int page, string excerpt) => English
        ? $"Page {page}  {excerpt}"
        : $"{page}ページ　{excerpt}";

    public static string MatchCount(int count) => English
        ? $"Matches: {count}"
        : $"{count}件";

    public static string ChooseNoteFolder => English
        ? "Choose the folder containing sticky-note.json"
        : "sticky-note.json があるフォルダー";

    public static string ChooseEmptyFolder => English
        ? "Choose an empty destination folder"
        : "コピー先の空フォルダー";

    public static string CurrentReadFailed => English
        ? "The current note could not be read. Choose an existing note or a history file."
        : "現在の本文を読み込めません。既存の付箋または履歴を選んでください。";

    public static string SwitchToHistory(string savedAt, int count) => English
        ? $"Copy the selected version ({savedAt}, pages: {count}) and switch to it?"
        : $"選んだ履歴（{savedAt}・{count}ページ）をコピーして切り替えます。";

    public static string SwitchToCopy => English
        ? "Copy the note and switch to the new folder?"
        : "付箋をコピーして切り替えます。";

    public static string SwitchToFolder(int count) => English
        ? $"Open the note in this folder (pages: {count})?"
        : $"このフォルダーの付箋（{count}ページ）を開きます。";

    public static string ConfirmLocation(string description, string directory) => English
        ? $"{description}\n{directory}\n\nThe original folder will retain its copy."
        : $"{description}\n{directory}\n\n元のフォルダーにも本文を残します。";

    public static string StorageTitle => English
        ? "Keisai storage"
        : "罫彩の保存先";

    public static string RecoverBeforeSwitch => English
        ? "Could not save to the original folder. Save your edits to a recovery folder on this PC and continue?"
        : "元の保存先を更新できません。編集中の付箋をこのPCの復旧用フォルダーに保存して続けますか？";

    public static string UnreadablePageFormat => English
        ? "The formatting on one or more pages could not be read."
        : "読み込めない書式のページがあります。";

    public static string Saved => English
        ? "Saved"
        : "保存済み";

    public static string StorageSwitched => English
        ? "Switched storage folder"
        : "保存先を切り替えました";

    public static string RestoreTitle => English
        ? "Keisai storage and recovery"
        : "罫彩の保存・復元";

    public static string SelectedFormatFailed => English
        ? "The selected page’s formatting could not be restored."
        : "選んだページの書式を復元できません。";

    public static string PageAppended => English
        ? "Appended one page from history"
        : "履歴の1ページを末尾に追加しました";

    public static string Preparing => English
        ? "Getting ready…"
        : "準備中…";

    public static string AlwaysOnTop => English
        ? "Always on top"
        : "常に手前に表示";

    public static string Minimize => English
        ? "Minimize"
        : "最小化";

    public static string Close => English
        ? "Close"
        : "閉じる";

    public static string Bold => English
        ? "Bold (Ctrl+B)"
        : "太字 (Ctrl+B)";

    public static string Italic => English
        ? "Italic (Ctrl+I)"
        : "斜体 (Ctrl+I)";

    public static string Underline => English
        ? "Underline (Ctrl+U)"
        : "下線 (Ctrl+U)";

    public static string Strikethrough => English
        ? "Strikethrough"
        : "取り消し線";

    public static string AlignCenter => English
        ? "Center text (Ctrl+E)"
        : "中央揃え (Ctrl+E)";

    public static string Bullets => English
        ? "Bulleted list (Shift+Enter for a line break)"
        : "箇条書き（Shift+Enterで項目内改行）";

    public static string UndoShortcut => English
        ? "Undo (Ctrl+Z)"
        : "元に戻す (Ctrl+Z)";

    public static string RedoShortcut => English
        ? "Redo (Ctrl+Y)"
        : "やり直す (Ctrl+Y)";

    public static string ClearFormatting => English
        ? "Clear character formatting"
        : "文字装飾をクリア";

    public static string FindShortcut => English
        ? "Find (Ctrl+F)"
        : "検索 (Ctrl+F)";

    public static string FontFamily => English
        ? "Font (★ marks favorites)"
        : "フォント（★はよく使うフォント）";

    public static string FontSize => English
        ? "Font size"
        : "文字サイズ";

    public static string FontColor => English
        ? "Text color"
        : "文字色";

    public static string Ink => English
        ? "Ink"
        : "墨色";

    public static string Navy => English
        ? "Navy"
        : "紺色";

    public static string Red => English
        ? "Red"
        : "赤色";

    public static string Green => English
        ? "Green"
        : "緑色";

    public static string Purple => English
        ? "Purple"
        : "紫色";

    public static string Brown => English
        ? "Brown"
        : "茶色";

    public static string Orange => English
        ? "Orange"
        : "橙色";

    public static string Teal => English
        ? "Teal"
        : "青緑";

    public static string Pink => English
        ? "Pink"
        : "桃色";

    public static string Gray => English
        ? "Gray"
        : "灰色";

    public static string Find => English
        ? "Find"
        : "検索";

    public static string SearchQuery => English
        ? "Search text"
        : "検索する文字";

    public static string AllPages => English
        ? "All pages"
        : "全ページ";

    public static string FindPrevious => English
        ? "Previous match (Shift+Enter / Shift+F3)"
        : "前を検索 (Shift+Enter / Shift+F3)";

    public static string FindNext => English
        ? "Next match (Enter / F3)"
        : "次を検索 (Enter / F3)";

    public static string CloseSearch => English
        ? "Close search (Esc)"
        : "検索を閉じる (Esc)";

    public static string MatchingPages => English
        ? "Matching pages and excerpts"
        : "一致したページと本文の抜粋";

    public static string Undo => English
        ? "Undo"
        : "元に戻す";

    public static string Redo => English
        ? "Redo"
        : "やり直す";

    public static string Cut => English
        ? "Cut"
        : "切り取り";

    public static string Copy => English
        ? "Copy"
        : "コピー";

    public static string Paste => English
        ? "Paste"
        : "貼り付け";

    public static string PastePlainText => English
        ? "Paste as plain text"
        : "テキストのみ貼り付け";

    public static string InsertTimestamp => English
        ? "Insert date and time"
        : "日付・時刻を挿入";

    public static string InsertTimestampShortcut => $"{InsertTimestamp} (Ctrl+Shift+D)";

    public static string SelectAll => English
        ? "Select all"
        : "すべて選択";

    public static string Placeholder => English
        ? "Write a note here…"
        : "ここにメモを書きます…";

    public static string Background => English
        ? "Paper"
        : "背景";

    public static string Lemon => English
        ? "Lemon"
        : "レモン";

    public static string Sakura => English
        ? "Cherry blossom"
        : "さくら";

    public static string Mint => English
        ? "Mint"
        : "ミント";

    public static string Sky => English
        ? "Sky"
        : "スカイ";

    public static string Ivory => English
        ? "Ivory"
        : "アイボリー";

    public static string Lavender => English
        ? "Lavender"
        : "ラベンダー";

    public static string Peach => English
        ? "Peach"
        : "ピーチ";

    public static string Aqua => English
        ? "Aqua"
        : "アクア";

    public static string GrayTheme => English
        ? "Gray"
        : "グレー";

    public static string Mocha => English
        ? "Mocha"
        : "モカ";

    public static string Page => English
        ? "Page"
        : "ページ";

    public static string PreviousPage => English
        ? "Previous page"
        : "前のページ";

    public static string NextPage => English
        ? "Next page"
        : "次のページ";

    public static string AddPage => English
        ? "Insert a page after this one"
        : "現在の次にページを追加";

    public static string DeletePage => English
        ? "Delete this page"
        : "現在のページを削除";

    public static string AutoStart => English
        ? "Start at sign-in"
        : "自動起動";

    public static string AutoStartHint => English
        ? "Change whether Keisai starts when you sign in to Windows"
        : "操作した時だけWindowsの自動起動設定を変更します";

    public static string PositionMenu => English
        ? "Position ▾"
        : "配置 ▾";

    public static string PositionHint => English
        ? "Choose a display and a position for the note"
        : "ディスプレイと付箋の表示位置を選ぶ";

    public static string TargetDisplay => English
        ? "Target display"
        : "配置先のディスプレイ";

    public static string DisplayPosition => English
        ? "Position on display"
        : "画面内の位置";

    public static string StorageMenu => English
        ? "Storage ▾"
        : "保存先 ▾";

    public static string OpenFolder => English
        ? "Open current folder"
        : "現在のフォルダーを開く";

    public static string ReloadNote => English
        ? "Reload current note…"
        : "現在の付箋を読み直す…";

    public static string CopyAndSwitch => English
        ? "Copy to an empty folder and switch…"
        : "空のフォルダーにコピーして切り替える…";

    public static string OpenExisting => English
        ? "Open existing note…"
        : "既存の付箋を開く…";

    public static string DefaultFolder => English
        ? "Return to default folder…"
        : "標準の保存先に戻す…";

    public static string ChooseRecovery => English
        ? "Choose a shutdown recovery copy…"
        : "終了時の復旧コピーを選ぶ…";

    public static string OpenHistory => English
        ? "Open note history…"
        : "保存履歴を開く…";

    public static string Unsaved => English
        ? "Unsaved"
        : "未保存";

    public static string StartupUpgradeIntro => English
        ? "Your existing startup registration needs to be updated to the version 1.6.0 method for compatibility with antivirus software.\n\n"
        : "以前の自動起動登録を、ウイルス対策ソフトと共存しやすい1.6.0方式へ更新する必要があります。\n\n";

    public static string StartupUpgradeYes => English
        ? "Yes: use a signed local copy of Keisai and wait for the Google Drive data to become available.\n"
        : "［はい］: 署名済みの罫彩本体をWindowsのローカル領域へコピーし、Google Drive上の保存データが準備できてから開く方式へ更新します。\n";

    public static string StartupUpgradeNo => English
        ? "No: remove the old startup registration.\n\n"
        : "［いいえ］: 古い自動起動登録を解除します。\n\n";

    public static string StartupUpgradeRequired => English
        ? "The old registration cannot be retained safely."
        : "安全のため、古い方式のまま残すことはできません。";

    public static string StartupUpgradeTitle => English
        ? "Keisai — Update startup registration"
        : "罫彩 - 自動起動の安全性更新";

    public static string StartupUpgraded => English
        ? "Updated startup registration"
        : "自動起動を安全な方式へ更新しました";

    public static string StartupRemoved => English
        ? "Removed old startup registration"
        : "古い自動起動登録を解除しました";

    public static string StartupUnknown => English
        ? "Could not check startup status"
        : "自動起動状態を確認できません";

    public static string LoadError => English
        ? "Load error"
        : "読込エラー";

    public static string BodyRestoreFailed => English
        ? "Could not restore note text"
        : "本文を復元できません";

    public static string BodyRestoreWarning => English
        ? "The note could not be restored. Editing and saving have been paused to protect your data. The original file is intact."
        : "本文データを復元できなかったため、安全のため編集と保存を停止しました。元の保存ファイルは変更していません。";

    public static string PositionError => English
        ? "Window settings error"
        : "位置設定エラー";

    public static string TestMode => English
        ? "Test mode"
        : "検証モード";

    public static string RecoveryAvailable => English
        ? "Recovery copies are available under Storage"
        : "保存先メニューに復旧用の付箋があります";

    public static string ExternalChange => English
        ? "Note changed on disk · Reload to review"
        : "保存先が変化 · 読み直してください";

    public static string StorageUnavailable => English
        ? "Could not check storage folder"
        : "保存先を確認できません";

    public static string ShutdownSaveFailed => English
        ? "Could not save a local recovery copy at shutdown."
        : "終了時のローカル復旧保存に失敗しました。";

    public static string ConfirmDeletePage => English
        ? "Delete this page? Its text and formatting cannot be recovered with Undo."
        : "現在のページを削除します。本文と書式は元に戻せません。\n\n削除してよろしいですか？";

    public static string DeletePageTitle => English
        ? "Keisai — Delete page"
        : "罫彩 - ページを削除";

    public static string EnableStartup => English
        ? "Start Keisai when you sign in to Windows.\n\n"
        : "Windowsサインイン時の自動起動を有効にします。\n\n";

    public static string StoreStartupInfo => English
        ? "Register the Microsoft Store edition with Windows Startup Apps.\n\n"
        : "Microsoft Store版のWindowsスタートアップ設定へ罫彩を登録します。\n\n";

    public static string ConfirmRegistration => English
        ? "Enable startup?"
        : "登録してよろしいですか？";

    public static string PortableStartupInfo => English
        ? "Register a signed local copy of Keisai for the current Windows user. "
        : "現在のWindowsユーザーの自動起動設定へ、ローカルにコピーした署名済みの罫彩本体を登録します。";

    public static string StartupWaitInfo => English
        ? "Keisai will wait up to ten minutes for the Google Drive data to become readable and writable.\n\n"
        : "Google Drive上の保存データを読み書きできる状態になるまで最大10分待機します。\n\n";

    public static string StartupTitle => English
        ? "Keisai — Start at sign-in"
        : "罫彩 - 自動起動の確認";

    public static string StartupEnabled => English
        ? "Startup enabled"
        : "自動起動を登録しました";

    public static string StartupDisabled => English
        ? "Startup disabled"
        : "自動起動を解除しました";

    public static string StartupFailed(string detail) => English
        ? $"Could not change startup settings. Opening Keisai normally does not change the registration.\n\n{detail}"
        : $"自動起動の設定を変更できませんでした。\n通常の起動時には登録処理を行いません。\n\n{detail}";

    public static string StorageMissing => English
        ? "Storage folder not found."
        : "保存先が見つかりません。";

    public static string OpenFolderFailed(string detail) => English
        ? $"Could not open the storage folder.\n\n{detail}"
        : $"保存場所を開けませんでした。\n\n{detail}";

    public static string Saving => English
        ? "Saving…"
        : "保存中…";

    public static string UnsavedLocked => English
        ? "Unsaved · File in use, will retry"
        : "未保存 · 使用中のため自動再試行";

    public static string UnsavedCheckStorage => English
        ? "Unsaved · Check storage"
        : "未保存 · 保存先を確認";

    public static string ExitSaveFailed(string directory, string detail) => English
        ? $"Keisai is still open because the note or window position could not be saved.\nStorage folder: {directory}\n\n{detail}"
        : $"付箋またはウィンドウ位置を保存できないため、アプリを閉じませんでした。\n保存先: {directory}\n\n{detail}";

    public static string InvalidPage => English
        ? "The page list contains a damaged entry."
        : "ページ一覧に壊れたページが含まれています。";

    public static string PageLimit(int limit) => English
        ? $"The note exceeds the limit of {limit} pages."
        : $"ページ数が上限（{limit}ページ）を超えています。";

    public static string ContentLimit => English
        ? "The note is too large to save."
        : "保存する本文データが大きすぎます。";

    public static string PackageIdentityError(int result) => English
        ? $"Could not check the Windows package identity (code: {result})."
        : $"Windowsパッケージ情報を確認できませんでした（code: {result}）。";

    public static string DocumentTooLarge => English
        ? "The formatted text is too large to save."
        : "本文データが大きすぎるため保存できません。";

    public static string TooManyEntries => English
        ? "The document package has too many entries."
        : "本文パッケージの項目数が上限を超えています。";

    public static string InvalidPackageEntry => English
        ? "The document package contains an invalid or oversized entry."
        : "本文パッケージに不正または過大な項目があります。";

    public static string ExpandedSizeLimit => English
        ? "The unpacked document exceeds the size limit."
        : "本文パッケージの展開後サイズが上限を超えています。";

    public static string XmlTooComplex => English
        ? "The document XML is too complex."
        : "本文パッケージのXML構造が複雑すぎます。";

    public static string DocumentTooComplex => English
        ? "The document structure is too complex."
        : "本文の構造が複雑すぎます。";

    public static string NoTimestamp => English
        ? "Unknown"
        : "記録なし";

    public static string HistoryChanged => English
        ? "The history file changed after preview. Reopen history and select it again."
        : "プレビュー後に履歴が更新されました。履歴を開き直して選んでください。";

    public static string PageReadFailed => English
        ? "Could not read the selected page."
        : "選んだページを読み込めません。";

    public static string NoText => English
        ? "(No text)"
        : "（本文なし）";

    public static string LoadDataFailed(string detail) => English
        ? $"Could not load the note. Editing and saving have been paused to protect the original data. {detail}"
        : $"保存データを読み込めませんでした。安全のため編集と保存を停止しました。元データは変更していません。{detail}";

    public static string NewerFormat => English
        ? "This note uses a newer file format than this version of Keisai supports."
        : "この罫彩より新しい保存形式です。";

    public static string NoteConflict => English
        ? "The note changed in the storage folder. Review the file and reopen it before saving."
        : "保存先の本文が変更されています。内容を確認してから開き直してください。";

    public static string OriginalUnverified => English
        ? "Saving stopped because the original note could not be verified."
        : "正本を確認できないため保存を中止しました。";

    public static string SaveSizeLimit => English
        ? "The note file is too large to save."
        : "保存データが大きすぎるため保存できません。";

    public static string LoadSizeLimit => English
        ? "The note file is too large to load."
        : "保存データが大きすぎるため読み込めません。";

    public static string ReadSizeChanged => English
        ? "The note file exceeded the size limit while it was being read."
        : "保存データが読込中に大きすぎる状態へ変化しました。";

    public static string ExpectedJsonObject => English
        ? "The note file must begin with a JSON object."
        : "保存データの先頭はJSONオブジェクトである必要があります。";

    public static string DuplicateVersion => English
        ? "The Version property occurs more than once."
        : "Versionプロパティが重複しています。";

    public static string InvalidVersion => English
        ? "The Version property must be a 32-bit integer."
        : "Versionプロパティは32ビット整数である必要があります。";

    public static string DuplicatePages => English
        ? "The Pages property occurs more than once."
        : "Pagesプロパティが重複しています。";

    public static string InvalidPages => English
        ? "The Pages property must be an array."
        : "Pagesプロパティは配列である必要があります。";

    public static string StartupPolicyDenied => English
        ? "Your organization’s Windows policy prevents enabling startup."
        : "組織のWindowsポリシーにより自動起動を有効にできません。";

    public static string EnableInSettings => English
        ? "Windows has disabled startup for Keisai. Enable Keisai in Settings > Apps > Startup."
        : "Windowsのスタートアップ設定で無効にされています。設定の［アプリ］→［スタートアップ］から罫彩を有効にしてください。";

    public static string StartupDisableDenied => English
        ? "Windows policy prevents disabling startup."
        : "Windowsポリシーにより自動起動を無効にできません。";

    public static string StartupFolderMissing(string fullDirectory) => English
        ? $"Startup application folder not found: {fullDirectory}"
        : $"自動起動用の実行フォルダーが見つかりません: {fullDirectory}";

    public static string StartupManifest => English
        ? "Startup manifest"
        : "自動起動マニフェスト";

    public static string StartupSignature => English
        ? "Startup manifest signature"
        : "自動起動マニフェスト署名";

    public static string ManifestReadFailed => English
        ? "Could not read the startup manifest."
        : "自動起動マニフェストを読み取れません。";

    public static string InvalidManifest => English
        ? "The startup manifest format or file count is invalid."
        : "自動起動マニフェストの形式またはファイル数が不正です。";

    public static string ManifestFileMismatch => English
        ? "The startup files do not match the manifest. Files may be missing or unlisted."
        : "自動起動マニフェストにない実行ファイルがあるか、必要なファイルが不足しています。";

    public static string ReparsePoint(string? name) => English
        ? $"A file with a reparse point cannot be registered for startup: {name}"
        : $"再解析ポイントの実行ファイルは自動起動へ登録できません: {name}";

    public static string HashMismatch(string? name) => English
        ? $"The startup file’s SHA-256 does not match: {name}"
        : $"自動起動用ファイルのSHA-256が一致しません: {name}";

    public static string UnexpectedCacheFolder => English
        ? "The startup cache contains an unapproved subfolder."
        : "自動起動キャッシュに未承認のサブフォルダーがあります。";

    public static string UnexpectedCacheFile => English
        ? "The startup cache contains an unapproved file."
        : "自動起動キャッシュに未承認のファイルがあります。";

    public static string InvalidManifestName => English
        ? "The startup manifest contains an invalid or duplicate filename."
        : "自動起動マニフェストに不正または重複したファイル名があります。";

    public static string InvalidManifestHash(string name) => English
        ? $"Invalid SHA-256 in the startup manifest: {name}"
        : $"自動起動マニフェストのSHA-256が不正です: {name}";

    public static string SignerCount => English
        ? "The number of startup manifest signers is invalid."
        : "自動起動マニフェストの署名者数が不正です。";

    public static string MissingCertificate => English
        ? "The startup manifest signature has no signing certificate."
        : "自動起動マニフェストに署名証明書が含まれていません。";

    public static string ManifestSignerMismatch => English
        ? "The startup manifest signer does not match the running copy of Keisai."
        : "自動起動マニフェストの署名者が、実行中の罫彩と一致しません。";

    public static string FileTooLarge(string description) => English
        ? $"{description} is too large."
        : $"{description}が大きすぎます。";

    public static string FileGrew(string description) => English
        ? $"{description} exceeded the size limit while being read."
        : $"{description}が読込中に上限を超えました。";

    public static string MissingExecutable => English
        ? "Could not find the Keisai executable to register for startup."
        : "自動起動へ登録する罫彩本体が見つかりません。";

    public static string CertificateUnavailable => English
        ? "Could not verify the Keisai signing certificate at startup."
        : "罫彩本体の署名証明書を起動時に確認できませんでした。";

    public static string StartupSettingsUnavailable => English
        ? "Could not open Windows startup settings."
        : "Windowsの自動起動設定を開けません。";

    public static string ManifestChanged => English
        ? "The startup manifest changed during the copy."
        : "コピー中に自動起動マニフェストが変更されました。";

    public static string ManifestCopyMismatch => English
        ? "The copied startup manifest does not match the original."
        : "配置後の自動起動マニフェストが一致しません。";

    public static string CachePathUnavailable => English
        ? "Could not locate the local startup folder."
        : "ローカル自動起動用フォルダーを取得できません。";

    public static string RegistrationMissing => English
        ? "Local startup settings not found."
        : "ローカル自動起動設定が見つかりません。";

    public static string RegistrationUnreadable => English
        ? "Could not read the local startup settings."
        : "ローカル自動起動設定を読み取れません。";

    public static string SourceFolderMissing(string sourceDirectory) => English
        ? $"Keisai application folder not found: {sourceDirectory}"
        : $"罫彩の実行フォルダーが見つかりません: {sourceDirectory}";

    public static string InvalidStartupPath => English
        ? "The startup path contains unsupported characters."
        : "自動起動パスに利用できない文字が含まれています。";

    public static string ExecutableLabel => English
        ? "Keisai executable"
        : "罫彩本体";

    public static string SignerChanged => English
        ? "The Keisai executable signer differs from the signer verified at startup."
        : "罫彩本体の署名者が、起動時に確認した署名者と一致しません。";

    public static string SignatureReadFailed(string description) => English
        ? $"Could not read the Authenticode signature for {description}."
        : $"{description}のAuthenticode署名を読み取れません。";

    public static string SignatureVerificationFailed(string description, uint code) => English
        ? $"Could not verify the Authenticode signature for {description}. Windows error: 0x{code:x8}"
        : $"{description}のAuthenticode署名を検証できません。Windowsエラー: 0x{code:x8}";

    public static string UnsafeCachePath(string target) => English
        ? $"Refused to remove a folder outside the startup cache: {target}"
        : $"自動起動キャッシュ外のフォルダー削除を拒否しました: {target}";

    public static string LocationReadFailed => English
        ? "Could not read the storage location settings."
        : "保存先設定を読み込めません。";

    public static string InvalidLocation => English
        ? "The storage location settings are invalid."
        : "保存先設定の形式が正しくありません。";

    public static string NoNoteAtLocation => English
        ? "No Keisai note was found in the selected folder."
        : "選択したフォルダーに罫彩のデータがありません。";

    public static string ChooseDifferentFolder => English
        ? "Choose a folder other than the current storage folder."
        : "現在の保存先とは別のフォルダーを選んでください。";

    public static string CopyMismatch => English
        ? "The copy does not match the source."
        : "コピー元とコピー先の内容が一致しません。";

    public static string HistoryLink => English
        ? "Check the target of the history folder link."
        : "履歴フォルダーのリンク先を確認してください。";

    public static string LinkedBackup => English
        ? "A linked history or backup file was found."
        : "リンクされた履歴またはバックアップを検出しました。";

    public static string HistoryCopyFailed => English
        ? "Could not verify the copied backup or history file."
        : "バックアップまたは履歴のコピーを照合できませんでした。";

    public static string EmptyFolderRequired => English
        ? "Choose an empty destination folder."
        : "コピー先には空のフォルダーを選んでください。";

    public static string ProfileCreateFailed(string detail) => English
        ? $"Could not create this PC’s window position file. {detail}"
        : $"PC別のウィンドウ位置ファイルを作成できません。{detail}";

    public static string NewerProfile(int version) => English
        ? $"Unsupported window position format (version {version}). The original file is intact."
        : $"未対応のウィンドウ位置データです（version: {version}）。元ファイルは変更していません。";

    public static string ProfileReadFailed(string detail) => English
        ? $"Could not read window positions. The position data is intact. {detail}"
        : $"ウィンドウ位置を読み込めません。位置データは変更していません。{detail}";

    public static string UnsupportedProfile(int version) => English
        ? $"Unsupported window position format (version {version})."
        : $"未対応のウィンドウ位置データです（version: {version}）。";

    public static string MissingProfile => English
        ? "Window position file not found."
        : "ウィンドウ位置ファイルがありません。";

    public static string EmptyProfile => English
        ? "The window position file is empty."
        : "ウィンドウ位置ファイルが空です。";

    public static string CorruptProfile => English
        ? "The window settings contain a damaged profile."
        : "位置データに壊れたプロファイルが含まれています。";
}
