namespace CvCare.Application.Ai;

public sealed record AccountState(bool Connected, string Message, IReadOnlyList<string> Models);

public interface IChatAccount
{
    Task<AccountState> SignInAsync(bool signOut, CancellationToken cancellation);
}
