using BSC.Shared;

namespace BSC.Web.Localization;

public interface IBscUiLocalizer
{
    BscLanguage CurrentLanguage { get; }
    CalendarDisplayMode CurrentCalendarMode { get; }
    string CurrentEthiopianDateLabel { get; }
    string FormatDate(DateOnly gregorianDate);
    string T(string key);
    string Perspective(PerspectiveKind kind);
    string Tier(PerformanceTier tier);
}

public sealed class HttpBscUiLocalizer(IHttpContextAccessor httpContextAccessor) : IBscUiLocalizer
{
    public const string CookieName = "bsc_lang";
    public const string CalendarCookieName = "bsc_cal";

    public BscLanguage CurrentLanguage
    {
        get
        {
            var raw = httpContextAccessor.HttpContext?.Request.Cookies[CookieName];
            return string.Equals(raw, "en", StringComparison.OrdinalIgnoreCase)
                ? BscLanguage.English
                : BscLanguage.Amharic;
        }
    }

    public CalendarDisplayMode CurrentCalendarMode
    {
        get
        {
            var raw = httpContextAccessor.HttpContext?.Request.Cookies[CalendarCookieName];
            return raw?.ToLowerInvariant() switch
            {
                "ec" => CalendarDisplayMode.EthiopianPrimary,
                "gc" => CalendarDisplayMode.GregorianPrimary,
                _ => CalendarDisplayMode.DualEthiopianGregorian
            };
        }
    }

    public string CurrentEthiopianDateLabel =>
        FormatDate(DateOnly.FromDateTime(DateTime.UtcNow));

    public string FormatDate(DateOnly gregorianDate) =>
        EthiopianCalendarEngine.FormatDate(gregorianDate, CurrentCalendarMode, CurrentLanguage);

    public string T(string key) => BscBilingualCatalog.T(key, CurrentLanguage);
    public string Perspective(PerspectiveKind kind) => BscBilingualCatalog.GetPerspectiveLabel(kind, CurrentLanguage);
    public string Tier(PerformanceTier tier) => BscBilingualCatalog.GetTierLabel(tier, CurrentLanguage);
}
