using System.Data;
using KlassRoom.Data;
using KlassRoom.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KlassRoom.Controllers
{
    [ApiController]
    [Route("api/reservations")]
    public class ReservationsController : ControllerBase
    {
        private static readonly TimeSpan OpeningTime = TimeSpan.FromHours(5);
        private static readonly TimeSpan ClosingTime = TimeSpan.FromHours(21);

        private readonly KlassRoomDbContext _dbContext;

        public ReservationsController(KlassRoomDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<ReservationResponse>>> GetReservations(
            CancellationToken cancellationToken)
        {
            var now = DateTime.Now;
            var today = now.Date;
            var tomorrow = today.AddDays(1);

            var reservations = await _dbContext.Reservations
                .AsNoTracking()
                .Include(reservation => reservation.Room)
                .Where(reservation =>
                    reservation.ReservationDate >= today
                    && (reservation.ReservationDate >= tomorrow || reservation.EndTime > now.TimeOfDay))
                .OrderBy(reservation => reservation.ReservationDate)
                .ThenBy(reservation => reservation.StartTime)
                .ToListAsync(cancellationToken);

            return Ok(reservations.Select(reservation => ToResponse(reservation, now)).ToList());
        }

        [HttpPost]
        public async Task<ActionResult<ReservationResponse>> CreateReservation(
            CreateReservationRequest request,
            CancellationToken cancellationToken)
        {
            var roomCode = request.RoomCode.Trim().ToUpperInvariant();
            var now = DateTime.Now;

            if (request.ReservationDate == DateOnly.MinValue
                || request.ReservationDate > DateOnly.FromDateTime(now.AddHours(24)))
            {
                return BadRequest(new { message = "Choose a valid date within the next 24 hours." });
            }

            if (request.StartTime < OpeningTime || request.EndTime > ClosingTime)
            {
                return BadRequest(new { message = "Reservations are only allowed between 5:00 AM and 9:00 PM." });
            }

            if (request.EndTime <= request.StartTime)
            {
                return BadRequest(new { message = "End Time must be later than Start Time." });
            }

            var reservationDate = request.ReservationDate.ToDateTime(TimeOnly.MinValue);
            var startAt = reservationDate.Add(request.StartTime);
            if (startAt <= now)
            {
                return BadRequest(new { message = "Choose a start time in the future." });
            }

            if (startAt > now.AddHours(24))
            {
                return BadRequest(new { message = "Reservations can only be made up to 24 hours in advance." });
            }

            await using var transaction = await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

            var room = await _dbContext.Rooms
                .FromSqlInterpolated($"SELECT * FROM Rooms WHERE RoomCode = {roomCode} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken);

            if (room is null)
            {
                return NotFound(new { message = "That room is not available in the room list." });
            }

            await ReservationMaintenance.DeleteExpiredAsync(
                _dbContext,
                now,
                cancellationToken,
                room.Id);

            var roomIsReserved = await _dbContext.Reservations
                .AnyAsync(reservation => reservation.RoomId == room.Id, cancellationToken);

            if (roomIsReserved)
            {
                return Conflict(new { message = "This room is already reserved." });
            }

            var reservation = new ReservationModel
            {
                RoomId = room.Id,
                UserId = null,
                ProgramAndSection = request.ProgramAndSection.Trim(),
                Professor = request.Professor.Trim(),
                Subject = request.Subject.Trim(),
                ReservationDate = reservationDate,
                StartTime = request.StartTime,
                EndTime = request.EndTime,
                Status = "Reserved",
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.Reservations.Add(reservation);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            reservation.Room = room;
            return Created("/api/reservations", ToResponse(reservation, now));
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> CancelReservation(int id, CancellationToken cancellationToken)
        {
            var reservation = await _dbContext.Reservations
                .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

            if (reservation is null)
            {
                return NotFound(new { message = "This reservation no longer exists." });
            }

            _dbContext.Reservations.Remove(reservation);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return NoContent();
        }

        private static ReservationResponse ToResponse(ReservationModel reservation, DateTime now)
        {
            return new ReservationResponse(
                reservation.Id,
                reservation.Room.RoomCode,
                reservation.ProgramAndSection,
                reservation.Professor,
                reservation.Subject,
                DateOnly.FromDateTime(reservation.ReservationDate),
                reservation.StartTime,
                reservation.EndTime,
                "reserved",
                reservation.CreatedAt);
        }
    }
}
