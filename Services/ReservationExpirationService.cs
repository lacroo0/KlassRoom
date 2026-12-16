using Google;
using Microsoft.Data.SqlClient;

namespace KlassRoom.Services
{
    public sealed class ReservationExpirationService : BackgroundService
    {
        private readonly IReservationStore _reservationStore;
        private readonly ILogger<ReservationExpirationService> _logger;

        public ReservationExpirationService(
            IReservationStore reservationStore,
            ILogger<ReservationExpirationService> logger)
        {
            _reservationStore = reservationStore;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));

            do
            {
                try
                {
                    var deleted = await _reservationStore.DeleteExpiredReservationsAsync(
                        DateTime.Now,
                        stoppingToken);
                    if (deleted > 0)
                    {
                        _logger.LogInformation("Removed {Count} expired room reservation(s).", deleted);
                    }
                }
                catch (GoogleApiException exception)
                {
                    _logger.LogError(exception, "Could not remove expired room reservations.");
                }
                catch (HttpRequestException exception)
                {
                    _logger.LogError(exception, "Could not connect to Google Sheets while removing expired reservations.");
                }
                catch (InvalidDataException exception)
                {
                    _logger.LogError(exception, "The Google Sheets reservation data is invalid.");
                }
                catch (SqlException exception)
                {
                    _logger.LogError(exception, "Could not remove expired room reservations from SQL Server.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
