using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KlassRoom.Controllers
{
    public class AccountController : Controller
    {
        private readonly IConfiguration _configuration;

        public AccountController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login(string? error = null, string? mode = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            ViewData["AuthMode"] = string.Equals(mode, "signup", StringComparison.OrdinalIgnoreCase)
                ? "signup"
                : "signin";

            ViewData["AuthError"] = error switch
            {
                "invalid_domain" => "Access denied. Please use your PUP school email (@iskolarngbayan.pup.edu.ph).",
                "not_configured" => "Microsoft Entra ID is not configured yet. Set AzureAd ClientId and TenantId in appsettings.json.",
                "cancelled" => "Microsoft sign-in was cancelled.",
                "auth_failed" => "Could not complete Microsoft sign-in. Please try again.",
                _ => null
            };

            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MicrosoftAuth(string? mode)
        {
            var normalizedMode = string.Equals(mode, "signup", StringComparison.OrdinalIgnoreCase)
                ? "signup"
                : "signin";

            var clientId = _configuration["AzureAd:ClientId"];
            var tenantId = _configuration["AzureAd:TenantId"];

            if (string.IsNullOrWhiteSpace(clientId) ||
                string.Equals(clientId, "YOUR_CLIENT_ID", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(tenantId))
            {
                return RedirectToAction(nameof(Login), new { error = "not_configured", mode = normalizedMode });
            }

            var properties = new AuthenticationProperties
            {
                RedirectUri = Url.Action("Index", "Home")
            };
            properties.Items["auth_mode"] = normalizedMode;

            return Challenge(properties, OpenIdConnectDefaults.AuthenticationScheme);
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SignOutAccount()
        {
            var properties = new AuthenticationProperties
            {
                RedirectUri = Url.Action(nameof(Login), "Account")
            };

            return SignOut(
                properties,
                CookieAuthenticationDefaults.AuthenticationScheme,
                OpenIdConnectDefaults.AuthenticationScheme);
        }
    }
}
