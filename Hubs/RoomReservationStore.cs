using System.Collections.Concurrent;
using KlassRoom.Models;

namespace KlassRoom.Hubs;

public interface IRoomReservationStore
{
    IReadOnlyDictionary<string, RoomReservation> GetActive();
    bool TryReserve(RoomReservation reservation);
    bool TryCancel(string roomId);
    void ClearAll();
}

public sealed class RoomReservationStore : IRoomReservationStore
{
    private readonly ConcurrentDictionary<string, RoomReservation> reservations = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, RoomReservation> GetActive()
    {
        RemoveExpired();
        return reservations.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    }

    public bool TryReserve(RoomReservation reservation)
    {
        RemoveExpired();
        return reservations.TryAdd(reservation.RoomId, reservation);
    }

    public bool TryCancel(string roomId)
    {
        return reservations.TryRemove(roomId, out _);
    }

    public void ClearAll()
    {
        reservations.Clear();
    }

    private void RemoveExpired()
    {
        var currentTime = DateTimeOffset.Now.TimeOfDay;

        foreach (var pair in reservations)
        {
            if (TimeSpan.TryParse(pair.Value.EndTime, out var endTime) && currentTime >= endTime)
            {
                reservations.TryRemove(pair.Key, out _);
            }
        }
    }
}
