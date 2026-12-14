using KlassRoom.Models;
using Microsoft.EntityFrameworkCore;

namespace KlassRoom.Data
{
    public static class ReservationMaintenance
    {
        public static Task<int> DeleteExpiredAsync(
            KlassRoomDbContext dbContext,
            DateTime localNow,
            CancellationToken cancellationToken,
            int? roomId = null)
        {
            var today = localNow.Date;
            var tomorrow = today.AddDays(1);
            var expiredReservations = dbContext.Reservations.AsQueryable();

            if (roomId.HasValue)
            {
                expiredReservations = expiredReservations.Where(reservation => reservation.RoomId == roomId.Value);
            }

            return expiredReservations
                .Where(reservation =>
                    reservation.ReservationDate < today
                    || (reservation.ReservationDate >= today
                        && reservation.ReservationDate < tomorrow
                        && reservation.EndTime <= localNow.TimeOfDay))
                .ExecuteDeleteAsync(cancellationToken);
        }
    }
}
