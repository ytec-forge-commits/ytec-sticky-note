using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using YtecStickyNote.Services;

namespace YtecStickyNote;

public partial class MainWindow
{
    private sealed record PageMatches(int PageIndex, int First, List<int> Offsets, string Label);
    private sealed record RunPosition(int Offset, Run Run);

    private readonly Dictionary<string, string> _pageText = new();
    private List<PageMatches> _searchPages = [];
    private int _matchCount;
    private int _matchIndex = -1;
    private int _searchGeneration;
    private bool _selectingMatch;

    private void SearchScope_Changed(object sender, RoutedEventArgs e) => RefreshSearchResults(selectFirst: true);

    private void SearchPages_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_selectingMatch && SearchPages.SelectedItem is PageMatches page)
            SelectSearchResult(page.First);
    }

    private async void RefreshSearchResults(bool selectFirst, bool allowPageJump = true)
    {
        var generation = ++_searchGeneration;
        var query = SearchBox.Text;
        var current = _state.GetCurrentPageIndex();
        var all = SearchAllPages.IsChecked == true;
        var pages = new List<PageMatches>();
        var count = 0;
        _searchPages = [];
        _matchIndex = -1;
        _matchCount = 0;
        SearchPages.ItemsSource = null;
        SearchPages.Visibility = Visibility.Collapsed;
        SearchResultText.Text = "0 / 0";
        if (query.Length == 0) return;

        for (var i = all ? 0 : current; i < (all ? _state.Pages.Count : current + 1); i++)
        {
            var page = _state.Pages[i];
            if (!_pageText.TryGetValue(page.Id, out var text))
            {
                if (i == current)
                    text = SearchText(Editor.Document);
                else if (_editedPages.TryGetValue(page.Id, out var editor))
                    text = SearchText(editor.Document);
                else if (string.IsNullOrEmpty(page.RichTextXamlPackageBase64) && string.IsNullOrEmpty(page.RichTextRtfBase64))
                    text = page.PlainText;
                else
                {
                    // Yield between unopened rich documents so typing, closing, and switching remain responsive.
                    SearchResultText.Text = UiText.Searching;
                    await Dispatcher.Yield(DispatcherPriority.Background);
                    if (generation != _searchGeneration || _sessionEnding || _isClosing) return;
                    var document = new FlowDocument();
                    if (DocumentPersistence.Restore(document, page.RichTextXamlPackageBase64, page.RichTextRtfBase64)
                        == DocumentRestoreResult.Failed) continue;
                    text = SearchText(document);
                }
                _pageText[page.Id] = text;
            }
            var offset = text.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (offset < 0) continue;
            var start = Math.Max(0, offset - 12);
            var length = Math.Min(54, text.Length - start);
            var excerpt = text.Substring(start, length).Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (start > 0) excerpt = "…" + excerpt;
            if (start + length < text.Length) excerpt += "…";
            var offsets = new List<int>();
            while (offset >= 0)
            {
                offsets.Add(offset);
                offset = text.IndexOf(query, offset + 1, StringComparison.OrdinalIgnoreCase);
            }
            pages.Add(new PageMatches(i, count, offsets, UiText.PageExcerpt(i + 1, excerpt)));
            count += offsets.Count;
        }

        _searchPages = pages;
        _matchCount = count;
        if (count == 0)
        {
            SearchResultText.Text = "0 / 0";
            return;
        }
        var here = pages.Find(p => p.PageIndex == current);
        var first = here ?? pages[0];
        if (all)
        {
            _selectingMatch = true;
            SearchPages.ItemsSource = pages;
            SearchPages.SelectedItem = here;
            SearchPages.Visibility = Visibility.Visible;
            _selectingMatch = false;
        }
        if (selectFirst && (here is not null || allowPageJump))
            SelectSearchResult(first.First);
        else
        {
            // Updating counts while the user types must preserve the editor's caret and selection.
            _matchIndex = -1;
            SearchResultText.Text = UiText.MatchCount(count);
        }
    }

    private void MoveSearchResult(int direction)
    {
        if (_matchCount == 0) return;
        int index;
        if (_matchIndex >= 0)
            index = (_matchIndex + direction + _matchCount) % _matchCount;
        else
        {
            var current = _state.GetCurrentPageIndex();
            var page = direction > 0 ? _searchPages.Find(p => p.PageIndex >= current) ?? _searchPages[0]
                : _searchPages.FindLast(p => p.PageIndex <= current) ?? _searchPages[^1];
            index = page.First + (direction < 0 ? page.Offsets.Count - 1 : 0);
        }
        SelectSearchResult(index);
    }

    private void SelectSearchResult(int index)
    {
        var page = _searchPages.FindLast(p => p.First <= index)!;
        var delta = page.PageIndex - _state.GetCurrentPageIndex();
        if (delta != 0)
        {
            if (!CanMutatePersistedState) return;
            var focusEditor = Editor.IsKeyboardFocusWithin;
            MoveToAdjacentPage(delta, fromSearch: true);
            if (focusEditor) Editor.Focus();
        }
        var runs = new List<RunPosition>();
        SearchText(Editor.Document, runs);
        int start = page.Offsets[index - page.First], end = start + SearchBox.Text.Length;
        var first = runs.Find(r => r.Offset <= start && start < r.Offset + r.Run.Text.Length);
        var last = runs.Find(r => r.Offset < end && end <= r.Offset + r.Run.Text.Length);
        if (first is null || last is null) return;
        var from = first.Run.ContentStart.GetPositionAtOffset(start - first.Offset);
        var to = last.Run.ContentStart.GetPositionAtOffset(end - last.Offset);
        Editor.Selection.Select(from, to);
        from.Paragraph?.BringIntoView();
        _matchIndex = index;
        SearchResultText.Text = $"{index + 1} / {_matchCount}";
        _selectingMatch = true;
        SearchPages.SelectedItem = page;
        _selectingMatch = false;
    }

    private static string SearchText(FlowDocument document, List<RunPosition>? runs = null)
    {
        var text = new StringBuilder();
        foreach (var paragraph in EnumerateParagraphs(document.Blocks))
        {
            AppendInlines(paragraph.Inlines);
            text.Append('\n');
        }
        return text.ToString();

        void AppendInlines(InlineCollection inlines)
        {
            foreach (var inline in inlines)
            {
                switch (inline)
                {
                    case Run run:
                        runs?.Add(new RunPosition(text.Length, run));
                        text.Append(run.Text);
                        break;
                    case Span span:
                        AppendInlines(span.Inlines);
                        break;
                    default:
                        text.Append('\n');
                        break;
                }
            }
        }
    }
}
