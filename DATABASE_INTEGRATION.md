# MariaDB Integration (Easy Guide)

This guide explains how the KlassRoom reservation form saves to MariaDB and how the room map stays up to date.

## 1. How the app connects to MariaDB

The project uses:

- **Pomelo.EntityFrameworkCore.MySql** as the EF Core provider that talks to MySQL/MariaDB.
- **KlassRoomDbContext** as the bridge between C# models and database tables.
- **Entity Framework Core migrations** to create and update the database schema.

The database connection is named `KlassRoomConnection` in `appsettings.json`. Its format is:

```text
Server=localhost;Port=3306;Database=klassroom;User=klassroom;Password=YOUR_PASSWORD;CharSet=utf8mb4
```

Replace `YOUR_PASSWORD` with the password for your MariaDB user. For a local project, you can set it in the current terminal instead of putting a real password in a file that might be committed:

```bash
export ConnectionStrings__KlassRoomConnection='Server=localhost;Port=3306;Database=klassroom;User=klassroom;Password=YOUR_PASSWORD;CharSet=utf8mb4'
```

`Program.cs` reads that connection string, configures Pomelo for MariaDB, and registers `KlassRoomDbContext` so controllers and background services can use it.

## 2. Database tables and models

`KlassRoomDbContext` defines these tables:

| Table | What it stores |
|---|---|
| `Rooms` | The room code and location shown on the map |
| `Reservations` | Room, section, professor, subject, date, start/end time, and creation time |
| `Users` | Student profile fields for future account integration |
| `__EFMigrationsHistory` | EF Core's record of migrations already applied |

The migration seeds the seven rooms displayed on the map: `S501`, `S502`, `S503`, `S504`, `S508`, `S510`, and `S511`.

Each reservation has a `RoomId` foreign key. Its `UserId` is currently optional because the Microsoft sign-in page is still a prototype and does not create authenticated database users yet.

## 3. Apply the database migration

Open a terminal in the folder containing `KlassRoom.csproj`. Set the connection string as shown above, then run:

```bash
dotnet restore
dotnet ef database update
```

This applies any pending migrations. It creates or updates the tables and inserts the room records. You normally run this after pulling a change that adds a migration—not every time you start the app.

To confirm the tables in MariaDB:

```sql
USE klassroom;
SHOW TABLES;
SELECT RoomCode, Location FROM Rooms;
SELECT * FROM Reservations;
```

## 4. What happens when someone reserves a room

1. When the dashboard opens, `dashboard.js` calls `GET /api/reservations`.
2. The API reads active reservations from MariaDB. The JavaScript matches each one to its room button.
3. Clicking a green room opens the reservation form. The form collects section, professor, subject, date, start time, and end time.
4. Confirming sends those values to `POST /api/reservations`.
5. The API validates the room and schedule, then saves a row in `Reservations`.
6. The room button changes to gray. Reloading the page calls the API again, so the saved reservation remains visible.
7. The dashboard refreshes reservation status about every 10 seconds.

Reservations must start in the future, be within the next 24 hours, and be between 5:00 AM and 9:00 PM. Only one active reservation is allowed per room at a time, matching the map's green/vacant and gray/reserved states.

The **Cancel Reservation** button calls `DELETE /api/reservations/{id}` and removes that reservation row.

## 5. Automatic expiry

`ReservationExpirationService` checks the database every 10 seconds. When a reservation's end time has passed, it deletes that row. The API stops returning it as soon as the end time has passed, so the room can appear vacant while the background service completes the deletion. The service runs when the app starts, so expired rows are cleaned up after an app restart too.

The app compares reservation dates and times using the server's local time. Keep the app server's time zone set to the same time zone used by the people making reservations (for this project, normally Philippine time).

## 6. Important prototype limitation

The current Microsoft sign-in action is not real authentication. Reservations are not yet owned by verified users, and the API does not restrict who can cancel a reservation. This is suitable for a local/class prototype, but real authentication and reservation ownership checks should be added before exposing the app publicly.
