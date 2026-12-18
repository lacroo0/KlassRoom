namespace KlassRoom.Models
{
    public sealed record ReservationResponse(
        Guid Id,
        string RoomCode,
        string ProgramAndSection,
        string Professor,
        string Subject,
        DateOnly ReservationDate,
        TimeSpan StartTime,
        TimeSpan EndTime,
        string Status,
        DateTime CreatedAt);
}
