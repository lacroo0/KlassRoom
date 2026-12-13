using Microsoft.AspNetCore.Mvc;

namespace KlassRoom.Controllers
{
    public class AccountController : Controller
    {
        [HttpGet]
        public IActionResult Login(string? mode = null)
        {
            ViewData["AuthMode"] = string.Equals(mode, "signup", StringComparison.OrdinalIgnoreCase)
                ? "signup"
                : "signin";

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MicrosoftAuth(string? mode)
        {
            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SignOutAccount()
        {
            return RedirectToAction(nameof(Login), "Account");
        }
    }
}
