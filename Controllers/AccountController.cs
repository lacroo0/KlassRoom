using System.Net.Mail;
using System.Security.Claims;
using KlassRoom.Services;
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
        private readonly EmailOtpService _emailOtpService;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            IConfiguration configuration,
            IWebHostEnvironment environment,
            EmailOtpService emailOtpService,
            ILogger<AccountController> logger)
        {
            _configuration = configuration;
            _environment = environment;
            _emailOtpService = emailOtpService;
            _logger = logger;
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login(string? mode = null)
        {
            ViewData["AuthMode"] = string.Equals(mode, "signup", StringComparison.OrdinalIgnoreCase)
                ? "signup"
                : "signin";

            ViewData["AuthError"] = null;

            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendOtp(string? email, CancellationToken cancellationToken)
        {
            if (!IsPupEmail(email))
            {
                return BadRequest(new { message = "Enter a valid PUP student email address." });
            }

            try
            {
                var result = await _emailOtpService.SendAsync(email!, cancellationToken);
                if (result.Succeeded)
                {
                    return Ok(new { message = "A verification code was sent to your PUP email." });
                }

                if (result.RetryAfterSeconds > 0)
                {
                    Response.Headers.RetryAfter = result.RetryAfterSeconds.ToString();
                    return StatusCode(StatusCodes.Status429TooManyRequests, new
                    {
                        message = result.Error,
                        retryAfterSeconds = result.RetryAfterSeconds
                    });
                }

                return StatusCode(StatusCodes.Status502BadGateway, new { message = result.Error });
            }
            catch (BrevoConfigurationException exception)
            {
                _logger.LogError("Brevo OTP is unavailable: {ConfigurationError}", exception.Message);
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    message = "Email verification is not configured yet. Ask the app administrator to finish Brevo setup."
                });
            }
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyOtp(
            string? email,
            string? otp,
            CancellationToken cancellationToken)
        {
            if (!IsPupEmail(email) || otp is null || otp.Length != 4 || otp.Any(character => character is < '0' or > '9'))
            {
                return BadRequest(new { message = "Enter a valid PUP email and 4-digit verification code." });
            }

            var result = await _emailOtpService.VerifyAsync(email!, otp, cancellationToken);
            if (!result.Succeeded)
            {
                return BadRequest(new { message = result.Error });
            }

            var normalizedEmail = email!.Trim().ToLowerInvariant();
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, normalizedEmail),
                new Claim(ClaimTypes.Name, normalizedEmail.Split('@')[0]),
                new Claim(ClaimTypes.Email, normalizedEmail)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));

            return Ok(new { redirectUrl = Url.Action("Index", "Home") ?? "/" });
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

        private static bool IsPupEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email) || email.Length > 254) return false;

            try
            {
                var parsed = new MailAddress(email.Trim());
                if (!string.Equals(parsed.Address, email.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
                var domain = parsed.Host;
                return domain.Equals("iskolarngbayan.pup.edu.ph", StringComparison.OrdinalIgnoreCase)
                    || domain.EndsWith(".iskolarngbayan.pup.edu.ph", StringComparison.OrdinalIgnoreCase);
            }
            catch (FormatException)
            {
                return false;
            }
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
