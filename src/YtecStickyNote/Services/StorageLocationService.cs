using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using YtecStickyNote.Models;

namespace YtecStickyNote.Services;

public sealed class StorageLocationService(string defaultDirectory, string settingsDirectory)
{
    public string DefaultDirectory { get; } = Path.TrimEndingDirectorySeparator(Path.GetFullPath(defaultDirectory));
    public string SettingsDirectory => Path.GetDirectoryName(SettingsFile)!;
    private string SettingsFile { get; } = Path.Combine(settingsDirectory, "storage-location.json");
    public string RecoveryDirectory { get; } = Path.Combine(settingsDirectory, "recovery");

    public static StorageLocationService ForProfile(AppRuntimeProfile profile)
    {
        var root = profile.StorageBaseDirectory;
        var settings = AppRuntimeOptions.IsTestMode || profile.IsPackaged
            ? root
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Y-TEC", "StickyNote", "storage-locations",
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                    Path.TrimEndingDirectorySeparator(root).ToUpperInvariant()))));
        return new StorageLocationService(Path.Combine(root, "data"), settings);
    }

    public PortableDataService Resolve()
    {
        try
        {
            using var stream = File.OpenRead(SettingsFile);
            var settings = JsonSerializer.Deserialize<LocationSettings>(stream)
                ?? throw new InvalidDataException(UiText.LocationReadFailed);
            if (settings.Version != 1 || settings.DataDirectory is { } directory && !Path.IsPathFullyQualified(directory))
            {
                throw new InvalidDataException(UiText.InvalidLocation);
            }
            return new PortableDataService(dataDirectory: settings.DataDirectory ?? DefaultDirectory);
        }
        catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return CreateService(DefaultDirectory);
        }
    }

    public StorageSelection ReadExisting(string directory)
    {
        var service = CreateService(directory);
        var loaded = service.Load();
        if (!loaded.FileExisted || !loaded.CanSave)
        {
            throw new InvalidDataException(loaded.Warning ?? UiText.NoNoteAtLocation);
        }
        return new StorageSelection(service, loaded);
    }

    public StorageSelection Copy(PortableDataService source, string directory)
    {
        var destination = CreateService(directory);
        if (SameDirectory(source.DataDirectory, destination.DataDirectory))
        {
            throw new IOException(UiText.ChooseDifferentFolder);
        }

        var bytes = source.GetSavedBytes();
        return CopyBytes(bytes, destination, source);
    }

    public StorageSelection CopyHistory(string file, string directory)
    {
        var bytes = PortableDataService.ReadBoundedFile(file);
        PortableDataService.Parse(bytes);
        return CopyBytes(bytes, CreateService(directory));
    }

    public StorageSelection CopyHistory(HistoryPreview preview, string directory) =>
        CopyBytes(preview.ReadVerified(), CreateService(directory));

    private StorageSelection CopyBytes(byte[] bytes, PortableDataService destination, PortableDataService? source = null)
    {
        Directory.CreateDirectory(destination.DataDirectory);
        var staged = Path.Combine(destination.DataDirectory, $".keisai-transfer-{Guid.NewGuid():N}.tmp");
        try
        {
            EnsureCopyTarget(destination.DataDirectory, staged);
            PortableDataService.WriteStagedFile(staged, bytes);
            if (!File.ReadAllBytes(staged).AsSpan().SequenceEqual(bytes))
            {
                throw new IOException(UiText.CopyMismatch);
            }
            EnsureCopyTarget(destination.DataDirectory, staged);
            if (source is not null)
            {
                foreach (var backup in Directory.EnumerateFiles(source.DataDirectory, "sticky-note.json*.bak"))
                    CopyCompanion(backup, destination.DataDirectory);
                if (Directory.Exists(source.HistoryDirectory))
                {
                    if (new DirectoryInfo(source.HistoryDirectory).LinkTarget is not null)
                        throw new IOException(UiText.HistoryLink);
                    Directory.CreateDirectory(destination.HistoryDirectory);
                    foreach (var file in Directory.EnumerateFiles(source.HistoryDirectory, "*.json"))
                        CopyCompanion(file, destination.HistoryDirectory);
                }
                source.GetSavedBytes();
            }
            File.Move(staged, destination.StateFilePath);
            return ReadExisting(destination.DataDirectory);
        }
        finally
        {
            if (File.Exists(staged))
            {
                File.Delete(staged);
            }
        }
    }

    private static void CopyCompanion(string path, string directory)
    {
        if (new FileInfo(path).LinkTarget is not null)
            throw new IOException(UiText.LinkedBackup);
        var target = Path.Combine(directory, Path.GetFileName(path));
        var bytes = PortableDataService.ReadBoundedFile(path);
        PortableDataService.WriteStagedFile(target, bytes);
        if (!PortableDataService.ReadBoundedFile(target).AsSpan().SequenceEqual(bytes))
            throw new IOException(UiText.HistoryCopyFailed);
    }

    public void SetLocation(StorageSelection selection)
    {
        selection.Service.GetSavedBytes();
        var directory = selection.Service.DataDirectory;
        var settings = new LocationSettings(1, SameDirectory(directory, DefaultDirectory) ? null : directory);
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        var staged = SettingsFile + $".{Guid.NewGuid():N}.tmp";
        try
        {
            PortableDataService.WriteStagedFile(staged, JsonSerializer.SerializeToUtf8Bytes(settings));
            File.Move(staged, SettingsFile, overwrite: true);
        }
        finally
        {
            if (File.Exists(staged))
            {
                File.Delete(staged);
            }
        }
    }

    public string SaveRecovery(AppState state)
    {
        var id = DateTime.Now.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture) + $"-{Guid.NewGuid():N}";
        var directory = Path.Combine(RecoveryDirectory, id);
        var service = new PortableDataService(directory);
        Directory.CreateDirectory(service.DataDirectory);
        var staged = service.StateFilePath + ".tmp";
        PortableDataService.WriteStagedFile(staged, PortableDataService.Serialize(state, DateTimeOffset.Now));
        File.Move(staged, service.StateFilePath);
        return service.DataDirectory;
    }

    public IEnumerable<string> RecoveryFiles()
    {
        if (!Directory.Exists(RecoveryDirectory)) yield break;
        foreach (var directory in Directory.EnumerateDirectories(RecoveryDirectory))
        {
            var path = Path.Combine(directory, "data", "sticky-note.json");
            if (File.Exists(path)) yield return path;
        }
    }

    public string? FindLatestRecovery() => RecoveryFiles().OrderDescending().Select(Path.GetDirectoryName).FirstOrDefault();

    internal static bool SameDirectory(string left, string right) =>
        string.Equals(Path.TrimEndingDirectorySeparator(left), Path.TrimEndingDirectorySeparator(right),
            StringComparison.OrdinalIgnoreCase);

    private PortableDataService CreateService(string directory) =>
        SameDirectory(directory, DefaultDirectory)
            ? new PortableDataService(Path.GetDirectoryName(DefaultDirectory)!)
            : new PortableDataService(dataDirectory: Path.TrimEndingDirectorySeparator(directory));

    private void EnsureCopyTarget(string directory, string staged)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            if (SameDirectory(entry, staged) ||
                SameDirectory(directory, DefaultDirectory) &&
                Path.GetFileName(entry) is "window-state.json" or "window-state.backup.json")
            {
                continue;
            }
            throw new IOException(UiText.EmptyFolderRequired);
        }
    }

    private sealed record LocationSettings(int Version, [property: System.Text.Json.Serialization.JsonRequired] string? DataDirectory);
}

public sealed record StorageSelection(PortableDataService Service, LoadResult Loaded);
