# KlassRoom

A room reservation web app developed as Group's 7 final requirement for Application Development and Emerging Technologies.

KlassRoom provides a live room map, room reservations, reservation history, and a daily reset. Students sign in by verifying access to a PUP student email with a one-time passcode (OTP) sent through Brevo.

## Features

- Live room availability and reservation updates using SignalR.
- Create and cancel room reservations; review past reservations in history.
- Verify PUP student email ownership with a server-generated OTP delivered using Brevo.
- At 9:00 p.m. daily, clear active room reservations while preserving reservation history. The dashboard displays a one-minute warning and a final 10-second countdown.
- Store rooms and reservations in Microsoft SQL Server.

## Requirements

- .NET 10 SDK.
- Microsoft SQL Server. Development uses SQL Server LocalDB on Windows; other environments need a configured SQL Server connection string.
- A Brevo account with transactional email enabled, a verified sender, and an API key with permission to send transactional emails.

## Run locally

1. Open the project folder in Visual Studio and run the `https` profile, or use PowerShell in the project directory:

   ```powershell
   dotnet run --launch-profile https
   ```

2. Configure Brevo secrets locally (replace the values; never commit secrets):

   ```powershell
   dotnet user-secrets set "Brevo:ApiKey" "YOUR_BREVO_API_KEY"
   dotnet user-secrets set "Brevo:SenderEmail" "YOUR_VERIFIED_SENDER_EMAIL"
   dotnet user-secrets set "Brevo:SenderName" "KlassRoom"
   ```

3. Restart the app, enter a PUP student email on the login screen, and request a verification code. The OTP expires after five minutes. Check your Inbox and Junk folder if it does not arrive.

The Development configuration uses SQL Server LocalDB. For database setup and connection-string configuration, see [DATABASE_INTEGRATION.md](./DATABASE_INTEGRATION.md). For Brevo configuration and OTP limitations, see [BREVO_OTP_SETUP.md](./BREVO_OTP_SETUP.md).

## Configuration and security notes

- Brevo’s API key and sender address belong in .NET user-secrets locally or in the hosting provider’s secret environment settings—not in source code or client-side JavaScript.
- Only addresses in the PUP student email domain are accepted. OTP verification confirms access to that mailbox; the app does not check enrollment with PUP.
- OTP state and resend limits are held in application memory. A multi-instance deployment needs shared distributed storage and rate limiting.
