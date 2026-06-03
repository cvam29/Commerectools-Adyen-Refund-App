using Refunds.Core.Models;

namespace Refunds.Core.Refunds;

/// <summary>
/// The outcome of validating a refund request: either valid (carrying the authoritative
/// <see cref="RefundCalculation"/>) or invalid (carrying one or more <see cref="RefundError"/>).
/// Validation is atomic — an invalid result computes no amount, so nothing is ever partially
/// refunded (SETUP PROMPT 6A.10).
/// </summary>
public sealed record RefundValidationResult
{
    private RefundValidationResult(bool isValid, RefundCalculation? calculation, IReadOnlyList<RefundError> errors)
    {
        IsValid = isValid;
        Calculation = calculation;
        Errors = errors;
    }

    public bool IsValid { get; }

    /// <summary>The computed refund; non-null only when <see cref="IsValid"/> is true.</summary>
    public RefundCalculation? Calculation { get; }

    public IReadOnlyList<RefundError> Errors { get; }

    public static RefundValidationResult Valid(RefundCalculation calculation) =>
        new(true, calculation, Array.Empty<RefundError>());

    public static RefundValidationResult Invalid(IReadOnlyList<RefundError> errors) =>
        new(false, null, errors);

    public static RefundValidationResult Invalid(RefundError error) =>
        Invalid(new[] { error });

    public bool HasError(RefundErrorCode code) => Errors.Any(e => e.Code == code);
}
