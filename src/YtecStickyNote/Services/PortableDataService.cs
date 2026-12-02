using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using YtecStickyNote.Models;

namespace YtecStickyNote.Services;

public sealed class PortableDataService
{
    public const int MaximumStateFileBytes = 64 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private readonly bool _requireExisting;
    private byte[]? _savedHash;

    public PortableDataService(string? baseDirectory = null, string? dataDirectory = null)
    {
        BaseDirectory = Path.GetFullPath(baseDirectory ?? AppContext.BaseDirectory);
        _requireExisting = dataDirectory is not null;
        DataDirectory = dataDirectory is null ? Path.Combine(BaseDirectory, "data") : Path.GetFullPath(dataDirectory);
        StateFilePath = Path.Combine(DataDirectory, "sticky-note.json");
        BackupFilePath = StateFilePath + ".bak";
    }

    public string BaseDirectory { get; }

    public string DataDirectory { get; }

    public string StateFilePath { get; }

    public string BackupFilePath { get; }

    public LoadResult Load()
    {
        try
        {
            var fileBytes = ReadStateFileBytes();
            var state = Parse(fileBytes);
            _savedHash = SHA256.HashData(fileBytes);
            return new LoadResult(state, true, true, null);
        }
        catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException && !_requireExisting &&
                                     _savedHash is null && !HasBackups(null))
        {
            return new LoadResult(new AppState(), false, true, null);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or DecoderFallbackException)
        {
            return new LoadResult(new AppState(), true, false, UiText.LoadDataFailed(ex.Message));
        }
    }

    internal static AppState Parse(byte[] fileBytes) => Parse(fileBytes, out _);

    internal static AppState Parse(byte[] fileBytes, out bool hasSavedAt)
    {
        using var memory = new MemoryStream(fileBytes, writable: false);
        using var reader = new StreamReader(memory, StrictUtf8, detectEncodingFromByteOrderMarks: true);
        var json = reader.ReadToEnd();
        using (var document = JsonDocument.Parse(json))
        {
            ValidateStateProperties(document.RootElement);
            hasSavedAt = document.RootElement.EnumerateObject().Any(p => p.Name.Equals(nameof(AppState.LastSavedAt), StringComparison.OrdinalIgnoreCase));
        }
        var state = JsonSerializer.Deserialize<AppState>(json, JsonOptions) ?? new AppState();
        if (state.Version > AppState.CurrentVersion)
        {
            throw new InvalidDataException(UiText.NewerFormat);
        }

        state.Window ??= new WindowStateData();
        state.ThemeId = NoteTheme.Find(state.ThemeId).Id;
        return state;
    }

    internal byte[] GetSavedBytes()
    {
        var bytes = ReadStateFileBytes();
        if (_savedHash is null || !SHA256.HashData(bytes).AsSpan().SequenceEqual(_savedHash))
        {
            throw new IOException(UiText.NoteConflict);
        }
        return bytes;
    }

    internal bool HasExternalChange(ref (long Size, long Modified)? lastChecked)
    {
        var expected = _savedHash;
        if (expected is null) return false;
        var info = new FileInfo(StateFilePath);
        if (!info.Exists) return true;
        var stamp = (info.Length, info.LastWriteTimeUtc.Ticks);
        if (lastChecked == stamp) return false;
        if (!SHA256.HashData(ReadStateFileBytes()).AsSpan().SequenceEqual(expected)) return true;
        lastChecked = stamp;
        return false;
    }

    public void Save(AppState state)
    {
        var previousVersion = state.Version;
        var savedAt = DateTimeOffset.Now;
        var jsonBytes = Serialize(state, savedAt);
        if (!_requireExisting && _savedHash is null)
        {
            Directory.CreateDirectory(DataDirectory);
        }
        using var writeLock = new FileStream(Path.Combine(DataDirectory, ".keisai-write.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var tempFile = StateFilePath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            WriteStagedFile(tempFile, jsonBytes);
            if (_savedHash is not null)
            {
                var original = GetSavedBytes();
                RetainHistory(original);
                RetainHistory(jsonBytes);
                if (previousVersion < AppState.CurrentVersion)
                {
                    var migrationBackupPath = $"{StateFilePath}.v{Math.Max(0, previousVersion)}.bak";
                    if (!File.Exists(migrationBackupPath))
                    {
                        File.Copy(StateFilePath, migrationBackupPath, overwrite: false);
                    }
                }
                var backupStage = BackupFilePath + $".{Guid.NewGuid():N}.tmp";
                try
                {
                    WriteStagedFile(backupStage, original);
                    File.Move(backupStage, BackupFilePath, overwrite: true);
                }
                finally
                {
                    File.Delete(backupStage);
                }
                // Drive may have delivered another revision while writing the history.
                GetSavedBytes();
                File.Move(tempFile, StateFilePath, overwrite: true);
            }
            else
            {
                if (_requireExisting || HasBackups(tempFile))
                {
                    throw new IOException(UiText.OriginalUnverified);
                }
                RetainHistory(jsonBytes);
                File.Move(tempFile, StateFilePath);
            }

            _savedHash = SHA256.HashData(jsonBytes);
            state.Version = AppState.CurrentVersion;
            state.LastSavedAt = savedAt;
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    internal static byte[] Serialize(AppState state, DateTimeOffset savedAt)
    {
        ArgumentNullException.ThrowIfNull(state);

        state.NormalizePages();
        state.ValidateResourceLimits();
        var previousVersion = state.Version;
        var previousLastSavedAt = state.LastSavedAt;
        byte[] jsonBytes;
        try
        {
            state.Version = AppState.CurrentVersion;
            state.LastSavedAt = savedAt;
            jsonBytes = JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions);
        }
        finally
        {
            state.Version = previousVersion;
            state.LastSavedAt = previousLastSavedAt;
        }
        if (jsonBytes.Length > MaximumStateFileBytes)
        {
            throw new InvalidDataException(UiText.SaveSizeLimit);
        }

        return jsonBytes;
    }

    internal static void WriteStagedFile(string path, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    public string HistoryDirectory => Path.Combine(DataDirectory, "sticky-note-history");

    private void RetainHistory(byte[] bytes)
    {
        Directory.CreateDirectory(HistoryDirectory);
        var path = Path.Combine(HistoryDirectory, Convert.ToHexString(SHA256.HashData(bytes)) + ".json");
        if (File.Exists(path)) return;
        var staged = path + $".{Guid.NewGuid():N}.tmp";
        try
        {
            WriteStagedFile(staged, bytes);
            File.Move(staged, path);
        }
        finally
        {
            File.Delete(staged);
        }
    }

    private bool HasBackups(string? ownTemp) => Directory.Exists(DataDirectory) &&
        (Directory.Exists(HistoryDirectory) || Directory.EnumerateFiles(DataDirectory, "sticky-note*")
            .Any(path => !string.Equals(path, ownTemp, StringComparison.OrdinalIgnoreCase)));

    private byte[] ReadStateFileBytes() => ReadBoundedFile(StateFilePath);

    internal static byte[] ReadBoundedFile(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (stream.Length > MaximumStateFileBytes)
        {
            throw new InvalidDataException(UiText.LoadSizeLimit);
        }

        var bytes = new byte[(int)stream.Length];
        var total = 0;
        while (total < bytes.Length)
        {
            var read = stream.Read(bytes, total, bytes.Length - total);
            if (read == 0)
            {
                Array.Resize(ref bytes, total);
                return bytes;
            }
            total += read;
        }

        if (stream.ReadByte() != -1)
        {
            throw new InvalidDataException(UiText.ReadSizeChanged);
        }
        return bytes;
    }

    private static void ValidateStateProperties(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException(UiText.ExpectedJsonObject);
        }

        var pagesPropertyCount = 0;
        var versionPropertyCount = 0;
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, "Version", StringComparison.OrdinalIgnoreCase))
            {
                if (++versionPropertyCount > 1)
                {
                    throw new JsonException(UiText.DuplicateVersion);
                }

                if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt32(out _))
                {
                    throw new JsonException(UiText.InvalidVersion);
                }

                continue;
            }

            if (!string.Equals(property.Name, "Pages", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (++pagesPropertyCount > 1)
            {
                throw new JsonException(UiText.DuplicatePages);
            }

            if (property.Value.ValueKind != JsonValueKind.Array)
            {
                throw new JsonException(UiText.InvalidPages);
            }

            if (property.Value.GetArrayLength() > AppState.MaximumPageCount)
            {
                throw new JsonException(UiText.PageLimit(AppState.MaximumPageCount));
            }
        }
    }
}

public sealed record LoadResult(AppState State, bool FileExisted, bool CanSave, string? Warning);
