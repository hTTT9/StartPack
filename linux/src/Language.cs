namespace StartPack.Linux;

internal static class Language
{
    static bool russian;

    // InvariantGlobalization is enabled. Read the POSIX locale directly.
    internal static bool IsRussian(string mode, params string[] locales)
    {
        if (mode is "ru" or "en") return mode == "ru";
        string locale = locales.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
        return string.Equals(locale?.Trim().Split('_', '-', '.', '@')[0], "ru", StringComparison.OrdinalIgnoreCase);
    }

    internal static void Select(string mode) => russian = IsRussian(mode,
        Environment.GetEnvironmentVariable("LC_ALL"),
        Environment.GetEnvironmentVariable("LC_MESSAGES"),
        Environment.GetEnvironmentVariable("LANG"));

    internal static string Text(string ru, string en) => russian ? ru : en;

    // Keep persisted keys stable across language switches.
    internal static string Label(string key) => russian ? key : key switch
    {
        "Все" => "All",
        "Программы" => "Apps",
        "Обход блокировок" => "Network tools",
        "Синий" => "Blue",
        "Зелёный" => "Green",
        "Янтарный" => "Amber",
        "Красный" => "Red",
        "По умолчанию" => "Default",
        _ => key
    };
}
