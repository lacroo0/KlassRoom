# Database Setup

KlassRoom stores rooms and reservations in Microsoft SQL Server. The separate `KlassRoom (Copy)(MariaDB Version)` copy retains the MariaDB implementation.

## Local development

The Development configuration uses SQL Server LocalDB. Run the app from Visual Studio on Windows; the app creates the `KlassRoom` database, its tables, and the seven default rooms on first startup.

To use a SQL Server instance instead, configure the connection string through .NET user-secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:KlassRoom" "Server=localhost,1433;Database=KlassRoom;User Id=sa;Password=YourStrongPassword;Encrypt=True;TrustServerCertificate=True"
dotnet run
```

Set `Database:Provider` to `SqlServer` if overriding it in configuration. SQL Server is the only database provider supported by this application.

## SQL Server container

SQL Server is not supported as a native Debian installation. You can run Microsoft's SQL Server Linux container on a supported x86-64 Docker host. This repository includes `docker-compose.mssql.yml` to start SQL Server 2022 Developer Edition and persist its data in a named Docker volume.

1. Install Docker Engine and Docker Compose on Debian.
2. Set a strong SA password in the terminal and start the container:

   ```bash
   export MSSQL_SA_PASSWORD='Use-a-strong-local-password!'
   sudo docker-compose -f docker-compose.mssql.yml up -d
   ```

3. Configure the app with the container connection string, stored in .NET user-secrets rather than `appsettings.json`:

   ```bash
   dotnet user-secrets set "Database:Provider" "SqlServer"
   dotnet user-secrets set "ConnectionStrings:KlassRoom" "Server=localhost,1433;Database=KlassRoom;User Id=sa;Password=YourStrongPassword;Encrypt=True;TrustServerCertificate=True"
   dotnet run
   ```

Replace `YourStrongPassword` with the same password used for `MSSQL_SA_PASSWORD`. In this workspace, the generated SA password is in the ignored, owner-readable `.env` file and the matching connection string is in .NET user-secrets.

On first startup, the app creates the database, tables, and seven default rooms. The unique room constraint prevents two simultaneous reservations for the same room. The container uses the Developer edition, which is for development and testing only.

In VS Code, use the **MS SQL: Connect** command, then connect to `localhost,1433` with **SQL Login**, user `sa`, and the local password in `.env`. Choose database `KlassRoom` after starting the app once, and enable **Trust server certificate** for this local development container. The extension stores saved credentials in VS Code's secret storage.

To stop SQL Server while retaining its data, run `sudo docker-compose -f docker-compose.mssql.yml down`. The named volume remains. To permanently remove the database data, use `sudo docker-compose -f docker-compose.mssql.yml down -v`; this deletes all database contents.

The SQL Server container requires a supported x86-64 host and sufficient memory.

## Reservation behavior

1. The dashboard reads `GET /api/reservations`; the API loads active reservations from SQL Server.
2. Submitting the form calls `POST /api/reservations`; a successful reservation is persisted in SQL Server.
3. The map shows a room as reserved while its reservation is active. Reloading the site reads reservations from SQL Server.
4. Canceling calls `DELETE /api/reservations/{id}` and marks the record `cancelled`; it remains available in history and no longer blocks the room.
5. Expired reservations are marked `expired` during API reads and by a background cleanup check. They remain in SQL Server as history but no longer block a room.

The dashboard's activity messages show reservations created during the current day and are cleared at the 9:00 PM daily reset. The reset marks active reservations `expired` and clears the room board without deleting reservation records. The **History** tab retains reservations, including expired and cancelled records. Its `Occupied` status is inferred from the scheduled start/end time; the app does not currently record physical room check-ins.

Reservations must start in the future, be within the next 24 hours, and be between 5:00 AM and 9:00 PM. Only one active reservation is allowed per room.

## Limitations

- The account/profile prototype is not stored in SQL Server; only the room list and reservations are.
- Microsoft sign-in is still a prototype. Reservation cancellation is not restricted to an authenticated owner.
