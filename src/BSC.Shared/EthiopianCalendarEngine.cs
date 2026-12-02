namespace BSC.Shared;

public sealed record EthiopianDateValue(
    int Year,
    int Month,
    int Day,
    EthiopianMonth MonthEnum,
    string AmharicMonthName,
    string EnglishMonthName,
    bool IsLeapYear,
    int FiscalQuarter);

public sealed record EthiopianPublicHolidaySeed(
    string NameAm,
    string NameEn,
    int EthMonth,
    int EthDay,
    bool IsPublicHoliday,
    string Notes);

/// <summary>
/// Mathematically verified bidirectional Ethiopian <-> Gregorian calendar conversion engine
/// using the Beyene-Kudlek Julian Day Number (JDN) algorithm with full 13-month Pagume leap-year support.
/// </summary>
public static class EthiopianCalendarEngine
{
    private const int JdEpochOffsetAmeteMihret = 1723856;

    public static bool IsEthiopianLeapYear(int ethYear) => (ethYear + 1) % 4 == 0;

    public static int GetDaysInEthiopianMonth(int ethYear, int ethMonth) =>
        ethMonth switch
        {
            13 => IsEthiopianLeapYear(ethYear) ? 6 : 5,
            >= 1 and <= 12 => 30,
            _ => throw new ArgumentOutOfRangeException(nameof(ethMonth), "Ethiopian month must be between 1 and 13.")
        };

    public static int GregorianToJdn(int year, int month, int day)
    {
        var a = (14 - month) / 12;
        var y = year + 4800 - a;
        var m = month + 12 * a - 3;
        return day + (153 * m + 2) / 5 + 365 * y + y / 4 - y / 100 + y / 400 - 32045;
    }

    public static DateOnly JdnToGregorian(int jdn)
    {
        var a = jdn + 32044;
        var b = (4 * a + 3) / 146097;
        var c = a - (146097 * b) / 4;
        var d = (4 * c + 3) / 1461;
        var e = c - (1461 * d) / 4;
        var m = (5 * e + 2) / 153;
        var day = e - (153 * m + 2) / 5 + 1;
        var month = m + 3 - 12 * (m / 10);
        var year = 100 * b + d - 4800 + m / 10;
        return new DateOnly(year, month, day);
    }

    public static int EthiopianToJdn(int ethYear, int ethMonth, int ethDay) =>
        JdEpochOffsetAmeteMihret + 365 + 365 * (ethYear - 1) + (ethYear / 4) + 30 * ethMonth + ethDay - 31;

    public static EthiopianDateValue ToEthiopian(DateOnly gregorianDate)
    {
        var jdn = GregorianToJdn(gregorianDate.Year, gregorianDate.Month, gregorianDate.Day);
        var r = (jdn - JdEpochOffsetAmeteMihret) % 1461;
        if (r < 0) r += 1461;
        var n = (r % 365) + 365 * (r / 1460);
        var year = 4 * ((jdn - JdEpochOffsetAmeteMihret) / 1461) + (r / 365) - (r / 1460);
        var month = (n / 30) + 1;
        var day = (n % 30) + 1;
        var monthEnum = (EthiopianMonth)month;
        var meta = BscBilingualCatalog.EthiopianMonths.First(m => m.Month == monthEnum);
        return new EthiopianDateValue(
            year,
            month,
            day,
            monthEnum,
            meta.AmharicName,
            meta.EnglishName,
            IsEthiopianLeapYear(year),
            GetFiscalQuarter(monthEnum));
    }

    public static DateOnly ToGregorian(int ethYear, int ethMonth, int ethDay)
    {
        if (ethMonth is < 1 or > 13)
            throw new ArgumentOutOfRangeException(nameof(ethMonth), "Ethiopian month must be between 1 (Meskerem) and 13 (Pagume).");
        var maxDays = GetDaysInEthiopianMonth(ethYear, ethMonth);
        var clampedDay = Math.Clamp(ethDay, 1, maxDays);
        var jdn = EthiopianToJdn(ethYear, ethMonth, clampedDay);
        return JdnToGregorian(jdn);
    }

    public static int GetFiscalQuarter(EthiopianMonth month) =>
        month switch
        {
            EthiopianMonth.Hamle or EthiopianMonth.Nehase or EthiopianMonth.Pagume or EthiopianMonth.Meskerem => 1, // ሐ/ነ/መ
            EthiopianMonth.Tikimt or EthiopianMonth.Hidar or EthiopianMonth.Tahsas => 2, // ጥ/ሕ/ታ
            EthiopianMonth.Tir or EthiopianMonth.Yekatit or EthiopianMonth.Megabit => 3, // ጥ/የ/መ
            _ => 4 // ሚ/ግ/ሰ
        };

    public static string FormatEthiopianNumeric(DateOnly gregorianDate)
    {
        var eth = ToEthiopian(gregorianDate);
        return $"{eth.Day}/{eth.Month}/{eth.Year} ዓ.ም";
    }

    public static string FormatDate(DateOnly gregorianDate, CalendarDisplayMode mode, BscLanguage lang)
    {
        var eth = ToEthiopian(gregorianDate);
        var ethLabel = lang == BscLanguage.Amharic
            ? $"{eth.AmharicMonthName} {eth.Day}፣ {eth.Year} ዓ.ም"
            : $"{eth.EnglishMonthName} {eth.Day}, {eth.Year} EC";
        var gcLabel = gregorianDate.ToString("yyyy-MM-dd");

        return mode switch
        {
            CalendarDisplayMode.EthiopianPrimary => ethLabel,
            CalendarDisplayMode.GregorianPrimary => gcLabel,
            _ => $"{ethLabel} ({gcLabel})"
        };
    }

    public static IReadOnlyList<EthiopianPublicHolidaySeed> GetDefaultHolidays() =>
    [
        new("እንቁጣጣሽ (አዲስ ዓመት)", "Enkutatash (Ethiopian New Year)", 1, 1, true, "Meskerem 1"),
        new("መስቀል", "Meskel (Finding of the True Cross)", 1, 17, true, "Meskerem 17"),
        new("ገና (ልደት)", "Genna (Ethiopian Christmas)", 4, 29, true, "Tahsas 29 (28 in leap year)"),
        new("ጥምቀት", "Timkat (Epiphany)", 5, 11, true, "Tir 11"),
        new("የአድዋ ድል በዓል", "Adwa Victory Day", 6, 23, true, "Yekatit 23"),
        new("የሰራተኞች ቀን", "International Workers Day", 8, 23, true, "Miyazya 23"),
        new("የአርበኞች ድል ቀን", "Patriots' Victory Day", 8, 27, true, "Miyazya 27"),
        new("ግንቦት 20", "Ginbot 20 National Day", 9, 20, true, "Ginbot 20")
    ];
}
