# Architecture Diagram

KlassRoom takes room booking details from a student's browser, checks them in the app, saves valid reservations in SQL Server, and shows the resulting room status to users. The diagrams below show the simple data journey first, then the main application components behind it.

## Application Architecture

<!-- mermaid-checked: no \n, no em-dash/en-dash, no {} in labels, subgraphs are id["label"], arrows are -->|"label"|, all subgraphs closed by end, ids unique -->
~~~mermaid
flowchart TD
    subgraph InputLayer["Student Input"]
        Student["Student"]
        Form["Room, section, subject, professor, times"]
    end
    subgraph AppLayer["KlassRoom Application"]
        BrowserCheck["Browser checks required fields"]
        HubCheck["RoomHub checks room and time rules"]
        Store["Reservation store checks and saves"]
        Broadcaster["RoomReservationBroadcaster refreshes snapshot"]
        RoomInfo["Build current room information"]
        HistoryInfo["Calculate history status"]
        ErrorInfo["Show booking error"]
        HistoryRequest["History page requests records"]
    end
    subgraph DatabaseLayer["Data Storage"]
        SqlDb[("Microsoft SQL Server")]
    end
    subgraph OutputLayer["Information Shown to Users"]
        LiveMap["Dashboard shows room availability"]
        HistoryPage["History shows schedule and status"]
    end

    Student -->|"enters booking details"| Form
    Form -->|"form submission"| BrowserCheck
    BrowserCheck -->|"basic fields look complete"| HubCheck
    BrowserCheck -->|"missing or invalid fields"| ErrorInfo
    HubCheck -->|"invalid room or schedule"| ErrorInfo
    HubCheck -->|"valid booking request"| Store
    Store -->|"check room and save booking"| SqlDb
    SqlDb -->|"saved reservation row"| Store
    Store -->|"refresh current room snapshot"| Broadcaster
    Broadcaster -->|"read active bookings"| Store
    Store -->|"query current reservations"| SqlDb
    SqlDb -->|"current reservation rows"| RoomInfo
    RoomInfo -->|"SignalR room update"| LiveMap
    HistoryRequest -->|"request saved history"| Store
    Store -->|"query saved history"| SqlDb
    SqlDb -->|"reservation history rows"| HistoryInfo
    HistoryInfo -->|"render history records"| HistoryPage
~~~

### How input becomes information

| Stage | What happens | Example |
|---|---|---|
| **Input data** | Student enters details in the booking form. | Room `S511`, section `BSCS 2-3`, subject, professor, start and end times. |
| **Initial checking** | The browser checks that the required fields are filled in. | Missing professor? The browser shows an error instead of sending the booking. |
| **Server processing** | `RoomHub` checks that the room and schedule follow the server-side booking rules. The store checks whether that room is already reserved. | If the room is already booked, the server rejects this request. |
| **Saved data** | EF Core writes a reservation row to SQL Server with a status such as `reserved`. | The row contains the room, class details, schedule, status, and creation time. |
| **Information for the dashboard** | The server converts saved reservation data into the room snapshot and broadcasts it using SignalR. | The dashboard now shows `S511` as reserved for the selected time. |
| **Information for history** | The History page reads saved rows and displays their status. Some labels are derived from the status and schedule. | `Occupied` means the scheduled start time has passed but the end time has not; it does not mean a person was physically detected. |

In short: **data** is the submitted room and class details; **processing** is validation, availability checking, and saving; **information** is the useful room status and reservation history shown back to students.

### What happens when something goes wrong?

- Missing or invalid fields are rejected before a reservation is saved.
- Invalid room or schedule details are rejected by the server.
- If another active reservation already uses that room, the store rejects the new booking. SQL Server's unique filtered index is a final safeguard against two requests arriving at nearly the same time.
- A rejected booking is shown as an error; it is not shown as a successful reservation.

### Technology Stack Summary

| Layer | Technology | Version | Purpose |
|---|---|---|---|
| Browser UI | Razor views, HTML, CSS, JavaScript | Project files | Collect booking input and display room and history information. |
| Web application | ASP.NET Core MVC | .NET 10 | Serves pages and handles application requests. |
| Live updates | SignalR | ASP.NET Core 10 | Sends room updates to connected browsers. |
| Data access | Entity Framework Core SQL Server provider | 10.0.0 | Maps C# entities and database operations to SQL Server. |
| Database | Microsoft SQL Server | SQL Server 2022 Developer container for local Debian use | Stores rooms and reservation history. |
| Email verification | Brevo transactional email API | Brevo API v3 | Delivers OTP messages; the app generates and verifies the code. |
| Temporary verification state | ASP.NET Core `IMemoryCache` | ASP.NET Core 10 | Holds OTP hashes and resend limits in app memory. |

### Data Storage & External Services

Microsoft SQL Server is the source of truth for rooms and reservations. The browser does not connect to SQL Server directly; it communicates with the ASP.NET Core app, which uses EF Core. Brevo is used only to deliver OTP email. OTP state is temporary in-memory data, and the profile form is saved in browser local storage rather than SQL Server.

### Key Architectural Decisions

- The application uses `IReservationStore` so hubs, controllers, and background services request storage operations without issuing SQL themselves.
- The live dashboard booking flow uses SignalR `RoomHub`; the project also has an HTTP reservations controller, but the dashboard form uses the hub.
- Cancelled and expired reservations are kept in SQL Server for history. The `Occupied` label is based on schedule time and is not a physical check-in.

## Component Relationships

This diagram shows which application components call or coordinate with each other. The dashboard's live reservation flow goes through `RoomHub`.

<!-- mermaid-checked: no \n, no em-dash/en-dash, no {} in labels, subgraphs are id["label"], arrows are -->|"label"|, all subgraphs closed by end, ids unique -->
~~~mermaid
flowchart LR
    subgraph cPresentation["Presentation"]
        cBrowser["Dashboard browser"]
        cHome["HomeController and Razor views"]
        cReservations["ReservationsController HTTP API"]
        cHub["RoomHub SignalR"]
        cAccount["AccountController"]
    end
    subgraph cBusiness["Application Services"]
        cStoreContract["IReservationStore"]
        cSqlStore["SqlServerReservationStore"]
        cBroadcaster["RoomReservationBroadcaster"]
        cExpiration["ReservationExpirationService"]
        cDailyReset["DailyRoomResetService"]
        cOtp["EmailOtpService"]
    end
    subgraph cDataLayer["Data Access"]
        cContext["KlassRoomDbContext"]
        cSqlDb[("Microsoft SQL Server")]
    end
    subgraph cCrossCutting["Cross Cutting"]
        cAuth["Authentication and authorization middleware"]
        cSignalR["SignalR connections"]
    end

    cBrowser -->|"loads pages"| cHome
    cBrowser -->|"live booking messages"| cHub
    cBrowser -->|"login and OTP forms"| cAccount
    cHome -->|"reads history"| cStoreContract
    cReservations -->|"handles HTTP requests"| cStoreContract
    cHub -->|"validates and delegates booking"| cStoreContract
    cStoreContract -->|"implemented by"| cSqlStore
    cSqlStore -->|"uses EF Core"| cContext
    cContext -->|"reads and writes"| cSqlDb
    cHub -->|"requests room broadcast"| cBroadcaster
    cBroadcaster -->|"loads current reservations"| cStoreContract
    cBroadcaster -->|"sends room snapshot"| cSignalR
    cExpiration -->|"marks ended bookings"| cStoreContract
    cDailyReset -->|"expires daily bookings"| cStoreContract
    cDailyReset -->|"sends reset notices"| cSignalR
    cAccount -->|"requests and verifies codes"| cOtp
    cAuth -.->|"protects application features"| cHome
    cAuth -.->|"protects reservation requests"| cHub
    cSignalR -->|"updates connected browser"| cBrowser
~~~

### Technology Stack Summary

| Layer | Technology | Version | Purpose |
|---|---|---|---|
| Presentation | ASP.NET Core MVC and Razor | .NET 10 | Routes page requests to controllers and renders views. |
| Live reservation communication | SignalR hub | ASP.NET Core 10 | Handles dashboard booking commands and broadcasts room snapshots. |
| Storage abstraction | `IReservationStore` | Project code | Gives application components a common reservation-storage interface. |
| SQL implementation | `SqlServerReservationStore` | Project code | Reads and writes reservation entities using EF Core. |
| ORM and context | EF Core and `KlassRoomDbContext` | 10.0.0 | Maps room and reservation entities to SQL Server. |
| Background processing | `ReservationExpirationService`, `DailyRoomResetService` | .NET hosted services | Expires reservations and sends daily reset notifications. |
| Email verification | `EmailOtpService` | Project code | Generates, sends, and verifies OTPs using Brevo for email delivery. |

### Component Inventory

| Component | Layer | Type | Responsibility |
|---|---|---|---|
| Dashboard browser | Presentation | Razor, JavaScript, SignalR client | Collects reservation inputs and displays live room status. |
| `HomeController` | Presentation | MVC controller | Serves dashboard, profile, and reservation history pages. |
| `ReservationsController` | Presentation | API controller | Provides an HTTP reservation API; dashboard booking uses SignalR instead. |
| `RoomHub` | Presentation / live communication | SignalR hub | Validates live reserve/cancel requests and coordinates room updates. |
| `AccountController` | Presentation | MVC controller | Handles OTP requests, OTP verification, and authentication cookie creation. |
| `IReservationStore` | Application boundary | Interface | Defines reservation-storage operations used by app components. |
| `SqlServerReservationStore` | Data access | Persistence service | Implements reservation reads, writes, status changes, and initialization. |
| `RoomReservationBroadcaster` | Application services | SignalR coordinator | Builds and broadcasts the current room snapshot. |
| `ReservationExpirationService` | Background processing | Hosted service | Marks ended reservations expired. |
| `DailyRoomResetService` | Background processing | Hosted service | Expires remaining active records at the daily reset and notifies clients. |
| `EmailOtpService` | Application services | Email verification service | Generates and verifies codes, tracks temporary rate limits, and requests email delivery. |
| `KlassRoomDbContext` | Data access | EF Core DbContext | Defines room and reservation entities and their SQL Server mapping. |
| Microsoft SQL Server | Data storage | Relational database | Persistently stores rooms and reservations. |
