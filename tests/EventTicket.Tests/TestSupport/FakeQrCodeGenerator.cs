using EventTicket.Application.Common.Interfaces;

namespace EventTicket.Tests.TestSupport;

/// <summary>Stands in for actually rendering a PNG, which the handler tests have no reason to do.</summary>
public sealed class FakeQrCodeGenerator : IQrCodeGenerator
{
    public string ToPngDataUri(string payload) => $"data:image/png;base64,fake-{payload}";
}
