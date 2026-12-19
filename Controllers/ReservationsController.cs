using KlassRoom.Models;
using KlassRoom.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KlassRoom.Controllers
{
    [ApiController]
    [Authorize(Policy = "KlassRoomAccess")]
    [Route("api/reservations")]
    public class ReservationsController : ControllerBase
    {
        private static readonly TimeSpan OpeningTime = TimeSpan.FromHours(5) + TimeSpan.FromMinutes(1);
        private static readonly TimeSpan ClosingTime = TimeSpan.FromHours(21);

        private readonly IReservationStore _reservationStore;

        public ReservationsController(IReservationStore reservationStore)
        {
            _reservationStore = reservationStore;
        }

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<ReservationResponse>>> GetReservations(
            CancellationToken cancellationToken)
        {
            var reservations = await _reservationStore.GetActiveReservationsAsync(
                DateTime.Now,
                cancellationToken);
            return Ok(reservations);
        }

        [HttpPost]
        public async Task<ActionResult<ReservationResponse>> CreateReservation(
            CreateReservationRequest request,
            CancellationToken cancellationToken)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(ownerId))
            {
                return Unauthorized();
            }

            var now = DateTime.Now;

            if (request.ReservationDate == DateOnly.MinValue
                || request.ReservationDate > DateOnly.FromDateTime(now.AddHours(24)))
            {
                return BadRequest(new { message = "Choose a valid date within the next 24 hours." });
            }

            if (request.StartTime < OpeningTime || request.EndTime > ClosingTime)
            {
                return BadRequest(new { message = "Reservations are only allowed between 5:01 AM and 9:00 PM." });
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

            var result = await _reservationStore.CreateReservationAsync(
                request,
                now,
                ownerId,
                cancellationToken);

            return result.Status switch
            {
                ReservationCreateStatus.RoomNotFound =>
                    NotFound(new { message = "That room is not available in the room list." }),
                ReservationCreateStatus.RoomAlreadyReserved =>
                    Conflict(new { message = "This room is already reserved." }),
                ReservationCreateStatus.Created =>
                    Created("/api/reservations", result.Reservation),
                _ => throw new InvalidOperationException("The reservation store returned an unsupported result.")
            };
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> CancelReservation(Guid id, CancellationToken cancellationToken)
        {
            var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(ownerId))
            {
                return Unauthorized();
            }

            return await _reservationStore.CancelReservationAsync(id, ownerId, cancellationToken) switch
            {
                ReservationCancellationStatus.Cancelled => NoContent(),
                ReservationCancellationStatus.NotOwner => Forbid(),
                ReservationCancellationStatus.NotFound =>
                    NotFound(new { message = "This reservation no longer exists." }),
                _ => throw new InvalidOperationException("The reservation store returned an unsupported cancellation result.")
            };
        }
    }
}
