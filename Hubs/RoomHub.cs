using KlassRoom.Models;
using KlassRoom.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace KlassRoom.Hubs;

[Authorize(Policy = "KlassRoomAccess")]
public sealed class RoomHub(
    IReservationStore reservationStore,
    RoomReservationBroadcaster broadcaster) : Hub
{
    private static readonly HashSet<string> RoomIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "S511", "S510", "S508", "S504", "S501", "S502", "S503"
    };

    public Task<IReadOnlyDictionary<string, RoomReservation>> GetReservations()
    {
        return broadcaster.GetTodayAsync(Context.ConnectionAborted);
    }

    public async Task<IReadOnlyList<RoomReservation>> GetReservationHistory()
    {
        var reservations = await reservationStore.GetReservationHistoryAsync(
            DateTime.Now,
            Context.ConnectionAborted);
        return reservations.Select(RoomReservation.From).ToArray();
    }

    public Task<DailyResetStatus> GetDailyResetStatus()
    {
        var now = DateTimeOffset.Now;
        var resetAt = now.LocalDateTime.Date.AddHours(21);
        if (now.LocalDateTime >= resetAt)
        {
            resetAt = resetAt.AddDays(1);
        }

        return Task.FromResult(new DailyResetStatus(now, new DateTimeOffset(resetAt)));
    }

    public async Task ReserveRoom(RoomReservation reservation)
    {
        var ownerId = Context.UserIdentifier;
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            throw new HubException("Sign in before creating a reservation.");
        }

        var roomId = reservation?.RoomId?.Trim() ?? string.Empty;
        if (reservation is null
            || !RoomIds.Contains(roomId)
            || string.IsNullOrWhiteSpace(reservation.Section)
            || reservation.Section.Length > 50
            || string.IsNullOrWhiteSpace(reservation.Professor)
            || reservation.Professor.Length > 100
            || string.IsNullOrWhiteSpace(reservation.Subject)
            || reservation.Subject.Length > 150
            || !TimeSpan.TryParseExact(reservation.StartTime, "hh\\:mm", null, out var startTime)
            || !TimeSpan.TryParseExact(reservation.EndTime, "hh\\:mm", null, out var endTime))
        {
            throw new HubException("Enter valid reservation details.");
        }

        var now = DateTime.Now;
        var currentTime = now.TimeOfDay;
        var openingTime = TimeSpan.FromHours(5) + TimeSpan.FromMinutes(1);
        var closingTime = TimeSpan.FromHours(21);
        if (currentTime < openingTime || currentTime >= closingTime + TimeSpan.FromMinutes(1))
        {
            throw new HubException("Reservations are unavailable from 9:01 PM until 5:00 AM.");
        }

        if (startTime < openingTime || endTime > closingTime)
        {
            throw new HubException("Reservations are only allowed between 5:01 AM and 9:00 PM.");
        }

        if (endTime <= startTime)
        {
            throw new HubException("End Time must be later than Start Time.");
        }

        if (startTime <= currentTime)
        {
            throw new HubException("Choose a start time in the future.");
        }

        var result = await reservationStore.CreateReservationAsync(
            new CreateReservationRequest
            {
                RoomCode = roomId.ToUpperInvariant(),
                ProgramAndSection = reservation.Section.Trim(),
                Professor = reservation.Professor.Trim(),
                Subject = reservation.Subject.Trim(),
                ReservationDate = DateOnly.FromDateTime(now),
                StartTime = startTime,
                EndTime = endTime
            },
            now,
            ownerId,
            Context.ConnectionAborted);

        if (result.Status != ReservationCreateStatus.Created)
        {
            throw new HubException(result.Status switch
            {
                ReservationCreateStatus.RoomNotFound => "That room is not available in the room list.",
                ReservationCreateStatus.RoomAlreadyReserved => "This room is already reserved.",
                _ => "The reservation could not be created."
            });
        }

        await broadcaster.BroadcastTodayAsync(Context.ConnectionAborted);
    }

    public async Task CancelRoom(string roomId)
    {
        var ownerId = Context.UserIdentifier;
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            throw new HubException("Sign in before cancelling a reservation.");
        }

        if (string.IsNullOrWhiteSpace(roomId))
        {
            throw new HubException("A room ID is required.");
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        var reservation = (await reservationStore.GetActiveReservationsAsync(
                DateTime.Now,
                Context.ConnectionAborted))
            .SingleOrDefault(item =>
                item.ReservationDate == today
                && string.Equals(item.RoomCode, roomId.Trim(), StringComparison.OrdinalIgnoreCase));

        if (reservation is null)
        {
            throw new HubException("This reservation no longer exists.");
        }

        var cancellationStatus = await reservationStore.CancelReservationAsync(
            reservation.Id,
            ownerId,
            Context.ConnectionAborted);
        if (cancellationStatus == ReservationCancellationStatus.NotOwner)
        {
            throw new HubException("Only the account that created this reservation can cancel it.");
        }

        if (cancellationStatus == ReservationCancellationStatus.NotFound)
        {
            throw new HubException("This reservation no longer exists.");
        }

        await broadcaster.BroadcastTodayAsync(Context.ConnectionAborted);
    }
}
