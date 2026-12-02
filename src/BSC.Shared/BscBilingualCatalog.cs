namespace BSC.Shared;

public sealed record PerspectiveMetadata(
    PerspectiveKind Kind,
    string AmharicName,
    string EnglishName,
    decimal DefaultWeightPercent);

public sealed record EthiopianMonthMetadata(
    EthiopianMonth Month,
    int SequenceOrder,
    string FieldKey,
    string AmharicName,
    string EnglishName,
    bool IsThirteenthMonth = false);

public static class BscBilingualCatalog
{
    public static readonly IReadOnlyDictionary<PerspectiveKind, PerspectiveMetadata> Perspectives =
        new Dictionary<PerspectiveKind, PerspectiveMetadata>
        {
            [PerspectiveKind.Customer] = new(
                PerspectiveKind.Customer,
                "ተገልጋይ",
                "Customer / Stakeholder",
                20.00m),
            [PerspectiveKind.Financial] = new(
                PerspectiveKind.Financial,
                "የፋይናንስ ቀጣይነትና ራስን መቻል",
                "Financial",
                20.00m),
            [PerspectiveKind.InternalProcess] = new(
                PerspectiveKind.InternalProcess,
                "የውስጥ አሰራር",
                "Internal Business Process",
                40.00m),
            [PerspectiveKind.LearningAndGrowth] = new(
                PerspectiveKind.LearningAndGrowth,
                "የሰው ሃብት ልማት፣ አመራርና አስተዳደር",
                "Learning & Growth",
                20.00m)
        };

    public static string GetPerspectiveLabel(PerspectiveKind kind, BscLanguage lang) =>
        Perspectives.TryGetValue(kind, out var meta)
            ? (lang == BscLanguage.Amharic ? $"{meta.AmharicName} ({meta.EnglishName})" : meta.EnglishName)
            : kind.ToString();

    public static string GetTierLabel(PerformanceTier tier, BscLanguage lang) => (tier, lang) switch
    {
        (PerformanceTier.Excellent, BscLanguage.Amharic) => "እጅግ በጣም ጥሩ (Excellent)",
        (PerformanceTier.Good, BscLanguage.Amharic) => "ጥሩ (Good)",
        (PerformanceTier.Satisfactory, BscLanguage.Amharic) => "አጥጋቢ (Satisfactory)",
        (PerformanceTier.NeedsImprovement, BscLanguage.Amharic) => "መሻሻል የሚያስፈልገው (Needs Improvement)",
        (PerformanceTier.Critical, BscLanguage.Amharic) => "አሳሳቢ (Critical)",
        (PerformanceTier.Excellent, _) => "Excellent (>= 100%)",
        (PerformanceTier.Good, _) => "Good (90–99.99%)",
        (PerformanceTier.Satisfactory, _) => "Satisfactory (75–89.99%)",
        (PerformanceTier.NeedsImprovement, _) => "Needs Improvement (50–74.99%)",
        _ => "Critical (< 50%)"
    };

    /// <summary>
    /// Complete 13 Ethiopian calendar months in exact sequence from መስከረም to ነሐሴ + ጳጉሜ (13th month).
    /// </summary>
    public static readonly IReadOnlyList<EthiopianMonthMetadata> EthiopianMonths =
    [
        new(EthiopianMonth.Meskerem, 1, "meskerem", "መስከረም", "Meskerem"),
        new(EthiopianMonth.Tikimt, 2, "tikimt", "ጥቅምት", "Tikimt"),
        new(EthiopianMonth.Hidar, 3, "hidar", "ኅዳር", "Hidar"),
        new(EthiopianMonth.Tahsas, 4, "tahsas", "ታኅሣሥ", "Tahsas"),
        new(EthiopianMonth.Tir, 5, "tir", "ጥር", "Tir"),
        new(EthiopianMonth.Yekatit, 6, "yekatit", "የካቲት", "Yekatit"),
        new(EthiopianMonth.Megabit, 7, "megabit", "መጋቢት", "Megabit"),
        new(EthiopianMonth.Miyazya, 8, "miyazya", "ሚያዝያ", "Miyazya"),
        new(EthiopianMonth.Ginbot, 9, "ginbot", "ግንቦት", "Ginbot"),
        new(EthiopianMonth.Sene, 10, "sene", "ሰኔ", "Sene"),
        new(EthiopianMonth.Hamle, 11, "hamle", "ሐምሌ", "Hamle"),
        new(EthiopianMonth.Nehase, 12, "nehasie", "ነሐሴ", "Nehase"),
        new(EthiopianMonth.Pagume, 13, "pagume", "ጳጉሜ", "Pagume", IsThirteenthMonth: true)
    ];

    /// <summary>
    /// Reference-only parsing mapping for legacy spreadsheet short-form month groupings.
    /// These abbreviation groups are never treated as individual months or database fields.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<EthiopianMonth>> AbbreviationGroupMonthMappings =
        new Dictionary<string, IReadOnlyList<EthiopianMonth>>(StringComparer.OrdinalIgnoreCase)
        {
            ["ሐ/ነ/መ"] = [EthiopianMonth.Hamle, EthiopianMonth.Nehase, EthiopianMonth.Meskerem],
            ["ጥ/ሕ/ታ"] = [EthiopianMonth.Tikimt, EthiopianMonth.Hidar, EthiopianMonth.Tahsas],
            ["ጥ/ኅ/ታ"] = [EthiopianMonth.Tikimt, EthiopianMonth.Hidar, EthiopianMonth.Tahsas],
            ["ጥ/የ/መ"] = [EthiopianMonth.Tir, EthiopianMonth.Yekatit, EthiopianMonth.Megabit],
            ["ሚ/ግ/ሰ"] = [EthiopianMonth.Miyazya, EthiopianMonth.Ginbot, EthiopianMonth.Sene]
        };

    public static string GetMonthAmharicName(EthiopianMonth month) =>
        EthiopianMonths.FirstOrDefault(m => m.Month == month)?.AmharicName ?? month.ToString();

    public static string GetMonthLabel(EthiopianMonth month, BscLanguage lang)
    {
        var meta = EthiopianMonths.FirstOrDefault(m => m.Month == month);
        if (meta is null) return month.ToString();
        return lang == BscLanguage.Amharic ? meta.AmharicName : $"{meta.AmharicName} ({meta.EnglishName})";
    }

    public static EthiopianMonth? ResolveEthiopianMonthToken(string? headerText)
    {
        if (string.IsNullOrWhiteSpace(headerText)) return null;
        var norm = headerText.Trim();

        // Check full Amharic names (including standard orthography variants such as ኅዳር/ሕዳር, ታኅሣሥ/ታህሳስ, ጳጉሜ/ጳጉሜን)
        if (norm.Contains("መስከረም", StringComparison.OrdinalIgnoreCase) || norm.Contains("Meskerem", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Meskerem;
        if (norm.Contains("ጥቅምት", StringComparison.OrdinalIgnoreCase) || norm.Contains("Tikimt", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Tikimt;
        if (norm.Contains("ኅዳር", StringComparison.OrdinalIgnoreCase) || norm.Contains("ሕዳር", StringComparison.OrdinalIgnoreCase) || norm.Contains("Hidar", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Hidar;
        if (norm.Contains("ታኅሣሥ", StringComparison.OrdinalIgnoreCase) || norm.Contains("ታህሳስ", StringComparison.OrdinalIgnoreCase) || norm.Contains("Tahsas", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Tahsas;
        if (norm.Contains("ጥር", StringComparison.OrdinalIgnoreCase) || norm.Contains("Tir", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Tir;
        if (norm.Contains("የካቲት", StringComparison.OrdinalIgnoreCase) || norm.Contains("Yekatit", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Yekatit;
        if (norm.Contains("መጋቢት", StringComparison.OrdinalIgnoreCase) || norm.Contains("Megabit", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Megabit;
        if (norm.Contains("ሚያዝያ", StringComparison.OrdinalIgnoreCase) || norm.Contains("Miyazya", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Miyazya;
        if (norm.Contains("ግንቦት", StringComparison.OrdinalIgnoreCase) || norm.Contains("Ginbot", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Ginbot;
        if (norm.Contains("ሰኔ", StringComparison.OrdinalIgnoreCase) || norm.Contains("Sene", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Sene;
        if (norm.Contains("ሐምሌ", StringComparison.OrdinalIgnoreCase) || norm.Contains("Hamle", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Hamle;
        if (norm.Contains("ነሐሴ", StringComparison.OrdinalIgnoreCase) || norm.Contains("Nehase", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Nehase;
        if (norm.Contains("ጳጉሜ", StringComparison.OrdinalIgnoreCase) || norm.Contains("Pagume", StringComparison.OrdinalIgnoreCase)) return EthiopianMonth.Pagume;

        return null;
    }

    public static IReadOnlyList<EthiopianMonth>? ResolveAbbreviationGroup(string? headerText)
    {
        if (string.IsNullOrWhiteSpace(headerText)) return null;
        var norm = headerText.Trim();
        foreach (var kv in AbbreviationGroupMonthMappings)
        {
            if (norm.Contains(kv.Key, StringComparison.OrdinalIgnoreCase))
                return kv.Value;
        }
        return null;
    }

    public static PerspectiveKind? DetectPerspectiveFromText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var norm = text.Trim();

        if (norm.Contains("ተገልጋይ", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("customer", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("stakeholder", StringComparison.OrdinalIgnoreCase))
            return PerspectiveKind.Customer;

        if (norm.Contains("ፋይናንስ", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("ራስን መቻል", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("financial", StringComparison.OrdinalIgnoreCase))
            return PerspectiveKind.Financial;

        if (norm.Contains("ውስጥ አሰራር", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("internal", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("process", StringComparison.OrdinalIgnoreCase))
            return PerspectiveKind.InternalProcess;

        if (norm.Contains("ሰው ሃብት", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("አመራር", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("learning", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("growth", StringComparison.OrdinalIgnoreCase))
            return PerspectiveKind.LearningAndGrowth;

        return null;
    }

    private static readonly IReadOnlyDictionary<string, (string Am, string En)> UiTerms =
        new Dictionary<string, (string Am, string En)>(StringComparer.OrdinalIgnoreCase)
        {
            ["AppTitle"] = ("የድርጅት ሚዛናዊ የውጤት ካርድ (BSC)", "Enterprise Balanced Scorecard (BSC)"),
            ["NavStrategyDesigner"] = ("የስትራቴጂ ካርታ እና ዲዛይነር", "Strategy Map & Drag-Drop Designer"),
            ["NavCascading"] = ("ተዋረዳዊ መስተጋብር (Cascading)", "Hierarchical Cascading & Traceability"),
            ["NavPlanImport"] = ("የ2019 ዕቅድ Excel ማስገቢያ", "Plan 2019 Excel Import & Cycles"),
            ["NavKpis"] = ("ቁልፍ የአፈጻጸም መለኪያዎች (KPIs)", "KPI Definitions & Scoring Engine"),
            ["NavKpiTracking"] = ("የ13 ወራት ወርሃዊ አፈጻጸም (Actual vs Target)", "13-Month Ethiopian Performance Entry"),
            ["NavReports"] = ("ሪፖርቶች እና ዳሽቦርድ", "Enterprise Reports & Heatmaps"),
            ["Baseline"] = ("መነሻ (Baseline)", "Baseline"),
            ["Meskerem"] = ("መስከረም", "መስከረም (Meskerem)"),
            ["Tikimt"] = ("ጥቅምት", "ጥቅምት (Tikimt)"),
            ["Hidar"] = ("ኅዳር", "ኅዳር (Hidar)"),
            ["Tahsas"] = ("ታኅሣሥ", "ታኅሣሥ (Tahsas)"),
            ["Tir"] = ("ጥር", "ጥር (Tir)"),
            ["Yekatit"] = ("የካቲት", "የካቲት (Yekatit)"),
            ["Megabit"] = ("መጋቢት", "መጋቢት (Megabit)"),
            ["Miyazya"] = ("ሚያዝያ", "ሚያዝያ (Miyazya)"),
            ["Ginbot"] = ("ግንቦት", "ግንቦት (Ginbot)"),
            ["Sene"] = ("ሰኔ", "ሰኔ (Sene)"),
            ["Hamle"] = ("ሐምሌ", "ሐምሌ (Hamle)"),
            ["Nehase"] = ("ነሐሴ", "ነሐሴ (Nehase)"),
            ["Pagume"] = ("ጳጉሜ", "ጳጉሜ (Pagume - 13th Month)"),
            ["HalfYear"] = ("የ6 ወር ዕቅድ", "Half-Year Cumulative"),
            ["AnnualTarget"] = ("ዓመታዊ ዕቅድ", "Annual Target"),
            ["ResponsibleUnit"] = ("ኃላፊ / የሥራ ክፍል", "Responsible Person / Unit"),
            ["Weight"] = ("ክብደት (%)", "Weight (%)"),
            ["Achievement"] = ("አፈጻጸም (%)", "Achievement (%)"),
            ["Status"] = ("ደረጃ", "Status"),
            ["Organization"] = ("ተቋማዊ (Organization)", "Organization / Corporate"),
            ["Directorate"] = ("ዳይሬክቶሬት (Directorate)", "Directorate / Department"),
            ["Team"] = ("ቡድን (Team)", "Team / Division"),
            ["Individual"] = ("ግለሰብ (Individual)", "Individual Employee"),
            ["NavSettings"] = ("የስርዓት ቅንብሮች እና የኢትዮጵያ ቀን መቁጠሪያ", "Enterprise Settings & Ethiopian Calendar"),
            ["CalendarMode"] = ("የቀን መቁጠሪያ ሁነታ", "Calendar Display Mode"),
            ["EthiopianDate"] = ("የኢትዮጵያ ቀን", "Ethiopian Date"),
            ["Holidays"] = ("የኢትዮጵያ ሕዝባዊ በዓላት", "Ethiopian Public Holidays"),
            ["SaveSettings"] = ("ቅንብሮችን አስቀምጥ", "Save Settings")
        };

    public static string T(string key, BscLanguage lang) =>
        UiTerms.TryGetValue(key, out var pair)
            ? (lang == BscLanguage.Amharic ? pair.Am : pair.En)
            : key;
}
