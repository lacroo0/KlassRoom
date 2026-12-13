using Microsoft.AspNetCore.Mvc;

namespace KlassRoom.Controllers
{
    public class AccountController : Controller
    {
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MicrosoftAuth(string? mode)
        {
            // Microsoft Entra ID authentication challenge will be wired here next.
            return RedirectToAction(nameof(Login));
        }
    }
}
