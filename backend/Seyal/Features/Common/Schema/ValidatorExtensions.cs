using FluentValidation;

namespace Seyal.Features.Common.Schema;

public static class ValidatorExtensions
{
    /// <summary>
    /// Enforces batch limits by reading the [BatchLimits] attribute from the request model.
    /// Defaults to 500 if the attribute is missing.
    /// </summary>
    public static IRuleBuilderOptions<T, List<TElement>> MaxBatchSize<T, TElement>(
        this IRuleBuilder<T, List<TElement>> ruleBuilder)
    {
        var limit = typeof(T).GetCustomAttribute<BatchLimitsAttribute>()?.MaxItems ?? 500;

        return ruleBuilder.Must(list => list.Count <= limit)
                          .WithMessage($"Maximum batch size is {limit}.");
    }
}