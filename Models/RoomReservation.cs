namespace KlassRoom.Models;

public sealed record RoomReservation(
    string RoomId,
    string Section,
    string Professor,
    string Subject,
    string StartTime,
    string EndTime,
    DateTimeOffset ReservedAt);
