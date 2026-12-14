using System.Data.Common;
using KlassRoom.Data;
using Microsoft.EntityFrameworkCore;

namespace KlassRoom.Services
{
    public sealed class ReservationExpirationService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ReservationExpirationService> _logger;

        public ReservationExpirationService(
            IServiceScopeFactory scopeFactory,
            ILogger<ReservationExpirationService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));

            do
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var dbContext = scope.ServiceProvider.GetRequiredService<KlassRoomDbContext>();
                    var deleted = await ReservationMaintenance.DeleteExpiredAsync(
                        dbContext,
                        DateTime.Now,
                        stoppingToken);
                    if (deleted > 0)
                    {
                        _logger.LogInformation("Removed {Count} expired room reservation(s).", deleted);
                    }
                }
                catch (DbException exception)
                {
                    _logger.LogError(exception, "Could not remove expired room reservations.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
