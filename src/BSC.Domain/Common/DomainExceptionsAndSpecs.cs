using BSC.Shared;

namespace BSC.Domain.Common;

public sealed class DomainRuleException(string ruleCode, string message)
    : Exception($"[{ruleCode}] {message}")
{
    public string RuleCode { get; } = ruleCode;
}

public interface ISpecification<in T>
{
    bool IsSatisfiedBy(T candidate);
}
