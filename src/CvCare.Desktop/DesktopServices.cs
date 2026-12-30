using CvCare.Application.Ai;
using CvCare.Application.Export;
using CvCare.Application.Ports;

namespace CvCare.Desktop;

public sealed record DesktopServices(IProviders Providers, IPaper Paper, IResumeReader Imports, IAdvertReader Adverts,
    IPictureReader Pictures, string DataPath, ILocalDocuments? Documents = null, IAppUpdates? Updates = null)
{
    public bool Encrypted => Documents is not null;
}
