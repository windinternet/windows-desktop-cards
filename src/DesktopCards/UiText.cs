using System.Globalization;
using System.Resources;

namespace DesktopCards;

internal static class UiText
{
    private static readonly ResourceManager Strings = new("DesktopCards.Strings", typeof(UiText).Assembly);
    private static CultureInfo culture = CultureInfo.GetCultureInfo("zh-CN");

    internal const string Chinese = "zh-CN";
    internal const string English = "en";

    internal static string Language => culture.Name;
    internal static void SetLanguage(string? language) =>
        culture = CultureInfo.GetCultureInfo(language == English ? English : Chinese);

    internal static string T(string key) =>
        Strings.GetString(key, culture) ?? throw new MissingManifestResourceException(key);

    internal static string T(string key, object value) => string.Format(culture, T(key), value);
}
