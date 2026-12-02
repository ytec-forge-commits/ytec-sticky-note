using System.IO;
using System.Security.Cryptography;
using System.Text;
using YtecStickyNote.Models;

namespace YtecStickyNote.Services;

public sealed class HistoryPreview
{
    private readonly byte[] _hash;

    private HistoryPreview(string filePath, byte[] hash, AppState state, bool hasSavedAt)
    {
        FilePath = filePath;
        _hash = hash;
        SavedAt = hasSavedAt ? state.LastSavedAt : null;
        PageCount = state.Pages.Count;
        Excerpt = Summarize(state.GetCurrentPage().PlainText);
    }

    public string FilePath { get; }
    public DateTimeOffset? SavedAt { get; }
    public string DisplayTime => SavedAt?.ToLocalTime().ToString(UiLanguage.IsEnglish ? "G" : "yyyy/MM/dd HH:mm:ss", UiLanguage.ActiveCulture) ?? UiText.NoTimestamp;
    public int PageCount { get; }
    public string Excerpt { get; }

    public static HistoryPreview Read(string path)
    {
        var bytes = PortableDataService.ReadBoundedFile(path);
        var state = PortableDataService.Parse(bytes, out var hasSavedAt);
        return new HistoryPreview(Path.GetFullPath(path), SHA256.HashData(bytes), state, hasSavedAt);
    }

    internal byte[] ReadVerified()
    {
        var bytes = PortableDataService.ReadBoundedFile(FilePath);
        if (!SHA256.HashData(bytes).AsSpan().SequenceEqual(_hash))
            throw new IOException(UiText.HistoryChanged);
        return bytes;
    }

    internal NotePageState CopyPage(int index)
    {
        var pages = PortableDataService.Parse(ReadVerified()).Pages;
        if (index < 0 || index >= pages.Count) throw new InvalidDataException(UiText.PageReadFailed);
        var page = pages[index];
        page.Id = Guid.NewGuid().ToString("N");
        return page;
    }

    internal string[] PreviewPages()
    {
        var state = PortableDataService.Parse(ReadVerified());
        return state.Pages.Select((page, i) => UiText.PageExcerpt(i + 1, Summarize(page.PlainText))).ToArray();
    }

    private static string Summarize(string text)
    {
        var result = new StringBuilder();
        bool space = false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                space = result.Length > 0;
                continue;
            }
            if (result.Length >= 96) return result.Append('…').ToString();
            if (space) result.Append(' ');
            space = false;
            result.Append(rune.ToString());
        }
        return result.Length == 0 ? UiText.NoText : result.ToString();
    }
}
