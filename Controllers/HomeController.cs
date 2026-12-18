using KlassRoom.Models;
using KlassRoom.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace KlassRoom.Controllers
{
    public class HomeController : Controller
    {
        private readonly IReservationStore _reservationStore;

        public HomeController(IReservationStore reservationStore)
        {
            _reservationStore = reservationStore;
        }

        [Authorize(Policy = "KlassRoomAccess")]
        public IActionResult Index()
        {
            return View();
        }

        [Authorize(Policy = "KlassRoomAccess")]
        public IActionResult Profile()
        {
            return View();
        }

        [Authorize(Policy = "KlassRoomAccess")]
        public async Task<IActionResult> Logs(CancellationToken cancellationToken)
        {
            var reservations = await _reservationStore.GetReservationHistoryAsync(
                DateTime.Now,
                cancellationToken);
            var history = reservations
                .Select(reservation => ReservationHistoryItem.From(reservation, DateTime.Now))
                .ToArray();

            return View(history);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
