using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KlassRoom.Controllers
{
    public class AccountController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;

        public AccountController(IConfiguration configuration, IWebHostEnvironment environment)
        {
            _configuration = configuration;
            _environment = environment;
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login(string? mode = null)
        {
            ViewData["AuthMode"] = string.Equals(mode, "signup", StringComparison.OrdinalIgnoreCase)
                ? "signup"
                : "signin";

            var error = Request.Query["error"].ToString();
            ViewData["AuthError"] = error == "microsoft"
                ? "Microsoft sign-in could not be completed. Please try again."
                : IsMicrosoftSignInRequired() && !IsMicrosoftConfigured()
                    ? "Microsoft sign-in is not configured yet. Ask the app administrator to finish the setup."
                    : null;

            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MicrosoftAuth(string? mode)
        {
            if (!IsMicrosoftConfigured())
            {
                if (!IsMicrosoftSignInRequired())
                {
                    return RedirectToAction("Index", "Home");
                }

                ViewData["AuthMode"] = string.Equals(mode, "signup", StringComparison.OrdinalIgnoreCase)
                    ? "signup"
                    : "signin";
                ViewData["AuthError"] =
                    "Microsoft sign-in is not configured yet. Ask the app administrator to finish the setup.";
                return View("Login");
            }

            return Challenge(
                new AuthenticationProperties
                {
                    RedirectUri = Url.Action("Index", "Home") ?? "/"
                },
                "Microsoft");
        }

        [Authorize(Policy = "KlassRoomAccess")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SignOutAccount()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login), "Account");
        }

        private bool IsMicrosoftConfigured()
        {
            return !string.IsNullOrWhiteSpace(_configuration["Authentication:Microsoft:ClientId"])
                && !string.IsNullOrWhiteSpace(_configuration["Authentication:Microsoft:ClientSecret"]);
        }

        private bool IsMicrosoftSignInRequired()
        {
            return _configuration.GetValue<bool?>("Authentication:RequireMicrosoftSignIn")
                ?? !_environment.IsDevelopment();
        }
    }
}
