# Database Setup

This project supports two database providers: Google Sheets (the default) and Microsoft SQL Server. Select a provider with `Database:Provider`; data is not automatically copied between providers. The separate `KlassRoom (Copy)(MariaDB Version)` copy keeps the MariaDB implementation.

> Google Sheets is suitable for a small school demo, not a production database. It has API quotas and does not provide database transactions. Keep the spreadsheet private and share it only with the app's service account.

## Microsoft SQL Server

SQL Server is not supported as a native Debian installation. You can run Microsoft's SQL Server Linux container on a supported x86-64 Docker host. This repository includes `docker-compose.mssql.yml` to start SQL Server 2022 Developer Edition and persist its data in a named Docker volume.

1. Install Docker Engine and Docker Compose on Debian.
2. Set a strong SA password in the terminal (use a password with uppercase and lowercase letters, a number, and a symbol):

   ```bash
   export MSSQL_SA_PASSWORD='Use-a-strong-local-password!'
   sudo docker-compose -f docker-compose.mssql.yml up -d
   ```

3. Configure the app to use the local SQL Server. Store the connection string in .NET user-secrets rather than `appsettings.json`:

   ```bash
   dotnet user-secrets set "Database:Provider" "SqlServer"
   dotnet user-secrets set "ConnectionStrings:KlassRoom" "Server=localhost,1433;Database=KlassRoom;User Id=sa;Password=Use-a-strong-local-password!;Encrypt=True;TrustServerCertificate=True"
   dotnet run
   ```

   Replace the example password with the same one used in `MSSQL_SA_PASSWORD`. In this workspace, the generated SA password is in the ignored, owner-readable `.env` file and the matching connection string is in .NET user-secrets.

On its first startup, the app creates the `KlassRoom` database, its tables, and the seven default rooms. Reservations are persisted in SQL Server. The unique room constraint prevents two simultaneous reservations for the same room. The container uses the Developer edition, which is for development and testing only.

In VS Code, use the **MS SQL: Connect** command, then connect to `localhost,1433` with **SQL Login**, user `sa`, and the local password in `.env`. Choose database `KlassRoom` after starting the app once, and enable **Trust server certificate** for this local development container. The extension stores saved credentials in VS Code's secret storage.

To stop SQL Server while retaining its data, run `sudo docker-compose -f docker-compose.mssql.yml down`. The named volume remains. To permanently remove the database data, use `sudo docker-compose -f docker-compose.mssql.yml down -v`; this deletes all database contents.

The SQL Server container requires a supported x86-64 host and sufficient memory.

## Google Sheets

The sections below cover Google Sheets setup. Google Sheets remains the default provider unless `Database:Provider` is changed.

## 1. Create and share a spreadsheet

1. Create a Google Cloud project and enable the **Google Sheets API**.
2. Create a service account and download its JSON key. Keep the key private; do not commit it or send it in chat.
3. Create a Google spreadsheet and copy its ID from the URL. It is the text between `/d/` and `/edit`.
4. Share the spreadsheet with the service account's `client_email` as an **Editor**. Do not enable public link access.
5. On first startup, KlassRoom creates `Rooms` and `Reservations` tabs if needed. If the `Rooms` tab is empty, the app inserts the seven rooms used by the map. The app adds the reservation headers to a new `Reservations` tab.

The app manages these columns:

| Tab | Columns |
|---|---|
| `Rooms` | `RoomCode`, `Location`, `Floor` |
| `Reservations` | `Id`, `RoomCode`, `ProgramAndSection`, `Professor`, `Subject`, `ReservationDate`, `StartTime`, `EndTime`, `Status`, `CreatedAt` |

Do not manually change or delete reservation rows while the app is running. Malformed rows make the API return an error rather than silently ignoring them.

## 2. Configure credentials locally

Set the spreadsheet ID and the path to the downloaded service-account JSON file in your environment. Keep the JSON key outside the project folder:

```bash
export GoogleSheets__SpreadsheetId='YOUR_SPREADSHEET_ID'
export GoogleSheets__ServiceAccountJsonPath='/absolute/path/to/service-account.json'
dotnet run
```

In PowerShell:

```powershell
$env:GoogleSheets__SpreadsheetId = "YOUR_SPREADSHEET_ID"
$env:GoogleSheets__ServiceAccountJsonPath = "C:\secure\service-account.json"
dotnet run
```

The app stops during startup with a clear error if the ID, credentials, spreadsheet access, or required sheet structure is invalid. The JSON file path is a secret: do not put the key inside `appsettings.json` or commit it to Git.

## 3. Configure Render

For a Docker-based Render web service, add these environment variables:

- `GoogleSheets__SpreadsheetId`: the spreadsheet ID.
- `GoogleSheets__ServiceAccountJsonPath`: `/etc/secrets/service-account.json`.

In Render's **Environment → Secret Files**, add `service-account.json` and paste the downloaded service-account JSON into it. Never paste the private key into source files or a public repository. Render must be able to make outbound HTTPS requests to Google's API.

This Dockerfile listens on port `8080`; set the Render service's `PORT` environment variable to `8080` so Render's port matches the app.

## 4. Reservation behavior

1. The dashboard reads `GET /api/reservations`; the API loads active reservations from the `Reservations` tab.
2. Submitting the form calls `POST /api/reservations`; a successful reservation is appended to the sheet.
3. The map turns the room gray while the reservation is active. Reloading the site reads the same row back from Sheets.
4. Canceling calls `DELETE /api/reservations/{id}` and marks the row `cancelled`; it is retained for history and no longer blocks the room.
5. Expired reservations are marked `expired` during API reads and by a background cleanup check. They remain in the database or sheet as history but no longer block a room. A reservation is considered expired after its end time on its reservation date.

The dashboard's activity messages are rebuilt from the stored reservation records on initial load, reconnect, and periodic refresh, so they remain after a page refresh without writing duplicate polling messages. The **Logs** tab lists reservations newest first, including expired and cancelled records. Its `Occupied` status is inferred from the scheduled start/end time; the app does not currently record physical room check-ins.

Scheduling rules remain the same: reservations must start in the future, be within the next 24 hours, and be between 5:00 AM and 9:00 PM. Only one active reservation is allowed per room.

## 5. Important limitations

- Google Sheets has request quotas. The dashboard refreshes about every 10 seconds, so this is intended for a small demo.
- Google Sheets is not transactional. The app serializes operations within one running process, but simultaneous writes from multiple app instances or direct spreadsheet edits can still conflict. Run one app instance and do not edit reservation rows manually.
- If Google API access is unavailable, reservation operations fail; the app does not silently switch to in-memory storage.
- The account/profile prototype is not stored in Sheets; only the room list and reservations are.
- Microsoft sign-in is still a prototype. Reservation cancellation is not restricted to an authenticated owner.
