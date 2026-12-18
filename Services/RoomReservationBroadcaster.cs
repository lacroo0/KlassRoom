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

        return reservations
            .Where(reservation => reservation.ReservationDate == today)
            .ToDictionary(
                reservation => reservation.RoomCode,
                RoomReservation.From,
                StringComparer.OrdinalIgnoreCase);
    }

    public Task<int> ResetDailyReservationsAsync(CancellationToken cancellationToken)
    {
        return reservationStore.ResetDailyReservationsAsync(cancellationToken);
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
