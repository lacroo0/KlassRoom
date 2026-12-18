using KlassRoom.Models;
using Microsoft.AspNetCore.SignalR;

namespace KlassRoom.Hubs;

public sealed class RoomHub(IRoomReservationStore store) : Hub
{
    private static readonly HashSet<string> RoomIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "S511", "S510", "S508", "S504", "S501", "S502", "S503"
    };

    public Task<IReadOnlyDictionary<string, RoomReservation>> GetReservations()
    {
        return Task.FromResult(store.GetActive());
    }

    public Task<DailyResetStatus> GetDailyResetStatus()
    {
        var serverNow = DateTimeOffset.Now;
        var resetAt = serverNow.LocalDateTime.Date.AddHours(21);
        if (serverNow.LocalDateTime >= resetAt)
        {
            resetAt = resetAt.AddDays(1);
        }

        return Task.FromResult(new DailyResetStatus(serverNow, new DateTimeOffset(resetAt)));
    }

    public async Task ReserveRoom(RoomReservation reservation)
    {
        var roomId = reservation?.RoomId?.Trim() ?? string.Empty;
        if (reservation is null
            || !RoomIds.Contains(roomId)
            || string.IsNullOrWhiteSpace(reservation.Section)
            || string.IsNullOrWhiteSpace(reservation.Professor)
            || string.IsNullOrWhiteSpace(reservation.Subject)
            || !TimeSpan.TryParseExact(reservation.StartTime, "hh\\:mm", null, out var startTime)
            || !TimeSpan.TryParseExact(reservation.EndTime, "hh\\:mm", null, out var endTime))
        {
            throw new HubException("Enter valid reservation details.");
        }

        var currentTime = DateTimeOffset.Now.TimeOfDay;
        if (currentTime < TimeSpan.FromHours(5) + TimeSpan.FromMinutes(1)
            || currentTime >= TimeSpan.FromHours(21) + TimeSpan.FromMinutes(1))
        {
            throw new HubException("Reservations are unavailable from 9:01 PM until 5:00 AM.");
        }

        if (startTime < TimeSpan.FromHours(5) + TimeSpan.FromMinutes(1)
            || endTime > TimeSpan.FromHours(21))
        {
            throw new HubException("Reservations are only allowed between 5:01 AM and 9:00 PM.");
        }

        if (endTime <= startTime)
        {
            throw new HubException("End Time must be later than Start Time.");
        }

        if (endTime <= currentTime)
        {
            throw new HubException("The reservation end time must be later than the current time.");
        }

        reservation = reservation with
        {
            RoomId = roomId.ToUpperInvariant(),
            ReservedAt = DateTimeOffset.Now
        };

        if (!store.TryReserve(reservation))
        {
            throw new HubException("This room is already reserved.");
        }

        await Clients.All.SendAsync("RoomReservationsUpdated", store.GetActive());
    }

    public async Task CancelRoom(string roomId)
    {
        if (string.IsNullOrWhiteSpace(roomId))
        {
            throw new HubException("A room ID is required.");
        }

        store.TryCancel(roomId);
        await Clients.All.SendAsync("RoomReservationsUpdated", store.GetActive());
    }
}
