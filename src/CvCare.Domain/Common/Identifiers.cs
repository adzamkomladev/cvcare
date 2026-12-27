using System.Security.Cryptography;

namespace CvCare.Domain.Common;

/// <summary>An id that is text underneath. One shape for all of them, so storage and JSON need one converter.</summary>
public interface IStringId<TSelf>
    where TSelf : struct, IStringId<TSelf>
{
    string Value { get; }

    static abstract TSelf From(string value);
}

internal static class ShortId
{
    /// <summary>Eight random hex digits: short enough for a model to copy back without a slip.</summary>
    public static string New() => RandomNumberGenerator.GetHexString(8, lowercase: true);
}

/// <summary>Names one thing the candidate has said about themselves.</summary>
public readonly record struct FactId(string Value) : IStringId<FactId>
{
    public static FactId From(string value) => new(value);

    public static FactId New() => new(ShortId.New());

    public override string ToString() => Value;
}

/// <summary>Names one thing a job asks for.</summary>
public readonly record struct RequirementId(string Value) : IStringId<RequirementId>
{
    public static RequirementId From(string value) => new(value);

    public override string ToString() => Value;
}

/// <summary>Names one tracked application.</summary>
public readonly record struct JobApplicationId(string Value) : IStringId<JobApplicationId>
{
    public static JobApplicationId From(string value) => new(value);

    public static JobApplicationId New() => new(ShortId.New());

    public override string ToString() => Value;
}
