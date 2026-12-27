namespace CvCare.Application.Ports;

public union ReadResult(SourceText, ReadFailure);
public sealed record SourceText(string Text);
public sealed record ReadFailure(string Message);

public interface IResumeReader
{
    Task<ReadResult> ReadAsync(string path, CancellationToken cancellation);
}

public interface IAdvertReader
{
    Task<ReadResult> FetchAsync(string address, CancellationToken cancellation);
}
