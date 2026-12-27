using CvCare.Application.Ai;
using CvCare.Application.Ports;

namespace CvCare.Tests.Support;

/// <summary>Providers that all answer with the same model.</summary>
internal sealed class OneModel(ILanguageModel model) : IProviders
{
    public IChatAccount? Account => null;
    public IApiKeyStore Keys(Connection connection) => new FakeKeys("fixture");
    public ILanguageModel Connect(Connection connection) => model;
}
