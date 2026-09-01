namespace EventTicket.Application.Common.Exceptions;

/// <summary>The addressed row does not exist. Mapped to 404 by the global handler.</summary>
public sealed class NotFoundException(string entityName, object key)
    : Exception($"{entityName} '{key}' was not found.")
{
    public string EntityName { get; } = entityName;

    public object Key { get; } = key;
}
