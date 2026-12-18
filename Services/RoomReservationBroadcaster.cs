using KlassRoom.Hubs;
using KlassRoom.Models;
using Microsoft.AspNetCore.SignalR;

namespace KlassRoom.Services;

public sealed class RoomReservationBroadcaster(
    IReservationStore reservationStore,
    IHubContext<RoomHub> hub)
{
    public async Task<IReadOnlyDictionary<string, RoomReservation>> GetTodayAsync(
        CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var reservations = await reservationStore.GetActiveReservationsAsync(
            now,
            cancellationToken);

        var result = new Dictionary<string, RoomReservation>(StringComparer.OrdinalIgnoreCase);

        foreach (var reservation in reservations.Where(r => r.ReservationDate == today))
        {
            var roomReservation = RoomReservation.From(reservation);
            if (!result.ContainsKey(reservation.RoomCode))
            {
                result[reservation.RoomCode] = roomReservation;
            }
        }

        return result;
    }

    public async Task BroadcastTodayAsync(CancellationToken cancellationToken)
    {
        var snapshot = await GetTodayAsync(cancellationToken);
        await hub.Clients.All.SendAsync(
            "RoomReservationsUpdated",
            snapshot,
            cancellationToken);
    }
}
