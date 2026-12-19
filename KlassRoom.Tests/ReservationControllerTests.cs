using NUnit.Framework;
using KlassRoom.Controllers;
using KlassRoom.Models;
using KlassRoom.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace KlassRoom.Tests;

[TestFixture]
public class ReservationControllerTests
{
    private FakeReservationStore _store = null!;
    private ReservationsController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _store = new FakeReservationStore();
        _controller = new ReservationsController(_store);
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, "account-1")],
                    "test"))
            }
        };
    }

    [Test]
    public async Task CreateReservation_EndTimeEarlierThanStartTime_ReturnsBadRequest()
    {
        var request = CreateValidRequest();

        request.StartTime = new TimeSpan(10, 0, 0);
        request.EndTime = new TimeSpan(9, 0, 0);

        var result = await _controller.CreateReservation(
            request, CancellationToken.None);

        Assert.That(
            result.Result,
            Is.InstanceOf<BadRequestObjectResult>());

        Assert.That(_store.CreateCalls, Is.EqualTo(0));
    }

    [Test]
    public async Task CreateReservation_BeforeOpeningTime_ReturnsBadRequest()
    {
        var request = CreateValidRequest();

        request.StartTime = new TimeSpan(5, 0, 0);
        request.EndTime = new TimeSpan(6, 0, 0);

        var result = await _controller.CreateReservation(
            request, CancellationToken.None);

        Assert.That(
            result.Result,
            Is.InstanceOf<BadRequestObjectResult>());

        Assert.That(_store.CreateCalls, Is.EqualTo(0));
    }

    [Test]
    public async Task CreateReservation_AfterClosingTime_ReturnsBadRequest()
    {
        var request = CreateValidRequest();

        request.StartTime = new TimeSpan(20, 0, 0);
        request.EndTime = new TimeSpan(21, 1, 0);

        var result = await _controller.CreateReservation(
            request, CancellationToken.None);

        Assert.That(
            result.Result,
            Is.InstanceOf<BadRequestObjectResult>());

        Assert.That(_store.CreateCalls, Is.EqualTo(0));
    }

    [Test]
    public async Task CreateReservation_InvalidDate_ReturnsBadRequest()
    {
        var request = CreateValidRequest();

        request.ReservationDate = DateOnly.MinValue;

        var result = await _controller.CreateReservation(
            request, CancellationToken.None);

        Assert.That(
            result.Result,
            Is.InstanceOf<BadRequestObjectResult>());

        Assert.That(_store.CreateCalls, Is.EqualTo(0));
    }

    private static CreateReservationRequest CreateValidRequest()
    {
        return new CreateReservationRequest
        {
            RoomCode = "S501",
            ReservationDate = DateOnly.FromDateTime(DateTime.Now),
            ProgramAndSection = "BSCS 2-3",
            Professor = "Juan Dela Cruz",
            Subject = "COMP019",
            StartTime = new TimeSpan(10, 0, 0),
            EndTime = new TimeSpan(11, 0, 0)
        };
    }
    private class FakeReservationStore : IReservationStore
    {
        public int CreateCalls { get; private set; }

        public Task InitializeAsync(CancellationToken ct)
            => Task.CompletedTask;

        public Task<IReadOnlyList<ReservationResponse>>
            GetActiveReservationsAsync(DateTime now, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<ReservationResponse>>(
                Array.Empty<ReservationResponse>());

        public Task<IReadOnlyList<ReservationResponse>>
            GetReservationHistoryAsync(DateTime now, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<ReservationResponse>>(
                Array.Empty<ReservationResponse>());

        public Task<ReservationCreateResult> CreateReservationAsync(
            CreateReservationRequest request,
            DateTime now,
            string ownerId,
            CancellationToken ct)
        {
            CreateCalls++;

            return Task.FromResult(
                new ReservationCreateResult(
                    ReservationCreateStatus.Created, null));
        }

        public Task<ReservationCancellationStatus> CancelReservationAsync(
            Guid id,
            string ownerId,
            CancellationToken ct)
            => Task.FromResult(ReservationCancellationStatus.NotFound);

        public Task<int> ExpireReservationsAsync(DateTime now, CancellationToken ct)
            => Task.FromResult(0);

        public Task<int> ResetDailyReservationsAsync(CancellationToken ct)
            => Task.FromResult(0);
    }
}
