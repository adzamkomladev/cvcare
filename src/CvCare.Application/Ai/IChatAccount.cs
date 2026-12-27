namespace CvCare.Application.Ai;

public sealed record AccountState(string Message, IReadOnlyList<string> Models);

public interface IChatAccount
{
    bool HasSavedSession { get; }

    Task<AccountState> SignInAsync(bool signOut, CancellationToken cancellation);
}
