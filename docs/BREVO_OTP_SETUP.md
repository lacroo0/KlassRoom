# Brevo OTP Email Setup

KlassRoom generates and verifies the four-digit OTP in the ASP.NET Core backend. Brevo only delivers the email. Keep the Brevo API key private; never put it in `appsettings.json`, browser JavaScript, or source control.

## Brevo account setup

1. In Brevo, make sure **Transactional email** is enabled for your account.
2. Add and verify a sender under **Settings → Senders, domains, IPs → Senders**. Use the exact sender address you control and verified in Brevo. If Brevo requires domain authentication, add the DNS records only for a domain you own/control.
3. Create a Brevo API key with permission to send transactional emails. A dedicated key for KlassRoom is preferred. Store the key securely; do not send it in chat or commit it.

## Configure KlassRoom locally

Open PowerShell in the project directory and run these commands, replacing the values locally:

```powershell
dotnet user-secrets set "Brevo:ApiKey" "YOUR_BREVO_API_KEY"
dotnet user-secrets set "Brevo:SenderEmail" "YOUR_VERIFIED_SENDER_EMAIL"
dotnet user-secrets set "Brevo:SenderName" "KlassRoom"
```

Restart KlassRoom, enter your own PUP email on the login screen, and request a code. Check the Brevo transactional email logs and the recipient inbox/Junk folder if delivery does not appear. A successful API response means Brevo accepted the send request; it does not guarantee inbox delivery.

For deployment, set these secrets in the hosting provider's environment configuration instead:

- `Brevo__ApiKey`
- `Brevo__SenderEmail`
- `Brevo__SenderName`

## OTP safeguards and limitations

- Four-digit code generated with a cryptographic random-number generator.
- Five-minute expiry, single use, and at most five verification attempts.
- One resend per email every 60 seconds; at most five sends per email in an hour.
- OTPs and send limits are held in application memory. Restarting the process invalidates active codes and clears send counters. A multi-instance deployment requires shared distributed storage and rate limiting.
- The app validates that the email uses the PUP student domain but does not check enrollment against a PUP directory; successful verification proves mailbox access only.
