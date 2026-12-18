using System.Net.Http.Json;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace KlassRoom.Services;

public sealed record EmailOtpResult(bool Succeeded, string? Error = null, int RetryAfterSeconds = 0);

public sealed class EmailOtpService : IDisposable
{
    private static readonly Uri BrevoSendUri = new("https://api.brevo.com/v3/smtp/email");
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan SendWindow = TimeSpan.FromHours(1);
    private const int MaxSendsPerWindow = 5;
    private const int MaxVerificationAttempts = 5;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMemoryCache _cache;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailOtpService> _logger;
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly SemaphoreSlim _verifyGate = new(1, 1);
    private readonly byte[] _hashKey = RandomNumberGenerator.GetBytes(32);
    private DateTimeOffset _lastProviderRequestAt = DateTimeOffset.MinValue;

    public EmailOtpService(
        IHttpClientFactory httpClientFactory,
        IMemoryCache cache,
        IConfiguration configuration,
        ILogger<EmailOtpService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<EmailOtpResult> SendAsync(string email, CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var apiKey = _configuration["Brevo:ApiKey"];
        var senderEmail = _configuration["Brevo:SenderEmail"];
        var senderName = _configuration["Brevo:SenderName"] ?? "KlassRoom";
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(senderEmail))
        {
            throw new BrevoConfigurationException(
                "Set Brevo:ApiKey and Brevo:SenderEmail using .NET user-secrets or environment variables.");
        }

        if (!IsValidEmail(senderEmail))
        {
            throw new BrevoConfigurationException("Brevo:SenderEmail must be a valid, verified Brevo sender address.");
        }

        await _sendGate.WaitAsync(cancellationToken);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var rateKey = GetRateKey(normalizedEmail);
            var rate = _cache.Get<SendRateState>(rateKey) ?? new SendRateState(now, 0, DateTimeOffset.MinValue);
            if (now - rate.WindowStartedAt >= SendWindow)
            {
                rate = new SendRateState(now, 0, DateTimeOffset.MinValue);
            }

            var retryAfter = rate.LastSentAt + ResendCooldown - now;
            if (retryAfter > TimeSpan.Zero)
            {
                return new EmailOtpResult(false, "Please wait before requesting another code.", (int)Math.Ceiling(retryAfter.TotalSeconds));
            }

            if (rate.SendCount >= MaxSendsPerWindow)
            {
                retryAfter = rate.WindowStartedAt + SendWindow - now;
                return new EmailOtpResult(false, "You have requested too many codes. Try again later.", (int)Math.Ceiling(retryAfter.TotalSeconds));
            }

            var providerWait = _lastProviderRequestAt.AddSeconds(1) - now;
            if (providerWait > TimeSpan.Zero)
            {
                await Task.Delay(providerWait, cancellationToken);
                now = DateTimeOffset.UtcNow;
            }

            var code = RandomNumberGenerator.GetInt32(0, 10000).ToString("D4");
            var textContent = $"Your KlassRoom verification code is {code}. It expires in 5 minutes. If you did not request it, ignore this email.";
            var payload = new BrevoEmailRequest(
                new BrevoSender(senderName, senderEmail),
                [new BrevoRecipient(normalizedEmail, normalizedEmail.Split('@')[0])],
                "Your KlassRoom verification code",
                $"<div style=\"font-family:Arial,sans-serif;max-width:480px;margin:auto;padding:24px;border:1px solid #e0e0e0;border-radius:8px\"><h2 style=\"color:#800000\">KlassRoom verification</h2><p>Your verification code is:</p><p style=\"font-size:32px;font-weight:bold;letter-spacing:6px;background:#f4f4f4;padding:14px;text-align:center\">{code}</p><p>This code expires in 5 minutes. If you did not request it, ignore this email.</p></div>",
                textContent);

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, BrevoSendUri)
                {
                    Content = JsonContent.Create(payload)
                };
                request.Headers.Add("api-key", apiKey);
                using var response = await _httpClientFactory.CreateClient(nameof(EmailOtpService))
                    .SendAsync(request, cancellationToken);
                _lastProviderRequestAt = DateTimeOffset.UtcNow;
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Brevo rejected an OTP email request with status {StatusCode}.",
                        response.StatusCode);
                    return new EmailOtpResult(false, "Could not send your verification code. Check the Brevo sender configuration and try again.");
                }
            }
            catch (HttpRequestException exception)
            {
                _logger.LogError(exception, "Could not connect to Brevo to send an OTP email.");
                return new EmailOtpResult(false, "Could not send your verification code. Please try again later.");
            }
            catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "The Brevo OTP request timed out.");
                return new EmailOtpResult(false, "Email delivery timed out. Please try again later.");
            }

            _cache.Set(rateKey, new SendRateState(rate.WindowStartedAt, rate.SendCount + 1, now), SendWindow);
            _cache.Set(GetOtpKey(normalizedEmail),
                new OtpState(HashCode(normalizedEmail, code), now.Add(OtpLifetime), MaxVerificationAttempts),
                OtpLifetime);
            return new EmailOtpResult(true);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    public async Task<EmailOtpResult> VerifyAsync(string email, string code, CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        await _verifyGate.WaitAsync(cancellationToken);
        try
        {
            var key = GetOtpKey(normalizedEmail);
            if (!_cache.TryGetValue<OtpState>(key, out var state) || state is null)
            {
                return new EmailOtpResult(false, "That code is invalid or has expired. Request a new one.");
            }

            if (state.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                _cache.Remove(key);
                return new EmailOtpResult(false, "That code is invalid or has expired. Request a new one.");
            }

            var candidateHash = HashCode(normalizedEmail, code);
            if (!CryptographicOperations.FixedTimeEquals(candidateHash, state.CodeHash))
            {
                var remainingAttempts = state.RemainingAttempts - 1;
                if (remainingAttempts <= 0)
                {
                    _cache.Remove(key);
                    return new EmailOtpResult(false, "Too many incorrect attempts. Request a new code.");
                }

                _cache.Set(key, state with { RemainingAttempts = remainingAttempts }, state.ExpiresAt);
                return new EmailOtpResult(false, $"Incorrect code. {remainingAttempts} attempt(s) remaining.");
            }

            _cache.Remove(key);
            return new EmailOtpResult(true);
        }
        finally
        {
            _verifyGate.Release();
        }
    }

    public void Dispose()
    {
        _sendGate.Dispose();
        _verifyGate.Dispose();
        CryptographicOperations.ZeroMemory(_hashKey);
    }

    private byte[] HashCode(string email, string code)
    {
        return HMACSHA256.HashData(_hashKey, Encoding.UTF8.GetBytes($"{email}:{code}"));
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var parsed = new MailAddress(email);
            return string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string GetOtpKey(string email) => $"email-otp:code:{email}";
    private static string GetRateKey(string email) => $"email-otp:rate:{email}";

    private sealed record OtpState(byte[] CodeHash, DateTimeOffset ExpiresAt, int RemainingAttempts);
    private sealed record SendRateState(DateTimeOffset WindowStartedAt, int SendCount, DateTimeOffset LastSentAt);

    private sealed record BrevoEmailRequest(
        BrevoSender Sender,
        IReadOnlyList<BrevoRecipient> To,
        string Subject,
        string HtmlContent,
        string TextContent);

    private sealed record BrevoSender(string Name, string Email);
    private sealed record BrevoRecipient(string Email, string Name);
}

public sealed class BrevoConfigurationException(string message) : Exception(message);
