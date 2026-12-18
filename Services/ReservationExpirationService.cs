using Microsoft.Data.SqlClient;

namespace KlassRoom.Services
{
    public sealed class ReservationExpirationService : BackgroundService
    {
        private readonly IReservationStore _reservationStore;
        private readonly RoomReservationBroadcaster _reservationBroadcaster;
        private readonly ILogger<ReservationExpirationService> _logger;

        public ReservationExpirationService(
            IReservationStore reservationStore,
            RoomReservationBroadcaster reservationBroadcaster,
            ILogger<ReservationExpirationService> logger)
        {
            _reservationStore = reservationStore;
            _reservationBroadcaster = reservationBroadcaster;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

            do
            {
                try
                {
                    var expired = await _reservationStore.ExpireReservationsAsync(
                        DateTime.Now,
                        stoppingToken);
                    if (expired > 0)
                    {
                        _logger.LogInformation("Marked {Count} room reservation(s) as expired.", expired);
                        await _reservationBroadcaster.BroadcastTodayAsync(stoppingToken);
                    }
                }
                catch (SqlException exception)
                {
                    _logger.LogError(exception, "Could not remove expired room reservations from SQL Server.");
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "An error occurred while removing expired room reservations.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
