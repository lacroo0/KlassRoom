using KlassRoom.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace KlassRoom.Services;

public sealed class DailyRoomResetService(
    RoomReservationBroadcaster broadcaster,
    IHubContext<RoomHub> hub,
    ILogger<DailyRoomResetService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var resetAt = GetNextResetTime(DateTime.Now);
        var warningSent = false;
        var lastCountdownSecond = -1;

        while (!stoppingToken.IsCancellationRequested)
        {
            var remaining = resetAt - DateTime.Now;
            if (remaining <= TimeSpan.Zero)
            {
                var clearedReservations = await broadcaster.ResetDailyReservationsAsync(stoppingToken);
                var snapshot = await broadcaster.GetTodayAsync(stoppingToken);
                await hub.Clients.All.SendAsync("DailyReset", snapshot, stoppingToken);
                logger.LogInformation(
                    "The daily board reset at {ResetTime}; {ReservationCount} reservation(s) were cleared while history was retained.",
                    resetAt,
                    clearedReservations);
                resetAt = resetAt.AddDays(1);
                warningSent = false;
                lastCountdownSecond = -1;
            }
            else
            {
                if (!warningSent && remaining <= TimeSpan.FromMinutes(1))
                {
                    warningSent = true;
                    logger.LogWarning(
                        "Daily refresh at 9:00 PM. All reservations and room details will be cleared; reservation history will remain.");
                    await hub.Clients.All.SendAsync("DailyResetWarning", cancellationToken: stoppingToken);
                }

                if (remaining <= TimeSpan.FromSeconds(10))
                {
                    var secondsRemaining = (int)Math.Ceiling(remaining.TotalSeconds);
                    if (secondsRemaining != lastCountdownSecond)
                    {
                        lastCountdownSecond = secondsRemaining;
                        logger.LogInformation("Daily room reset in {SecondsRemaining} seconds.", secondsRemaining);
                        await hub.Clients.All.SendAsync("DailyResetCountdown", secondsRemaining, stoppingToken);
                    }
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }
    }

    private static DateTime GetNextResetTime(DateTime now)
    {
        var resetAt = now.Date.AddHours(21);
        return now < resetAt ? resetAt : resetAt.AddDays(1);
    }
}
