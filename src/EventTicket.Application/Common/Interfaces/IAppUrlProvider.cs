namespace EventTicket.Application.Common.Interfaces;

/// <summary>
/// The one address Application needs to know about outside itself: where the Angular app
/// is served from, for building a link that has to leave the API and land in a browser - a
/// password reset link today, in principle anything else that does the same.
/// </summary>
public interface IAppUrlProvider
{
    /// <summary>No trailing slash.</summary>
    string FrontendBaseUrl { get; }
}
