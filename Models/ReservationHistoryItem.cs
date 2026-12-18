namespace KlassRoom.Models;

public sealed record ReservationHistoryItem(
    ReservationResponse Reservation,
    DateTime ReservedAtLocal,
    string ActivityStatus,
    string StatusClass)
{
    public static ReservationHistoryItem From(ReservationResponse reservation, DateTime localNow)
    {
        var startsAt = reservation.ReservationDate.ToDateTime(TimeOnly.MinValue)
            .Add(reservation.StartTime);
        var endsAt = reservation.ReservationDate.ToDateTime(TimeOnly.MinValue)
            .Add(reservation.EndTime);

        var (activityStatus, statusClass) = reservation.Status.ToLowerInvariant() switch
        {
            "cancelled" => ("Cancelled", "cancelled"),
            "expired" => ("Expired", "expired"),
            _ when endsAt <= localNow => ("Expired", "expired"),
            _ when startsAt <= localNow => ("Occupied", "occupied"),
            _ => ("Reserved", "reserved")
        };

        var createdAt = reservation.CreatedAt.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(reservation.CreatedAt, DateTimeKind.Utc)
            : reservation.CreatedAt;

        return new ReservationHistoryItem(
            reservation,
            createdAt.ToLocalTime(),
            activityStatus,
            statusClass);
    }
}
