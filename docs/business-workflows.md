# Core Business Workflows

KlassRoom helps PUP students check room availability, reserve a room for a class, and review reservation history. Students verify access to a PUP email address before using the reservation features.

## Domain Entities

| Entity | Service / Bounded Context | Description | Key Relationships |
|---|---|---|---|
| Room | Room Reservation | A classroom that students can reserve. | A room can have many reservations over time, but only one active reservation at a time. |
| Reservation | Room Reservation | A booking and its lifecycle, including reserved, cancelled, or expired. | Each reservation is for one room. |
| Student identity | Access and Verification | A PUP email address that has passed OTP verification and is represented by a sign-in cookie. | A signed-in student can use the reservation features. Reservation rows are not currently linked to that student's identity. |
| OTP challenge | Access and Verification | A temporary code proving access to an email inbox. | A challenge is sent to one email address and is removed after successful verification or expiration. It is not stored in SQL Server. |

## Service-to-Domain Mapping

KlassRoom is one ASP.NET Core application, not a set of microservices. These components work together inside that application.

| Service / Component | Domain Context | Owned or Coordinated Data | External Dependencies |
|---|---|---|---|
| `AccountController` | Access and Verification | Accepts email and OTP form submissions; creates the signed-in session after a valid code. | `EmailOtpService` |
| `EmailOtpService` | Access and Verification | Generates and verifies temporary OTP challenges and resend limits. | Brevo sends the email; temporary OTP state is held in app memory. |
| `RoomHub` | Live Room Reservation | Validates live reserve/cancel requests and coordinates room updates. | `IReservationStore`, SignalR |
| `IReservationStore` and `SqlServerReservationStore` | Room Reservation | Read, create, cancel, expire, and retrieve room reservations. SQL Server is the source of truth for reservation history. | EF Core and Microsoft SQL Server |
| `RoomReservationBroadcaster` | Live Room Availability | Builds the current room snapshot and broadcasts changes. | `IReservationStore`, SignalR |
| `ReservationExpirationService` and `DailyRoomResetService` | Reservation Lifecycle | Mark ended reservations expired and run the daily board reset. | `IReservationStore`, SignalR |
| `HomeController` and Razor views | User Experience | Display the dashboard, profile, and reservation history. | Application services and browser storage |

## Primary Workflows

### Workflow 1: Sign in with a PUP email OTP

1. The student enters a PUP email address on the login page.
2. The browser sends the email to `AccountController`.
3. The server checks the PUP email domain. If it is valid, `EmailOtpService` creates a four-digit code.
4. The service sends the code through Brevo. After Brevo accepts the request, the app keeps a protected form of the code temporarily in memory.
5. The student enters the code. The server checks that it matches, has not expired, and has not exceeded the attempt limit.
6. If it is valid, ASP.NET Core creates an authentication cookie and the browser goes to the dashboard. Otherwise, the browser shows an error.

**Easy pseudocode:**

```text
WHEN student submits email:
    IF email is not an allowed PUP email:
        show an email error
    ELSE:
        make a random 4-digit code
        ask Brevo to email the code
        IF Brevo accepts:
            keep a protected copy temporarily
            show the OTP entry screen
        ELSE:
            show a send/configuration error

WHEN student submits OTP:
    IF code is correct and not expired:
        create sign-in cookie
        open dashboard
    ELSE:
        show an error and allow only the remaining attempts
```

Brevo only delivers the email. KlassRoom itself generates and verifies the code. The currently visible login page uses PUP email OTP; Microsoft OpenID Connect code exists, but there is no Microsoft sign-in button on that page.

### Workflow 2: Reserve a room

1. The student selects a room and fills in the section, professor, subject, and times.
2. `dashboard.js` checks basic form values and sends the request to `RoomHub` over SignalR. The dashboard's live reservation flow uses the hub; it does not submit its booking through `ReservationsController`.
3. `RoomHub` checks that the room and times are allowed, that the start time is in the future, and that the reservation is within the allowed booking hours.
4. `RoomHub` calls `IReservationStore`. The current configured implementation is `SqlServerReservationStore`.
5. The store checks that the room exists and has no active reservation. It saves the reservation in SQL Server with status `reserved`.
6. The database's unique filtered index also prevents two simultaneous active reservations for the same room.
7. `RoomReservationBroadcaster` reads the current room snapshot and SignalR sends it to connected browsers. The dashboard updates the room map.

**Easy pseudocode:**

```text
WHEN student clicks Confirm Reservation:
    browser checks the form
    send room and schedule to RoomHub

RoomHub checks room, fields, and time rules
IF invalid:
    send an error back to the browser
ELSE:
    ask SQL reservation store to create booking
    IF room does not exist or is already reserved:
        send an error back
    ELSE:
        save reservation as "reserved"
        broadcast updated room map to everyone
```

### Workflow 3: Cancel a reservation

1. The browser asks `RoomHub` to cancel the selected room.
2. The hub finds that room's active reservation for today.
3. The store changes its status to `cancelled`; it does not delete the row.
4. The hub broadcasts the updated room snapshot so connected dashboards show the room as available.

**Important current limitation:** reservations are not linked to the email of the student who created them, and cancellation does not check reservation ownership.

### Workflow 4: View history and reservation status

1. The student opens the History page.
2. `HomeController` asks the reservation store for saved reservations.
3. The app maps stored statuses and scheduled times into labels such as Reserved, Occupied, Expired, or Cancelled.
4. The Razor view displays the results, newest first.

“Occupied” is inferred from the scheduled time. The app does not record physical check-ins.

### Workflow 5: Start the app and maintain reservation records

1. The app reads configuration and connects to Microsoft SQL Server.
2. `ReservationStoreInitializationService` initializes the store. On first setup, EF Core `EnsureCreatedAsync` creates the database schema and the default rooms. The project currently uses `EnsureCreatedAsync`, not EF Core migrations.
3. `ReservationExpirationService` checks regularly for reservations whose date or end time has passed and marks them `expired`.
4. At 9:00 p.m., `DailyRoomResetService` marks remaining active reservations expired and broadcasts a daily reset.
5. Expired and cancelled rows remain in SQL Server so they can appear in history.

**Easy pseudocode:**

```text
WHEN app starts:
    connect to SQL Server
    create database/tables if missing
    make sure default rooms exist
    start expiration and daily-reset services

REGULARLY:
    mark ended bookings as "expired"
    keep their history
    update the live room map if needed

AT 9:00 PM:
    mark remaining active bookings as "expired"
    keep their history
    tell connected dashboards to reset
```

## Cross-Service Data Flows

There are no internal microservices. Data moves between the browser, components inside the ASP.NET Core app, and two external systems:

- **Email verification:** browser → `AccountController` → `EmailOtpService` → Brevo → student's inbox. The entered code returns to the app for verification.
- **Reservations:** browser → `RoomHub` over SignalR → `IReservationStore` / `SqlServerReservationStore` → SQL Server. The saved result is sent back through SignalR as an updated room snapshot.
- **History:** browser requests the History page → `HomeController` → reservation store → SQL Server → Razor view.

## Business Workflow Sequence

The diagram below follows the live dashboard reservation path.

<!-- mermaid-checked: every participant uses `participant Id as "Label"`, no \n in aliases/messages/notes, every alt/opt/loop closed by end, no `:` inside any alias -->
~~~mermaid
sequenceDiagram
    participant Student as "Student"
    participant Browser as "Dashboard Browser"
    participant Hub as "RoomHub"
    participant Store as "Reservation Store"
    participant SQL as "SQL Server"
    participant Clients as "Connected Dashboards"

    Student->>Browser: Enter room and schedule details
    Browser->>Browser: Check required inputs
    Browser->>Hub: Send ReserveRoom request
    Hub->>Hub: Check room and booking rules
    alt Request is invalid
        Hub-->>Browser: Return validation error
        Browser-->>Student: Show what needs fixing
    else Request is valid
        Hub->>Store: Create reservation
        Store->>SQL: Check room and active reservation
        SQL-->>Store: Return availability result
        alt Room is available
            Store->>SQL: Save reservation as reserved
            SQL-->>Store: Confirm save
            Store-->>Hub: Return created reservation
            Hub->>Clients: Broadcast updated room snapshot
            Clients-->>Browser: Refresh the room map
            Hub-->>Browser: Complete reservation request
            Browser-->>Student: Show the room as reserved
        else Room is missing or already reserved
            Store-->>Hub: Return reservation conflict
            Hub-->>Browser: Return booking error
            Browser-->>Student: Show the room is unavailable
        end
    end
~~~

## Business Rules & Decision Logic

### Sign-in rules

- Only correctly formatted addresses in `iskolarngbayan.pup.edu.ph` or its subdomains can request a code.
- OTP is four digits, expires after five minutes, and is single-use.
- A code can be checked up to five times.
- A student must wait 60 seconds before requesting another code; the app allows at most five sends per email in an hour.
- OTP and resend state live in application memory. A restart clears them, and multiple app instances would need shared storage and shared rate limits.
- Email verification proves access to the mailbox; the app does not query a PUP enrollment directory.

### Reservation rules

- The dashboard supports the seven configured rooms: S501, S502, S503, S504, S508, S510, and S511.
- Reservations are for today. The start must be in the future, the end must be later than the start, and the allowed time is 5:01 a.m. to 9:00 p.m. Booking is unavailable from 9:01 p.m. to 5:00 a.m.
- Only one active `reserved` record is allowed per room. The application checks availability, and SQL Server enforces a unique filtered index as a second safeguard.
- Cancellation changes the status to `cancelled`; expiration changes it to `expired`. Neither operation removes the history row.
- `Occupied` is a time-based display label, not evidence that someone physically entered the room.

### Current implementation notes to explain honestly

- SQL Server is the only reservation provider in the current project.
- The dashboard's live reservation and cancellation requests use SignalR `RoomHub`.
- `ReservationsController` also exposes an HTTP reservation API, but the dashboard's booking form does not use it.
- The reservation data does not currently store the signed-in student's identity, so the app cannot show “my reservations” or enforce owner-only cancellation.
- The profile's name, program, and section are saved in that browser's local storage, not in SQL Server.
- The development configuration permits local access for testing. Production must be configured to require authentication.

## Oral Defense Cheat Sheet

### One-minute explanation

> “KlassRoom lets a student verify a PUP email, reserve one of the available rooms, and see room changes live. The app sends the OTP through Brevo, but the app itself checks the code. For a reservation, the dashboard sends the request to `RoomHub`; the hub validates it and asks the SQL Server store to save it. Then SignalR tells connected dashboards to refresh. We keep cancelled and expired reservations for history. Occupied is only estimated from the schedule, because we do not have a physical check-in feature yet.”

### Common questions

**Where does the reservation data go?**  
Into SQL Server through EF Core and `SqlServerReservationStore`. It stays there after cancellation or expiration so the History page can display it.

**What does Brevo do?**  
Brevo delivers the OTP email. It does not generate or verify the code; KlassRoom does those steps.

**How do all browsers see a new reservation?**  
The server broadcasts an updated room snapshot through SignalR.

**What stops two students from reserving the same room at once?**  
The app checks if a room is already active, and SQL Server has a unique filtered index as a final safeguard.

**Does “Occupied” mean the system detected a person in the room?**  
No. It is calculated from the scheduled start and end times. There is no physical check-in sensor or check-in button.

**Is this Microsoft sign-in?**  
The current visible login uses PUP email OTP through Brevo. Microsoft OpenID Connect code is present, but the current login page does not show a Microsoft sign-in button.

**What should be improved next?**  
Link reservations to student accounts and enforce cancellation ownership, save profiles on the server, add a real check-in flow, add automated tests, and use migrations/shared storage for a production deployment.
