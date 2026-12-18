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

- Windows with the .NET 10 SDK and Visual Studio (ASP.NET Core workload).
- SQL Server LocalDB. It is included with many Visual Studio installations; install the LocalDB component from Visual Studio Installer if it is missing.
- A Brevo account with transactional email enabled, a verified sender, and an API key allowed to send transactional emails.

## Set up and run locally

### 1. Get the project and check prerequisites

Open the solution/project folder in Visual Studio, or open PowerShell and change to the directory containing `KlassRoom.csproj`:

```powershell
Set-Location 'G:\Documents\PROGRAMMING\PROJECTS\ADET PROJECT\KlassRoom'
dotnet --version
sqllocaldb info MSSQLLocalDB
```

The .NET SDK version should be 10.x. If LocalDB is installed but stopped, start it with:

```powershell
sqllocaldb start MSSQLLocalDB
```

### 2. Configure the local database

The Development profile is already configured to use:

```text
Server=(localdb)\mssqllocaldb;Database=KlassRoom;Integrated Security=true;
```

No manual database creation is needed. On first app startup, KlassRoom creates the `KlassRoom` database, its tables, and the seven default rooms. Reservations and history are stored in that LocalDB database. Do not run database-clearing commands unless you intend to delete its reservation data.

### Open the local database in SQL Server Management Studio (SSMS)

1. Start the app once so it creates the database, or start LocalDB with `sqllocaldb start MSSQLLocalDB`.
2. Open SSMS and connect to **Database Engine** with:
   - **Server name:** `(localdb)\\MSSQLLocalDB`
   - **Authentication:** Windows Authentication
3. In Object Explorer, right-click **Databases** and choose **Refresh**. Expand `KlassRoom` → **Tables** to see `dbo.Rooms` and `dbo.Reservations`.
4. To inspect reservation rows, right-click `dbo.Reservations` → **Select Top 1000 Rows**, or open a new query connected to `KlassRoom` and run:

   ```sql
   SELECT * FROM dbo.Reservations ORDER BY CreatedAt DESC;
   ```

If the database does not appear, confirm the app has started successfully and that SSMS is connected to `(localdb)\\MSSQLLocalDB` using Windows Authentication.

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

For SQL Server setup outside Windows LocalDB, see [DATABASE_INTEGRATION.md](./DATABASE_INTEGRATION.md). For more Brevo configuration and OTP limitations, see [BREVO_OTP_SETUP.md](./BREVO_OTP_SETUP.md).

## Configuration and security notes

- Local Brevo settings are stored using .NET user-secrets. For deployment, use the hosting provider’s secret environment settings: `Brevo__ApiKey`, `Brevo__SenderEmail`, and `Brevo__SenderName`.
- Only addresses in the PUP student email domain are accepted. OTP verification confirms access to that mailbox; the app does not check enrollment with PUP.
- OTP state and resend limits are held in application memory. A multi-instance deployment needs shared distributed storage and rate limiting.


