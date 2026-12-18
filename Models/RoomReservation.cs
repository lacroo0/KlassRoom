using System.Globalization;

namespace KlassRoom.Models;

public sealed record RoomReservation(
    string RoomId,
    string Section,
    string Professor,
    string Subject,
    string StartTime,
    string EndTime,
    DateTimeOffset ReservedAt)
{
    public static RoomReservation From(ReservationResponse reservation)
    {
        var createdAt = DateTime.SpecifyKind(reservation.CreatedAt, DateTimeKind.Utc);
        return new RoomReservation(
            reservation.RoomCode,
            reservation.ProgramAndSection,
            reservation.Professor,
            reservation.Subject,
            reservation.StartTime.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
            reservation.EndTime.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
            new DateTimeOffset(createdAt));
    }
}
