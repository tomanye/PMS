using BSC.Shared;

namespace BSC.Domain.Scorecard;

public sealed record RatingBandRule(
    int Score,
    decimal? MinPercentInclusive,
    decimal? MaxPercentInclusive,
    string Description);

public sealed record KpiCalculationResult(
    decimal AchievementPercent,
    int RatingScore,
    decimal WeightedScore,
    KpiPerformanceStatus Status,
    decimal VarianceFromTarget);

/// <summary>
/// Reusable KPI achievement calculator supporting:
/// - HigherIsBetter: (Actual / Target) * 100
/// - LowerIsBetter: BR-033 linear inverse ((2 * Target - Actual) / |Target|) * 100 or Ratio inverse (Target / Actual) * 100
/// - RangeTarget: 100% inside [Min, Max] with proportional decay outside bounds
/// Safe handling for zero targets, negative values, and missing actuals.
/// </summary>
public static class KpiAchievementCalculator
{
    public static readonly IReadOnlyList<RatingBandRule> DefaultBands =
    [
        new(1, null, 59.99m, "Unsatisfactory"),
        new(2, 60.00m, 79.99m, "Needs Improvement"),
        new(3, 80.00m, 99.99m, "Meets Expectations"),
        new(4, 100.00m, 114.99m, "Exceeds Expectations"),
        new(5, 115.00m, null, "Exceptional")
    ];

    public static KpiCalculationResult Calculate(
        KpiPolarity polarity,
        InverseCalculationMode inverseMode,
        decimal target,
        decimal? actual,
        decimal? rangeMin,
        decimal? rangeMax,
        decimal weightPercent,
        IReadOnlyList<RatingBandRule>? customBands = null,
        decimal maxClampPercent = 150.00m)
    {
        if (!actual.HasValue)
        {
            return new KpiCalculationResult(0.00m, 1, 0.00m, KpiPerformanceStatus.NotStarted, -target);
        }

        var actualVal = actual.Value;
        decimal rawAchievement;

        if (polarity == KpiPolarity.RangeTarget && rangeMin.HasValue && rangeMax.HasValue)
        {
            if (actualVal >= rangeMin.Value && actualVal <= rangeMax.Value)
            {
                rawAchievement = 100.00m;
            }
            else if (actualVal < rangeMin.Value)
            {
                var denom = rangeMin.Value == 0m ? 1m : Math.Abs(rangeMin.Value);
                rawAchievement = (1m - ((rangeMin.Value - actualVal) / denom)) * 100.00m;
            }
            else
            {
                var denom = rangeMax.Value == 0m ? 1m : Math.Abs(rangeMax.Value);
                rawAchievement = (1m - ((actualVal - rangeMax.Value) / denom)) * 100.00m;
            }
        }
        else if (polarity == KpiPolarity.LowerIsBetter)
        {
            if (target == 0m)
            {
                rawAchievement = actualVal <= 0m ? 120.00m : 0.00m;
            }
            else if (inverseMode == InverseCalculationMode.RatioInverse)
            {
                if (actualVal <= 0m)
                    rawAchievement = maxClampPercent;
                else
                    rawAchievement = (target / actualVal) * 100.00m;
            }
            else
            {
                // Preserved OnePMS BR-033 inverse polarity formula
                rawAchievement = ((2m * target - actualVal) / Math.Abs(target)) * 100.00m;
            }
        }
        else
        {
            // HigherIsBetter
            if (target == 0m)
            {
                rawAchievement = actualVal > 0m ? 100.00m : 0.00m;
            }
            else if (target < 0m)
            {
                // Safe improvement calculation for negative financial/loss targets
                rawAchievement = ((target - (actualVal - target)) / Math.Abs(target)) * 100.00m;
            }
            else
            {
                rawAchievement = (actualVal / target) * 100.00m;
            }
        }

        var bounded = Math.Round(Math.Clamp(rawAchievement, 0.00m, maxClampPercent), 2);
        var activeBands = customBands is { Count: > 0 } ? customBands : DefaultBands;
        var band = activeBands.FirstOrDefault(b =>
            (!b.MinPercentInclusive.HasValue || bounded >= b.MinPercentInclusive.Value) &&
            (!b.MaxPercentInclusive.HasValue || bounded <= b.MaxPercentInclusive.Value))
            ?? activeBands[^1];

        var weightedScore = Math.Round(bounded * (weightPercent / 100.00m), 2);
        var status = bounded switch
        {
            >= 105.00m => KpiPerformanceStatus.Exceeded,
            >= 80.00m => KpiPerformanceStatus.OnTrack,
            >= 60.00m => KpiPerformanceStatus.AtRisk,
            _ => KpiPerformanceStatus.OffTrack
        };

        var variance = Math.Round(actualVal - target, 4);
        return new KpiCalculationResult(bounded, band.Score, weightedScore, status, variance);
    }
}
