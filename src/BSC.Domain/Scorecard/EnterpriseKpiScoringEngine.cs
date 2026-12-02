using System.Globalization;
using BSC.Shared;

namespace BSC.Domain.Scorecard;

public sealed record PerformanceThresholdConfig(
    decimal ExcellentMin = 100.00m,
    decimal GoodMin = 90.00m,
    decimal SatisfactoryMin = 75.00m,
    decimal NeedsImprovementMin = 50.00m);

public sealed record EnterpriseKpiScoreResult(
    decimal EffectiveActual,
    decimal AchievementPercent,
    PerformanceTier Tier,
    string TierLabelAmharic,
    string TierLabelEnglish,
    decimal Variance,
    decimal WeightedContribution,
    bool IsOutOfAllowableBounds,
    string? ValidationNote);

public sealed record KpiRollupInput(
    decimal Target,
    decimal? Actual,
    decimal? Numerator,
    decimal? Denominator,
    decimal WeightPercent,
    decimal ProratedFactor = 1.0m,
    bool IsNonEligible = false);

public sealed record KpiRollupResult(
    decimal AggregatedTarget,
    decimal AggregatedActual,
    decimal AggregatedAchievementPercent,
    PerformanceTier Tier,
    int IncludedCount,
    int ExcludedNonEligibleCount);

/// <summary>
/// Safe deterministic recursive-descent math expression evaluator (no eval / no reflection / no SQL).
/// Supported symbols: ACTUAL, TARGET, NUMERATOR, DENOMINATOR, BASELINE, +, -, *, /, (, ).
/// </summary>
public static class FormulaExpressionEvaluator
{
    public static Result<decimal> Evaluate(
        string expression,
        decimal actual,
        decimal target,
        decimal numerator = 0m,
        decimal denominator = 0m,
        decimal baseline = 0m)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return Result<decimal>.Failure("Formula expression cannot be empty.");

        if (expression.Length > 300)
            return Result<decimal>.Failure("Formula expression exceeds maximum length of 300 characters.");

        var vars = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["ACTUAL"] = actual,
            ["TARGET"] = target,
            ["NUMERATOR"] = numerator,
            ["DENOMINATOR"] = denominator,
            ["BASELINE"] = baseline
        };

        try
        {
            var tokens = Tokenize(expression);
            var pos = 0;
            var value = ParseExpression(tokens, ref pos, vars);
            if (pos != tokens.Count)
                return Result<decimal>.Failure($"Unexpected token '{tokens[pos]}' in formula.");
            return Result<decimal>.Success(value);
        }
        catch (DivideByZeroException)
        {
            return Result<decimal>.Success(0m);
        }
        catch (Exception ex)
        {
            return Result<decimal>.Failure($"Invalid formula expression: {ex.Message}");
        }
    }

    private static List<string> Tokenize(string expr)
    {
        var tokens = new List<string>();
        var i = 0;
        while (i < expr.Length)
        {
            var c = expr[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }

            if (c is '+' or '-' or '*' or '/' or '(' or ')')
            {
                tokens.Add(c.ToString());
                i++;
                continue;
            }

            if (char.IsDigit(c) || c == '.')
            {
                var start = i;
                while (i < expr.Length && (char.IsDigit(expr[i]) || expr[i] == '.')) i++;
                tokens.Add(expr[start..i]);
                continue;
            }

            if (char.IsLetter(c) || c == '_')
            {
                var start = i;
                while (i < expr.Length && (char.IsLetterOrDigit(expr[i]) || expr[i] == '_')) i++;
                tokens.Add(expr[start..i]);
                continue;
            }

            throw new FormatException($"Unsupported character '{c}'.");
        }
        return tokens;
    }

    private static decimal ParseExpression(List<string> tokens, ref int pos, IReadOnlyDictionary<string, decimal> vars)
    {
        var left = ParseTerm(tokens, ref pos, vars);
        while (pos < tokens.Count && (tokens[pos] == "+" || tokens[pos] == "-"))
        {
            var op = tokens[pos++];
            var right = ParseTerm(tokens, ref pos, vars);
            left = op == "+" ? left + right : left - right;
        }
        return left;
    }

    private static decimal ParseTerm(List<string> tokens, ref int pos, IReadOnlyDictionary<string, decimal> vars)
    {
        var left = ParseFactor(tokens, ref pos, vars);
        while (pos < tokens.Count && (tokens[pos] == "*" || tokens[pos] == "/"))
        {
            var op = tokens[pos++];
            var right = ParseFactor(tokens, ref pos, vars);
            if (op == "/")
            {
                if (right == 0m) throw new DivideByZeroException();
                left /= right;
            }
            else
            {
                left *= right;
            }
        }
        return left;
    }

    private static decimal ParseFactor(List<string> tokens, ref int pos, IReadOnlyDictionary<string, decimal> vars)
    {
        if (pos >= tokens.Count) throw new FormatException("Unexpected end of expression.");
        var tok = tokens[pos];

        if (tok == "-")
        {
            pos++;
            return -ParseFactor(tokens, ref pos, vars);
        }
        if (tok == "+")
        {
            pos++;
            return ParseFactor(tokens, ref pos, vars);
        }
        if (tok == "(")
        {
            pos++;
            var inner = ParseExpression(tokens, ref pos, vars);
            if (pos >= tokens.Count || tokens[pos] != ")")
                throw new FormatException("Missing closing parenthesis.");
            pos++;
            return inner;
        }

        pos++;
        if (decimal.TryParse(tok, NumberStyles.Number, CultureInfo.InvariantCulture, out var num))
            return num;

        if (vars.TryGetValue(tok, out var varVal))
            return varVal;

        throw new FormatException($"Unknown symbol '{tok}'.");
    }
}

public static class EnterpriseKpiScoringEngine
{
    public static PerformanceTier ClassifyTier(decimal achievementPercent, PerformanceThresholdConfig? thresholds = null)
    {
        var t = thresholds ?? new PerformanceThresholdConfig();
        if (achievementPercent >= t.ExcellentMin) return PerformanceTier.Excellent;
        if (achievementPercent >= t.GoodMin) return PerformanceTier.Good;
        if (achievementPercent >= t.SatisfactoryMin) return PerformanceTier.Satisfactory;
        if (achievementPercent >= t.NeedsImprovementMin) return PerformanceTier.NeedsImprovement;
        return PerformanceTier.Critical;
    }

    public static EnterpriseKpiScoreResult Evaluate(
        KpiMeasurementType measurementType,
        KpiPolarity polarity,
        InverseCalculationMode inverseMode,
        decimal target,
        decimal? actual,
        decimal? numerator = null,
        decimal? denominator = null,
        decimal baseline = 0m,
        decimal? rangeMin = null,
        decimal? rangeMax = null,
        decimal weightPercent = 100m,
        int decimalPrecision = 2,
        decimal? minAllowable = null,
        decimal? maxAllowable = null,
        string? formulaExpression = null,
        PerformanceThresholdConfig? thresholds = null,
        decimal maxClampPercent = 150.00m)
    {
        if (!actual.HasValue && !(numerator.HasValue && denominator.HasValue))
        {
            var zeroTier = PerformanceTier.Critical;
            return new EnterpriseKpiScoreResult(
                0m, 0m, zeroTier,
                BscBilingualCatalog.GetTierLabel(zeroTier, BscLanguage.Amharic),
                BscBilingualCatalog.GetTierLabel(zeroTier, BscLanguage.English),
                -target, 0m, false, "No actual value recorded yet.");
        }

        decimal effectiveActual = actual ?? 0m;
        if (numerator.HasValue && denominator.HasValue)
        {
            if (denominator.Value == 0m)
                effectiveActual = 0m;
            else
                effectiveActual = measurementType == KpiMeasurementType.Percentage
                    ? (numerator.Value / denominator.Value) * 100m
                    : (numerator.Value / denominator.Value);
        }

        if (!string.IsNullOrWhiteSpace(formulaExpression))
        {
            var formulaRes = FormulaExpressionEvaluator.Evaluate(
                formulaExpression, effectiveActual, target, numerator ?? 0m, denominator ?? 0m, baseline);
            if (formulaRes.IsSuccess)
                effectiveActual = formulaRes.Value;
        }

        bool outOfBounds = false;
        string? note = null;
        if (minAllowable.HasValue && effectiveActual < minAllowable.Value)
        {
            outOfBounds = true;
            note = $"Actual {effectiveActual:F2} is below minimum allowable threshold ({minAllowable.Value:F2}).";
            effectiveActual = minAllowable.Value;
        }
        if (maxAllowable.HasValue && effectiveActual > maxAllowable.Value)
        {
            outOfBounds = true;
            note = $"Actual {effectiveActual:F2} exceeds maximum allowable threshold ({maxAllowable.Value:F2}).";
            effectiveActual = maxAllowable.Value;
        }

        effectiveActual = Math.Round(effectiveActual, Math.Clamp(decimalPrecision, 0, 4));

        decimal rawAchievement;
        if (measurementType == KpiMeasurementType.BinaryYesNo)
        {
            var targetYes = target >= 1m;
            var actualYes = effectiveActual >= 1m;
            rawAchievement = (targetYes == actualYes) ? 100.00m : 0.00m;
        }
        else if (polarity == KpiPolarity.RangeTarget && rangeMin.HasValue && rangeMax.HasValue)
        {
            if (effectiveActual >= rangeMin.Value && effectiveActual <= rangeMax.Value)
            {
                rawAchievement = 100.00m;
            }
            else if (effectiveActual < rangeMin.Value)
            {
                var denom = rangeMin.Value == 0m ? 1m : Math.Abs(rangeMin.Value);
                rawAchievement = (1m - ((rangeMin.Value - effectiveActual) / denom)) * 100.00m;
            }
            else
            {
                var denom = rangeMax.Value == 0m ? 1m : Math.Abs(rangeMax.Value);
                rawAchievement = (1m - ((effectiveActual - rangeMax.Value) / denom)) * 100.00m;
            }
        }
        else if (polarity == KpiPolarity.LowerIsBetter)
        {
            if (target == 0m)
                rawAchievement = effectiveActual <= 0m ? 100.00m : 0.00m;
            else if (inverseMode == InverseCalculationMode.Br033LinearInverse)
                rawAchievement = ((2m * target - effectiveActual) / Math.Abs(target)) * 100.00m;
            else
                rawAchievement = effectiveActual <= 0m ? maxClampPercent : (target / effectiveActual) * 100.00m;
        }
        else
        {
            if (target == 0m)
                rawAchievement = effectiveActual > 0m ? 100.00m : 0.00m;
            else if (target < 0m)
                rawAchievement = ((target - (effectiveActual - target)) / Math.Abs(target)) * 100.00m;
            else
                rawAchievement = (effectiveActual / target) * 100.00m;
        }

        var boundedAch = Math.Round(Math.Clamp(rawAchievement, 0.00m, maxClampPercent), 2);
        var tier = ClassifyTier(boundedAch, thresholds);
        var variance = Math.Round(effectiveActual - target, Math.Clamp(decimalPrecision, 0, 4));
        var weighted = Math.Round(boundedAch * (weightPercent / 100.00m), 2);

        return new EnterpriseKpiScoreResult(
            effectiveActual,
            boundedAch,
            tier,
            BscBilingualCatalog.GetTierLabel(tier, BscLanguage.Amharic),
            BscBilingualCatalog.GetTierLabel(tier, BscLanguage.English),
            variance,
            weighted,
            outOfBounds,
            note);
    }
}

/// <summary>
/// Measurement-type-aware hierarchical aggregation (Individual -> Team -> Directorate -> Organization).
/// Prevents blindly averaging percentages or ratios when Numerator/Denominator or Sum semantics apply.
/// Excludes NonEligible employee records and respects ProratedWeightFactor.
/// </summary>
public static class EnterpriseKpiAggregationEngine
{
    public static KpiRollupResult Aggregate(
        KpiMeasurementType measurementType,
        KpiAggregationMethod aggregationMethod,
        KpiPolarity polarity,
        InverseCalculationMode inverseMode,
        IEnumerable<KpiRollupInput> inputs,
        PerformanceThresholdConfig? thresholds = null)
    {
        var all = inputs.ToList();
        var excludedCount = all.Count(x => x.IsNonEligible);
        var active = all.Where(x => !x.IsNonEligible && (x.Actual.HasValue || (x.Numerator.HasValue && x.Denominator.HasValue))).ToList();

        if (active.Count == 0)
            return new KpiRollupResult(0m, 0m, 0m, PerformanceTier.Critical, 0, excludedCount);

        decimal aggTarget;
        decimal aggActual;
        decimal aggAchievement;

        if (aggregationMethod == KpiAggregationMethod.NumeratorDenominator &&
            active.Any(x => x.Numerator.HasValue && x.Denominator.HasValue))
        {
            var sumNum = active.Sum(x => (x.Numerator ?? 0m) * x.ProratedFactor);
            var sumDen = active.Sum(x => (x.Denominator ?? 0m) * x.ProratedFactor);
            aggTarget = Math.Round(active.Average(x => x.Target), 4);
            aggActual = sumDen == 0m
                ? 0m
                : measurementType == KpiMeasurementType.Percentage
                    ? Math.Round((sumNum / sumDen) * 100m, 4)
                    : Math.Round(sumNum / sumDen, 4);

            aggAchievement = EnterpriseKpiScoringEngine.Evaluate(
                measurementType, polarity, inverseMode, aggTarget, aggActual, thresholds: thresholds).AchievementPercent;
        }
        else if (aggregationMethod == KpiAggregationMethod.Sum ||
                 (aggregationMethod == KpiAggregationMethod.WeightedAverage &&
                  measurementType is KpiMeasurementType.CurrencyEtb or KpiMeasurementType.NumberCount or KpiMeasurementType.QuantityVolume))
        {
            aggTarget = Math.Round(active.Sum(x => x.Target), 4);
            aggActual = Math.Round(active.Sum(x => (x.Actual ?? 0m) * x.ProratedFactor), 4);
            aggAchievement = EnterpriseKpiScoringEngine.Evaluate(
                measurementType, polarity, inverseMode, aggTarget, aggActual, thresholds: thresholds).AchievementPercent;
        }
        else if (aggregationMethod == KpiAggregationMethod.WeightedAverage)
        {
            var totalWeight = active.Sum(x => Math.Max(0.01m, x.WeightPercent) * x.ProratedFactor);
            aggTarget = Math.Round(active.Sum(x => x.Target * Math.Max(0.01m, x.WeightPercent) * x.ProratedFactor) / totalWeight, 4);
            aggActual = Math.Round(active.Sum(x => (x.Actual ?? 0m) * Math.Max(0.01m, x.WeightPercent) * x.ProratedFactor) / totalWeight, 4);

            var weightedAch = active.Sum(x =>
            {
                var sc = EnterpriseKpiScoringEngine.Evaluate(
                    measurementType, polarity, inverseMode, x.Target, x.Actual, x.Numerator, x.Denominator, thresholds: thresholds).AchievementPercent;
                return sc * Math.Max(0.01m, x.WeightPercent) * x.ProratedFactor;
            });
            aggAchievement = Math.Round(weightedAch / totalWeight, 2);
        }
        else
        {
            aggTarget = Math.Round(active.Average(x => x.Target), 4);
            aggActual = Math.Round(active.Average(x => x.Actual ?? 0m), 4);
            aggAchievement = Math.Round(active.Average(x =>
                EnterpriseKpiScoringEngine.Evaluate(
                    measurementType, polarity, inverseMode, x.Target, x.Actual, x.Numerator, x.Denominator, thresholds: thresholds).AchievementPercent), 2);
        }

        var tier = EnterpriseKpiScoringEngine.ClassifyTier(aggAchievement, thresholds);
        return new KpiRollupResult(aggTarget, aggActual, aggAchievement, tier, active.Count, excludedCount);
    }
}
