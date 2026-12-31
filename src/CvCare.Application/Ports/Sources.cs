using CvCare.Application.Ai;
using CvCare.Domain.Jobs;

namespace CvCare.Application.Ports;

public union ReadResult(SourceText, ReadFailure);
public sealed record SourceText(string Text)
{
    public string[] Metadata { get; init; } = [];
}
public sealed record ReadFailure(string Message)
{
    public CheckState Reason { get; init; } = CheckState.Unverified;
}

public interface IResumeReader
{
    Task<ReadResult> ReadAsync(string path, CancellationToken cancellation);
}

/// <summary>Opens the picture files the user picked.</summary>
public interface IPictureReader
{
    Task<PictureResult> ReadAsync(string path, CancellationToken cancellation);
}

public interface IAdvertReader
{
    Task<ReadResult> FetchAsync(string address, CancellationToken cancellation);
}
