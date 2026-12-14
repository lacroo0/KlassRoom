# Google Sheets Database Setup

This project copy stores the room list and reservations in Google Sheets. The separate `KlassRoom (Copy)(MariaDB Version)` copy keeps the MariaDB implementation. Existing MariaDB reservation rows are not imported automatically; the new spreadsheet starts with the room list and no reservations.

> Google Sheets is suitable for a small school demo, not a production database. It has API quotas and does not provide database transactions. Keep the spreadsheet private and share it only with the app's service account.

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
4. Canceling calls `DELETE /api/reservations/{id}` and removes that row.
5. Expired reservations are removed during API reads and by a background cleanup check. A reservation is considered expired after its end time on its reservation date.

Scheduling rules remain the same: reservations must start in the future, be within the next 24 hours, and be between 5:00 AM and 9:00 PM. Only one active reservation is allowed per room.

## 5. Important limitations

- Google Sheets has request quotas. The dashboard refreshes about every 10 seconds, so this is intended for a small demo.
- Google Sheets is not transactional. The app serializes operations within one running process, but simultaneous writes from multiple app instances or direct spreadsheet edits can still conflict. Run one app instance and do not edit reservation rows manually.
- If Google API access is unavailable, reservation operations fail; the app does not silently switch to in-memory storage.
- The account/profile prototype is not stored in Sheets; only the room list and reservations are.
- Microsoft sign-in is still a prototype. Reservation cancellation is not restricted to an authenticated owner.
