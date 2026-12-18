# Database Integration Guide

## Short answer

Yes. The current KlassRoom project uses **Microsoft SQL Server only** for room and reservation data. It does not use Google Sheets. On Windows, the Development settings default to SQL Server LocalDB. On your Debian machine, use the SQL Server Docker container and keep its connection string in .NET User Secrets.

## Explain it to a panelist

> “The browser does not connect directly to the database. It sends a request to the KlassRoom server. The server validates the request, uses EF Core to read or save data in Microsoft SQL Server, and sends the result back to the browser. SignalR updates the room map live.”

Simple picture:

```text
Student
  -> Dashboard in browser
  -> ASP.NET Core app
  -> EF Core and reservation store
  -> Microsoft SQL Server
  <- saved result
  <- SignalR updates connected dashboards
```

## What goes into SQL Server?

| Table | What it represents |
|---|---|
| `Rooms` | The seven rooms available on the dashboard. |
| `Reservations` | Each booking, including its schedule and status. Cancelled and expired rows are kept for history. |

The database does **not** store the OTP or the profile form data:

- OTP verification and resend limits are temporarily kept in the running app's memory.
- The name, program, and section entered on the Profile page are kept in that browser's local storage.

## How the database connection works

1. `Program.cs` reads the configured SQL Server connection string.
2. It registers EF Core with `UseSqlServer` and connects `KlassRoomDbContext` to SQL Server.
3. `KlassRoomDbContext` describes the `Rooms` and `Reservations` tables and their relationship.
4. `SqlServerReservationStore` uses EF Core to query or update those tables.
5. The dashboard's live booking flow sends data to `RoomHub`; the hub calls the reservation store. The browser never sends SQL directly.

The main code to explain is:

| Code | Easy explanation |
|---|---|
| `Program.cs` | Chooses SQL Server and wires up EF Core. |
| `Data/KlassRoomDbContext.cs` | Describes the database tables and the room-reservation relationship. |
| `Services/IReservationStore.cs` | Defines the operations the rest of the app can ask the database layer to perform. |
| `Services/SqlServerReservationStore.cs` | Performs the actual reservation reads and writes using EF Core. |
| `Services/ReservationStoreInitializationService.cs` | Initializes the database when the app starts. |
| `Hubs/RoomHub.cs` | Receives live room requests and asks the store to save or cancel reservations. |

## What happens the first time the app starts?

The initialization service calls `SqlServerReservationStore.InitializeAsync`. That method:

1. Uses EF Core `EnsureCreatedAsync` to create the database and tables if they do not exist.
2. Ensures the seven default rooms are present.
3. Creates a filtered unique index so SQL Server rejects a second active reservation for the same room.

This project currently uses `EnsureCreatedAsync`, **not EF Core migrations**. It creates a new schema, but it does not automatically update an existing database when the model changes. Migrations should be added before treating schema changes as a production upgrade process.

## Run the SQL Server database on Debian

The repository includes `docker-compose.mssql.yml`. It runs SQL Server 2022 Developer Edition in a container, exposes it only on this computer at `localhost:1433`, and saves database files in a Docker volume.

### 1. Set the local SQL Server password

The Compose file needs an `MSSQL_SA_PASSWORD`. You can keep it in the ignored local `.env` file beside the Compose file:

```text
MSSQL_SA_PASSWORD=REPLACE_WITH_A_STRONG_LOCAL_PASSWORD
```

Replace the example with your own strong password. Do not commit `.env` or send the password in chat.

### 2. Start SQL Server

Run from the project directory:

```bash
docker compose -f docker-compose.mssql.yml up -d
docker compose -f docker-compose.mssql.yml ps
```

The container is the database server. It is separate from the KlassRoom web app.

### 3. Point KlassRoom at the container

Run these commands from the directory containing `KlassRoom.csproj`. Use the same password that you gave SQL Server. The password prompt below does not display what you type:

```bash
dotnet user-secrets set "Database:Provider" "SqlServer"
read -rsp "SQL Server SA password: " DB_PASSWORD
printf '\n'
dotnet user-secrets set "ConnectionStrings:KlassRoom" \
  "Server=localhost,1433;Database=KlassRoom;User Id=sa;Password=${DB_PASSWORD};Encrypt=True;TrustServerCertificate=True"
unset DB_PASSWORD
```

User Secrets keeps these development settings outside the project files, so they are not committed with the source. It is not an encrypted production secret vault; protect your computer account and use your hosting provider's secret settings for deployment.

### 4. Start the website

```bash
dotnet run --launch-profile https
```

Open `https://localhost:7165`. The first successful app startup initializes the `KlassRoom` database and its tables. If the app reports a SQL connection error, check that the container is running and that the connection string uses the correct password.

For the VS Code SQL Server extension, connect to `localhost,1433` using SQL Login, user `sa`, and the local password. After the app starts, choose the `KlassRoom` database and trust the local development certificate.

### Windows development

The checked-in Development settings use `(localdb)\MSSQLLocalDB`, which is available on Windows with SQL Server LocalDB installed. **LocalDB is not available on Debian.** On Debian, use the Docker steps above so the local SQL Server connection overrides the Windows default.

## What happens to reservation data?

- A new booking is saved with status `reserved`.
- A cancellation changes its status to `cancelled`; the row is not deleted.
- When a reservation ends, a background service changes its status to `expired`.
- At 9:00 p.m., the daily reset marks any remaining active reservations as expired. History rows remain in SQL Server.
- The History page labels a reservation as `Occupied` based on its scheduled time. The app does not record physical room check-ins.

The database enforces one active reservation per room. The application also checks availability before saving, and SQL Server's unique index protects against two near-simultaneous booking attempts.

## Keep the database data

Stopping the container does not delete the database:

```bash
docker compose -f docker-compose.mssql.yml down
```

The named Docker volume keeps the data for the next start. **Do not add `-v`** unless you intentionally want to permanently delete the database volume and all reservation history.

## Common panel questions

**Are we using Microsoft SQL Server?**
Yes. The application registers EF Core with SQL Server, and `SqlServerReservationStore` reads and writes the room and reservation data.

**Does the web browser connect to SQL Server?**
No. The browser talks to the KlassRoom app. The app talks to SQL Server.

**What does EF Core do?**
It maps the app's C# database context and entities to SQL Server tables and turns the store's queries into database operations.

**How do we prevent duplicate active bookings?**
The store checks whether a room is already reserved. A unique filtered index in SQL Server is the final safeguard if two requests arrive at nearly the same time.

**Do cancelled or expired reservations disappear?**
No. Their status changes, but their rows stay in SQL Server so the History page can show them.

**Are database migrations being used?**
Not yet. The app currently uses `EnsureCreatedAsync` during initialization.

**What is stored somewhere else?**
Brevo sends OTP email, but OTP state is held temporarily in app memory. Profile details are stored in the browser's local storage. Neither is stored in the reservation tables.

For the end-to-end explanation of login, booking, cancellation, and history, see [the workflow guide](./.github/modernize/assessment/engines/facts/business-workflows.md).
