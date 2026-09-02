namespace EventTicket.Application.Features.Tickets.Dtos;

/// <summary>A ready-to-serve file: the CSV bytes and the name the browser should save it under.</summary>
public sealed record AttendeeExportDto(string FileName, byte[] Content);
