# KlassRoom

A room reservation web app developed by Group 7 as its final requirement for Application Development and Emerging Technologies.

KlassRoom provides a live room map, room reservations, reservation history, and a daily reset. Students sign in by verifying access to a PUP student email with a one-time passcode (OTP) sent through Brevo.

## Features

- Live room availability and reservation updates using SignalR.
- Create and cancel room reservations; review past reservations in history.
- Verify PUP student email ownership with a server-generated OTP delivered through Brevo.
- At 9:00 p.m. daily, clear active room reservations while preserving reservation history. The dashboard displays a one-minute warning and a final 10-second countdown.
- Store rooms and reservations in Microsoft SQL Server.

## Requirements

- .NET 10 SDK. You can use Visual Studio on Windows or the .NET CLI on Debian/Linux.
- Microsoft SQL Server. Windows development can use SQL Server LocalDB; Debian/Linux development can use the included SQL Server Docker Compose setup.
- A Brevo account with transactional email enabled, a verified sender, and an API key allowed to send transactional emails.

## Set up and run locally

### 1. Get the project and check prerequisites

Open the project folder in Visual Studio or a terminal, then check the .NET SDK version:

```bash
dotnet --version
```

The .NET SDK version should be 10.x.

### 2. Configure the local database

KlassRoom uses Microsoft SQL Server. Windows developers can use the LocalDB development default. On Debian/Linux, use the included SQL Server container instead; LocalDB does not run on Debian. Follow [DATABASE_INTEGRATION.md](./docs/DATABASE_INTEGRATION.md) for platform-specific setup, first-start database creation, and how to inspect the tables.

### 3. Prepare Brevo

In the Brevo account used by the app:

1. Enable **Transactional email**.
2. Add and verify a sender. Use the exact sender address shown as verified in Brevo.
3. Create an API key with permission to send transactional email. Keep it private. If Brevo shows a domain-authentication warning for the sender, follow Brevo’s instructions and use only a domain you own/control; Gmail and PUP domains cannot be authenticated by this project.

### 4. Save Brevo settings securely

Run these commands from the directory containing `KlassRoom.csproj`. The first prompts for the API key without displaying it, and saves it to this project’s .NET user-secrets rather than a tracked file:

```powershell
$secureKey = Read-Host "Brevo API key" -AsSecureString
$apiKey = [System.Net.NetworkCredential]::new("", $secureKey).Password
dotnet user-secrets set "Brevo:ApiKey" $apiKey
dotnet user-secrets set "Brevo:SenderEmail" "YOUR_VERIFIED_SENDER_EMAIL"
dotnet user-secrets set "Brevo:SenderName" "KlassRoom"
Remove-Variable secureKey, apiKey
```

Replace `YOUR_VERIFIED_SENDER_EMAIL` with the exact sender address verified in Brevo. Never paste the API key into source code, `appsettings.json`, or chat, and do not display or share `dotnet user-secrets list` output because it includes secret values.

### 5. Start and test KlassRoom

Restore dependencies and launch the HTTPS Development profile:

```powershell
dotnet restore
dotnet run --launch-profile https
```

Open `https://localhost:7165` if the browser does not open automatically. Enter your own PUP student email and request an OTP. Check Inbox and Junk. The code expires after five minutes. Brevo’s transactional logs show whether it accepted, delivered, or blocked the message. A successful API response means Brevo accepted the send request; it does not guarantee inbox delivery.

To run from Visual Studio instead, select the `https` launch profile and press **F5**. Stop and restart the app after changing user-secrets so it reloads the configuration.

For database setup and a simple panel explanation, see [DATABASE_INTEGRATION.md](./docs/DATABASE_INTEGRATION.md). For a visual explanation of how booking input becomes room status and history, see [the architecture and data-flow diagrams](./docs/architecture-diagram.md). For more Brevo configuration and OTP limitations, see [BREVO_OTP_SETUP.md](./docs/BREVO_OTP_SETUP.md). Microsoft sign-in notes are in [MICROSOFT_AUTHENTICATION.md](./docs/MICROSOFT_AUTHENTICATION.md).

## Configuration and security notes

- Local Brevo settings are stored using .NET user-secrets. For deployment, use the hosting provider’s secret environment settings: `Brevo__ApiKey`, `Brevo__SenderEmail`, and `Brevo__SenderName`.
- Only addresses in the PUP student email domain are accepted. OTP verification confirms access to that mailbox; the app does not check enrollment with PUP.
- OTP state and resend limits are held in application memory. A multi-instance deployment needs shared distributed storage and rate limiting.
