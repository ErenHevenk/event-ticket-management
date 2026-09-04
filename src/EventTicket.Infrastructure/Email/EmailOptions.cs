namespace EventTicket.Infrastructure.Email;

/// <summary>
/// Where <see cref="FileEmailSender"/> writes. Relative to the API's working directory
/// unless an absolute path is given; the default lives under .gitignore, since a `.eml`
/// file is generated output and carries whatever a caller put in the message, which for the
/// forgot-password flow is a live reset link.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string OutputDirectory { get; set; } = "App_Data/emails";
}
