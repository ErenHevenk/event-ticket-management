using System.Globalization;
using System.Text;
using EventTicket.Domain.Enums;

namespace EventTicket.Application.Features.Tickets.Common;

/// <summary>One line of the export - everything an organizer needs to know about one ticket, win or lose.</summary>
public sealed record AttendeeRow(
    string TicketNumber,
    string Name,
    string Email,
    TicketStatus Status,
    DateTimeOffset RegisteredDate,
    DateTimeOffset? CheckedInDate);

/// <summary>
/// Turns a ticket list into CSV text. No third-party library and no DI registration on
/// purpose - unlike <c>IQrCodeGenerator</c>, which genuinely wraps a NuGet package, this is
/// plain string formatting with nothing to wrap.
/// </summary>
internal static class AttendeeCsvFormatter
{
    private static readonly string[] Header =
        ["Ticket number", "Name", "Email", "Status", "Registered", "Checked in"];

    /// <summary>
    /// RFC 4180 specifies CRLF, and a file a caller downloads must not change shape with
    /// whatever OS the API happens to be running on. <c>AppendLine</c> emits
    /// <see cref="Environment.NewLine"/> instead, which is CRLF on Windows and LF on Linux -
    /// harmless until the same code runs on both, at which point the bytes this endpoint
    /// returns depend on the server. Deliberate; do not swap this back for <c>AppendLine</c>.
    /// </summary>
    private const string LineBreak = "\r\n";

    public static string Write(IEnumerable<AttendeeRow> rows)
    {
        var builder = new StringBuilder();
        builder.Append(string.Join(',', Header)).Append(LineBreak);

        foreach (var row in rows)
        {
            var checkedIn = row.CheckedInDate is { } date ? FormatDate(date) : string.Empty;

            builder.Append(string.Join(
                ',',
                Escape(row.TicketNumber),
                Escape(row.Name),
                Escape(row.Email),
                row.Status.ToString(),
                FormatDate(row.RegisteredDate),
                checkedIn)).Append(LineBreak);
        }

        return builder.ToString();
    }

    private static string FormatDate(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC";

    /// <summary>
    /// RFC 4180: a field that contains a comma, a quote, or a line break is wrapped in quotes,
    /// with every quote inside it doubled. A name is exactly the kind of field that can contain
    /// any of the three - "O'Brien, Jr." is a real name and a CSV-breaking one if left alone.
    /// </summary>
    private static string Escape(string field) =>
        field.IndexOfAny([',', '"', '\r', '\n']) < 0
            ? field
            : $"\"{field.Replace("\"", "\"\"")}\"";
}
