using CvCare.Application.Ports;

namespace CvCare.Desktop.Tailoring;

/// <summary>Fetching is explicit. A late reply cannot replace an edited description or a different link.</summary>
public sealed partial class TailorPage
{
    private readonly TextEditor _url = new();
    private CancellationTokenSource? _fetch;
    private bool Fetching => _fetch is not null;
    private string? _linkError;
    private string? _retrieved;

    private void JobLink()
    {
        using (Column(id: "vacancy").Gap(7))
        {
            Text("Job vacancy URL").Bold();
            using (Row().Gap(8).ItemsCenter().FillWidth())
            {
                TextField(_url, "https://company.com/jobs/…", label: "Job vacancy URL")
                    .MinHeight(38).Grow().OnChange(UrlChangedCommand);
                if (Fetching)
                {
                    Button("Cancel", CancelFetchCommand);
                }
                else
                {
                    Button("Fetch advert", FetchCommand).Disabled(string.IsNullOrWhiteSpace(_url.Value));
                }
            }

            if (_linkError is not null)
            {
                Banner(NoticeKind.Warning, _linkError);
            }
            else
            {
                Text(Fetching ? "Reading the vacancy…" : "Fetch a public HTTPS page directly from this device.")
                    .Small().Muted().Wrap();
            }
        }
    }

    [Command]
    private void UrlChanged()
    {
        _fetch?.Cancel();
        _linkError = null;
    }

    [Command]
    private void CancelFetch() => _fetch?.Cancel();

    [Command]
    private async void Fetch()
    {
        if (Fetching || _running is not null)
        {
            return;
        }

        using CancellationTokenSource fetch = new();
        _fetch = fetch;
        _linkError = _error = null;
        try
        {
            ReadResult result = await services.Adverts.FetchAsync(_url.Value.Trim(), fetch.Token);
            if (fetch.IsCancellationRequested)
            {
                return;
            }

            switch (result)
            {
                case SourceText source when !string.IsNullOrWhiteSpace(source.Text) && source.Text.Length <= AdvertLimit:
                    _retrieved = source.Text;
                    if (string.IsNullOrWhiteSpace(_advert.Value) || _advert.Value == source.Text)
                    {
                        AcceptAdvert();
                    }

                    break;
                case ReadFailure failure:
                    _linkError = failure.Message;
                    break;
                default:
                    _linkError = "Couldn't extract a usable advert. Paste the job description below.";
                    break;
            }
        }
        catch (OperationCanceledException) when (fetch.IsCancellationRequested)
        {
            // The user cancelled or changed the link.
        }
        finally
        {
            _fetch = null;
        }
    }

    [Command]
    private void AcceptAdvert()
    {
        if (_retrieved is not { } text)
        {
            return;
        }

        _retrieved = null;
        if (_advert.Value != text)
        {
            _advert.Value = text;
            AdvertChanged();
        }

        Focus("description");
        toasts.Show("Advert fetched. Review it before tailoring.", NoticeKind.Success);
    }

    [Command]
    private void KeepAdvert() => _retrieved = null;
}
