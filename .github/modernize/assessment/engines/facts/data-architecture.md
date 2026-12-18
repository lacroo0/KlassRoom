# Data Architecture & Persistence Layer

KlassRoom persists two core entities, rooms and reservations, in Microsoft SQL Server through EF Core. Temporary OTP verification data and browser profile details use separate, non-database storage.

## Database Configuration

| Application Profile | Database Type | Driver | Connection Behavior | Schema Management |
|---|---|---|---|---|
| Development on Windows | SQL Server LocalDB | EF Core SQL Server provider | Uses the local LocalDB instance by default. | `EnsureCreatedAsync` creates a missing database and schema; default rooms are seeded. |
| Development on Debian/Linux | SQL Server 2022 container | EF Core SQL Server provider | App connects to the local container on port 1433; password and connection settings are supplied through local development secrets. | Same startup initialization as other profiles; the Docker volume persists data. |
| Production | SQL Server is the only supported provider | EF Core SQL Server provider | Requires a host-supplied SQL Server connection; no production host is configured in this repository. | The app still uses `EnsureCreatedAsync`; no EF Core migration files are present. |

The current application has no Google Sheets or MariaDB provider. The MariaDB copy is a separate project.

## Data Ownership per Service

KlassRoom is a single application, so the components share one logical SQL Server database rather than owning separate service databases.

| Service / Component | Tables or Data Owned | ORM / Storage | Caching | Notes |
|---|---|---|---|---|
| Reservation application | `Rooms`, `Reservations` | EF Core with SQL Server | None for database records | SQL Server is the source of truth for rooms and reservation history. |
| Email OTP service | Temporary OTP hashes and send-rate state | In-memory cache, not SQL | ASP.NET Core `IMemoryCache` | Data is removed on success or expiration and is lost when the process restarts. |
| Profile page | Name, program, and section | Browser local storage, not SQL | Browser local storage | Profile values are local to the current browser and are not synchronized across devices. |

## Entity Model

`KlassRoomDbContext` owns the EF Core mapping. `Reservation.RoomCode` references `Room.RoomCode`. The application does not currently store a student/user entity or associate a reservation with the email that created it.

<!-- mermaid-checked: every attribute is `<type> <name> [<key>] ["<description>"]` with at most one of PK/FK/UK, no \n in descriptions, no {} in descriptions, every relationship label is double-quoted -->
~~~mermaid
erDiagram
    Room ||--o{ Reservation : "has reservation history"
    Room {
        string RoomCode PK
        string Location
        string Floor
    }
    Reservation {
        uniqueidentifier Id PK
        string RoomCode FK
        string ProgramAndSection
        string Professor
        string Subject
        date ReservationDate
        time StartTime
        time EndTime
        string Status
        datetime2 CreatedAt
    }
~~~

The room table has seven seeded rows. A filtered unique index on `Reservation.RoomCode` applies only while `Status` is `reserved`, preventing multiple active reservations for one room.

## Key Repository Methods

The application uses `IReservationStore` as its persistence abstraction. `SqlServerReservationStore` is the current and only implementation.

| Interface Method | Purpose |
|---|---|
| `InitializeAsync(CancellationToken)` | Creates the database/schema if absent, ensures the unique index, and ensures default rooms exist. |
| `GetActiveReservationsAsync(DateTime, CancellationToken)` | Expires old active rows, then reads currently reserved rows. |
| `GetReservationHistoryAsync(DateTime, CancellationToken)` | Expires old active rows, then reads all reservation rows newest first. |
| `CreateReservationAsync(CreateReservationRequest, DateTime, CancellationToken)` | Checks the room and active-reservation constraint, inserts a `reserved` record, and returns a creation result. |
| `DeleteReservationAsync(Guid, CancellationToken)` | Changes an active row to `cancelled`; it does not physically delete it. |
| `ExpireReservationsAsync(DateTime, CancellationToken)` | Marks rows from previous dates or rows whose end time has passed as `expired`. |
| `ResetDailyReservationsAsync(CancellationToken)` | Marks remaining `reserved` rows as `expired` for the daily board reset. |

There is no separate generic CRUD repository, Dapper layer, or stored-procedure layer.

## Caching Strategy

| Data | Cache / Storage | Lifetime and Purpose |
|---|---|---|
| OTP verification state | ASP.NET Core `IMemoryCache` | OTP expires after five minutes. Send-rate state enforces a 60-second resend cooldown and a five-send-per-hour limit per email. |
| Student profile | Browser `localStorage` | Persists in that browser until sign-out or local browser data is cleared; it is not server-side storage. |
| Rooms and reservations | SQL Server | Durable persistence; these records are not held in an application data cache. |

Because OTP state is in process memory, restarting the app clears active OTPs and rate counters. Multiple app instances would require shared distributed storage and coordinated rate limiting.

## Data Ownership Boundaries

There is one SQL Server database and one application boundary. `SqlServerReservationStore` is the only component that translates reservation operations into EF Core database operations; controllers, hubs, and background services use the `IReservationStore` abstraction. There is no cross-microservice database access or data aggregation.

Brevo is an external email-delivery provider, not a reservation database. KlassRoom creates and verifies OTPs; Brevo only sends the message. The browser's profile data and the in-memory OTP cache are outside SQL Server.

### Data Classification & Sensitivity

| Entity / Data | Sensitive Data | Classification | Controls in Place |
|---|---|---|---|
| `Room` | Room code, location, floor | None identified | No field-level encryption or masking in the application. |
| `Reservation` | Professor name; class/section and schedule details | PII and educational/operational data | Access requires the app's authorization policy when enabled. No field-level encryption or masking is configured by the application. Reservation ownership is not stored, so per-owner access control is unavailable. |
| OTP cache | Student email and a protected OTP hash | PII | Kept in process memory with expiration and attempt/send limits; not persisted in SQL Server. |
| Browser profile | Student name, program, and section | PII / educational data | Stored in browser local storage; not encrypted by application code or protected by server-side per-user authorization. |

Encryption at rest depends on the SQL Server host or volume configuration and is not configured by the application's EF Core model. Protect database credentials and hosting configuration as secrets.
