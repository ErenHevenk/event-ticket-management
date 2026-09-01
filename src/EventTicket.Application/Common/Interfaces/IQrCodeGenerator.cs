namespace EventTicket.Application.Common.Interfaces;

public interface IQrCodeGenerator
{
    /// <summary>Renders the ticket's QR token as a PNG data URI the browser can show directly.</summary>
    string ToPngDataUri(string payload);
}
