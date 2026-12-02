using System.Globalization;
using System.IO;
using System.Windows.Markup;

namespace YtecStickyNote;

public static class UiLanguage
{
    private const string FileName = "ui-language.txt";
    public static string Preference { get; private set; } = "auto";
    private static CultureInfo? _activeCulture;
    public static CultureInfo ActiveCulture => _activeCulture ?? CultureInfo.CurrentUICulture;
    public static bool IsEnglish => ActiveCulture.TwoLetterISOLanguageName != "ja";
    public static XmlLanguage DocumentLanguage => XmlLanguage.GetLanguage(IsEnglish ? "en-US" : "ja-JP");
    public static string MenuLabel => IsEnglish ? "Language ▾" : "言語 / Language ▾";
    public static string AutomaticLabel => IsEnglish ? "Use Windows language" : "Windows の表示言語を使う";
    public static string RestartHint => IsEnglish
        ? "To apply the language, choose Exit from the tray menu, then reopen Keisai."
        : "言語を反映するには、トレイの「終了」で罫彩を閉じ、もう一度開いてください。";

    public static void Initialize(string settingsDirectory)
    {
        var system = CultureInfo.CurrentUICulture;
        try
        {
            using var stream = File.OpenRead(Path.Combine(settingsDirectory, FileName));
            using var reader = new StreamReader(stream);
            Preference = stream.Length <= 32 ? reader.ReadToEnd().Trim() : "auto";
            if (Preference is not ("en" or "ja")) Preference = "auto";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Preference = "auto";
        }

        var culture = Preference switch
        {
            "ja" => CultureInfo.GetCultureInfo("ja-JP"),
            "en" => CultureInfo.GetCultureInfo("en-US"),
            _ when system.TwoLetterISOLanguageName is "en" or "ja" => system,
            _ => CultureInfo.GetCultureInfo("en-US")
        };
        _activeCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public static void SavePreference(string settingsDirectory, string choice)
    {
        if (choice is not ("auto" or "en" or "ja")) throw new ArgumentOutOfRangeException(nameof(choice));
        Directory.CreateDirectory(settingsDirectory);
        var destination = Path.Combine(settingsDirectory, FileName);
        var stage = destination + $".{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(stage, choice);
            File.Move(stage, destination, overwrite: true);
            Preference = choice;
        }
        finally { File.Delete(stage); }
    }
}
