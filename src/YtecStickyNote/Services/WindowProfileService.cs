using System.Globalization;
using System.IO;
using System.Text.Json;
using YtecStickyNote.Models;

namespace YtecStickyNote.Services;

public sealed class WindowProfileService
{
    public const int MaximumProfiles = 12;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public WindowProfileService(string? baseDirectory = null)
    {
        BaseDirectory = Path.GetFullPath(baseDirectory ?? AppContext.BaseDirectory);
        DataDirectory = Path.Combine(BaseDirectory, "data");
        StateFilePath = Path.Combine(DataDirectory, "window-state.json");
        BackupFilePath = Path.Combine(DataDirectory, "window-state.backup.json");
    }

    public string BaseDirectory { get; }

    public string DataDirectory { get; }

    public string StateFilePath { get; }

    public string BackupFilePath { get; }

    public WindowProfileLoadResult LoadOrMigrate(string layoutId, WindowStateData legacyPlacement)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layoutId);
        ArgumentNullException.ThrowIfNull(legacyPlacement);

        if (!File.Exists(StateFilePath))
        {
            var migrated = new WindowProfileState
            {
                Profiles = [WindowProfile.From(layoutId, legacyPlacement)]
            };
            try
            {
                WriteState(migrated);
                return new WindowProfileLoadResult(
                    migrated.Profiles[0].ToWindowStateData(),
                    false,
                    true,
                    true,
                    null);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return new WindowProfileLoadResult(
                    legacyPlacement,
                    false,
                    false,
                    false,
                    UiText.ProfileCreateFailed(ex.Message));
            }
        }

        try
        {
            var state = ReadStateWithRecovery();
            if (state.Version != WindowProfileState.CurrentVersion)
            {
                return new WindowProfileLoadResult(
                    null,
                    true,
                    false,
                    false,
                    UiText.NewerProfile(state.Version));
            }

            state.Profiles ??= [];
            var profile = state.Profiles.LastOrDefault(
                candidate => string.Equals(candidate.LayoutId, layoutId, StringComparison.Ordinal));
            return new WindowProfileLoadResult(
                profile?.ToWindowStateData(),
                true,
                true,
                profile is null,
                null, profile?.DesktopBounds);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return new WindowProfileLoadResult(
                null,
                true,
                false,
                false,
                UiText.ProfileReadFailed(ex.Message));
        }
    }

    public void Save(string layoutId, WindowStateData placement, DesktopBounds? desktopBounds = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layoutId);
        ArgumentNullException.ThrowIfNull(placement);

        var state = File.Exists(StateFilePath)
            ? ReadStateWithRecovery()
            : new WindowProfileState();
        if (state.Version != WindowProfileState.CurrentVersion)
        {
            throw new InvalidDataException(UiText.UnsupportedProfile(state.Version));
        }

        state.Profiles ??= [];
        state.Profiles.RemoveAll(
            profile => string.Equals(profile.LayoutId, layoutId, StringComparison.Ordinal));
        var updated = WindowProfile.From(layoutId, placement);
        updated.DesktopBounds = desktopBounds;
        state.Profiles.Add(updated);
        if (state.Profiles.Count > MaximumProfiles)
        {
            state.Profiles.RemoveRange(0, state.Profiles.Count - MaximumProfiles);
        }

        WriteState(state);
    }

    private WindowProfileState ReadStateWithRecovery()
    {
        try
        {
            return ReadState(StateFilePath);
        }
        catch (Exception primaryException) when (
            primaryException is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            WindowProfileState recovered;
            try
            {
                recovered = ReadState(BackupFilePath);
            }
            catch (Exception recoveryException) when (
                recoveryException is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                throw primaryException;
            }

            var timestamp = DateTimeOffset.Now.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
            var corruptPath = Path.Combine(DataDirectory, $"window-state.corrupt-{timestamp}.json");
            File.Copy(StateFilePath, corruptPath, overwrite: false);
            File.Copy(BackupFilePath, StateFilePath, overwrite: true);
            return recovered;
        }
    }

    private static WindowProfileState ReadState(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(UiText.MissingProfile, path);
        }

        var json = File.ReadAllText(path);
        var state = JsonSerializer.Deserialize<WindowProfileState>(json, JsonOptions)
            ?? throw new InvalidDataException(UiText.EmptyProfile);
        if (state.Version == WindowProfileState.CurrentVersion && state.Profiles?.Any(profile => profile is null) == true)
            throw new InvalidDataException(UiText.CorruptProfile);
        return state;
    }

    private void WriteState(WindowProfileState state)
    {
        Directory.CreateDirectory(DataDirectory);
        var staged = StateFilePath + $".{Guid.NewGuid():N}.tmp";
        var backupStage = staged + ".bak";
        try
        {
            PortableDataService.WriteStagedFile(staged, JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions));
            if (File.Exists(StateFilePath))
            {
                File.Copy(StateFilePath, backupStage);
                File.Move(backupStage, BackupFilePath, overwrite: true);
            }
            File.Move(staged, StateFilePath, overwrite: true);
        }
        finally
        {
            File.Delete(staged);
            File.Delete(backupStage);
        }
    }
}

public sealed record WindowProfileLoadResult(
    WindowStateData? Placement,
    bool FileExisted,
    bool CanSave,
    bool NeedsSave,
    string? Warning,
    DesktopBounds? DesktopBounds = null);
