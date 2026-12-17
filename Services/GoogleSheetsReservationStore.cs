using System.Globalization;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using KlassRoom.Models;

namespace KlassRoom.Services;

public sealed class GoogleSheetsReservationStore : IReservationStore
{
    private const string ReservationsTab = "Reservations";
    private const string RoomsTab = "Rooms";
    private const string ReservationsRange = "'Reservations'!A:J";
    private const string RoomsRange = "'Rooms'!A:C";

    private static readonly string[] ReservationHeaders =
    [
        "Id",
        "RoomCode",
        "ProgramAndSection",
        "Professor",
        "Subject",
        "ReservationDate",
        "StartTime",
        "EndTime",
        "Status",
        "CreatedAt"
    ];

    private static readonly string[] RoomHeaders = ["RoomCode", "Location", "Floor"];

    private static readonly object[][] SeedRooms =
    [
        ["S501", "South Wing, 5th Floor", "5"],
        ["S502", "South Wing, 5th Floor", "5"],
        ["S503", "South Wing, 5th Floor", "5"],
        ["S504", "South Wing, 5th Floor", "5"],
        ["S508", "South Wing, 5th Floor", "5"],
        ["S510", "South Wing, 5th Floor", "5"],
        ["S511", "South Wing, 5th Floor", "5"]
    ];

    private readonly SheetsService _sheetsService;
    private readonly string _spreadsheetId;
    private readonly SemaphoreSlim _operationLock = new(1, 1);
    private readonly HashSet<string> _roomCodes = new(StringComparer.OrdinalIgnoreCase);
    private int _reservationsSheetId;
    private bool _initialized;

    public GoogleSheetsReservationStore(IConfiguration configuration)
    {
        var spreadsheetId = configuration["GoogleSheets:SpreadsheetId"];
        if (string.IsNullOrWhiteSpace(spreadsheetId))
        {
            throw new InvalidOperationException(
                "Set GoogleSheets:SpreadsheetId to the ID of your Google spreadsheet.");
        }

        _spreadsheetId = spreadsheetId.Trim();

        var serviceAccountPath = configuration["GoogleSheets:ServiceAccountJsonPath"];
        if (string.IsNullOrWhiteSpace(serviceAccountPath))
        {
            throw new InvalidOperationException(
                "Set GoogleSheets:ServiceAccountJsonPath to the service-account JSON file. Keep this secret out of source control.");
        }

        if (!File.Exists(serviceAccountPath))
        {
            throw new FileNotFoundException(
                "The configured Google Sheets service-account JSON file was not found.",
                serviceAccountPath);
        }

        var credential = CredentialFactory
            .FromFile<ServiceAccountCredential>(serviceAccountPath)
            .ToGoogleCredential()
            .CreateScoped(SheetsService.Scope.Spreadsheets);

        _sheetsService = new SheetsService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "KlassRoom"
        });
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            if (_initialized)
            {
                return;
            }

            var spreadsheet = await _sheetsService.Spreadsheets
                .Get(_spreadsheetId)
                .ExecuteAsync(cancellationToken);

            var existingTitles = spreadsheet.Sheets?
                .Select(sheet => sheet.Properties?.Title)
                .Where(title => !string.IsNullOrWhiteSpace(title))
                .ToHashSet(StringComparer.Ordinal)
                ?? [];

            var createRequests = new List<Request>();
            if (!existingTitles.Contains(RoomsTab))
            {
                createRequests.Add(new Request
                {
                    AddSheet = new AddSheetRequest
                    {
                        Properties = new SheetProperties { Title = RoomsTab }
                    }
                });
            }

            if (!existingTitles.Contains(ReservationsTab))
            {
                createRequests.Add(new Request
                {
                    AddSheet = new AddSheetRequest
                    {
                        Properties = new SheetProperties { Title = ReservationsTab }
                    }
                });
            }

            if (createRequests.Count > 0)
            {
                await _sheetsService.Spreadsheets
                    .BatchUpdate(new BatchUpdateSpreadsheetRequest { Requests = createRequests }, _spreadsheetId)
                    .ExecuteAsync(cancellationToken);
            }

            spreadsheet = await _sheetsService.Spreadsheets
                .Get(_spreadsheetId)
                .ExecuteAsync(cancellationToken);

            _reservationsSheetId = spreadsheet.Sheets?
                .SingleOrDefault(sheet => sheet.Properties?.Title == ReservationsTab)?
                .Properties?.SheetId
                ?? throw new InvalidOperationException($"The '{ReservationsTab}' sheet tab was not created.");

            await EnsureSheetHeadersAsync(
                $"{RoomsTab}!A1:C",
                RoomHeaders,
                SeedRooms,
                cancellationToken);

            await EnsureSheetHeadersAsync(
                $"{ReservationsTab}!A1:J",
                ReservationHeaders,
                [],
                cancellationToken);

            var roomRows = await ReadValuesAsync($"{RoomsTab}!A2:C", cancellationToken);
            _roomCodes.Clear();
            foreach (var row in roomRows)
            {
                var roomCode = Cell(row, 0).Trim();
                if (!string.IsNullOrEmpty(roomCode))
                {
                    _roomCodes.Add(roomCode);
                }
            }

            if (_roomCodes.Count == 0)
            {
                throw new InvalidDataException($"The '{RoomsTab}' sheet has no room records.");
            }

            _initialized = true;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task<IReadOnlyList<ReservationResponse>> GetActiveReservationsAsync(
        DateTime localNow,
        CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            var rows = await ReadReservationsAsync(cancellationToken);
            var expiredRows = rows
                .Where(row => IsActiveAndExpired(row.Reservation, localNow))
                .ToArray();
            await MarkRowsExpiredAsync(expiredRows, cancellationToken);

            return rows
                .Where(row => row.Reservation.Status == "reserved"
                    && !IsExpired(row.Reservation, localNow))
                .Select(row => row.Reservation)
                .OrderBy(reservation => reservation.ReservationDate)
                .ThenBy(reservation => reservation.StartTime)
                .ToArray();
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task<ReservationCreateResult> CreateReservationAsync(
        CreateReservationRequest request,
        DateTime localNow,
        CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            var roomCode = request.RoomCode.Trim().ToUpperInvariant();
            if (!_roomCodes.Contains(roomCode))
            {
                return new ReservationCreateResult(ReservationCreateStatus.RoomNotFound, null);
            }

            var rows = await ReadReservationsAsync(cancellationToken);
            var expiredRows = rows
                .Where(row => IsActiveAndExpired(row.Reservation, localNow))
                .ToArray();
            await MarkRowsExpiredAsync(expiredRows, cancellationToken);

            if (rows.Any(row =>
                    row.Reservation.Status == "reserved"
                    && !IsExpired(row.Reservation, localNow)
                    && string.Equals(row.Reservation.RoomCode, roomCode, StringComparison.OrdinalIgnoreCase)))
            {
                return new ReservationCreateResult(ReservationCreateStatus.RoomAlreadyReserved, null);
            }

            var reservation = new ReservationResponse(
                Guid.NewGuid(),
                roomCode,
                request.ProgramAndSection.Trim(),
                request.Professor.Trim(),
                request.Subject.Trim(),
                request.ReservationDate,
                request.StartTime,
                request.EndTime,
                "reserved",
                DateTime.UtcNow);

            var values = new ValueRange
            {
                Values =
                [
                    [
                        reservation.Id.ToString("D"),
                        reservation.RoomCode,
                        reservation.ProgramAndSection,
                        reservation.Professor,
                        reservation.Subject,
                        reservation.ReservationDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        reservation.StartTime.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture),
                        reservation.EndTime.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture),
                        reservation.Status,
                        reservation.CreatedAt.ToString("O", CultureInfo.InvariantCulture)
                    ]
                ]
            };

            var appendRequest = _sheetsService.Spreadsheets.Values.Append(
                values,
                _spreadsheetId,
                ReservationsRange);
            appendRequest.ValueInputOption =
                SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.RAW;
            appendRequest.InsertDataOption =
                SpreadsheetsResource.ValuesResource.AppendRequest.InsertDataOptionEnum.INSERTROWS;
            await appendRequest.ExecuteAsync(cancellationToken);

            return new ReservationCreateResult(ReservationCreateStatus.Created, reservation);
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task<bool> DeleteReservationAsync(Guid id, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            var row = (await ReadReservationsAsync(cancellationToken))
                .SingleOrDefault(item => item.Reservation.Id == id);
            if (row is null)
            {
                return false;
            }

            await DeleteRowsAsync([row.SheetRowNumber], cancellationToken);
            return true;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task<int> ExpireReservationsAsync(
        DateTime localNow,
        CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _operationLock.WaitAsync(cancellationToken);
        try
        {
            var expiredRows = (await ReadReservationsAsync(cancellationToken))
                .Where(row => IsActiveAndExpired(row.Reservation, localNow))
                .ToArray();
            await MarkRowsExpiredAsync(expiredRows, cancellationToken);
            return expiredRows.Length;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (!_initialized)
        {
            await InitializeAsync(cancellationToken);
        }
    }

    private async Task EnsureSheetHeadersAsync(
        string range,
        IReadOnlyList<string> headers,
        IReadOnlyList<object[]> seedRows,
        CancellationToken cancellationToken)
    {
        var values = await ReadValuesAsync(range, cancellationToken);
        if (values.Count == 0)
        {
            var rows = new List<IList<object>> { headers.Cast<object>().ToList() };
            rows.AddRange(seedRows.Select(row => (IList<object>)row.ToList()));
            await UpdateValuesAsync(range, rows, cancellationToken);
            return;
        }

        if (headers.Where((header, index) =>
                !string.Equals(Cell(values[0], index), header, StringComparison.OrdinalIgnoreCase)).Any())
        {
            throw new InvalidDataException(
                $"The first row of '{range}' must contain these headers: {string.Join(", ", headers)}.");
        }

        if (values.Count == 1 && seedRows.Count > 0)
        {
            await UpdateValuesAsync(
                range,
                seedRows.Select(row => (IList<object>)row.ToList()).ToList(),
                cancellationToken,
                append: true);
        }
    }

    private async Task<IList<IList<object>>> ReadValuesAsync(
        string range,
        CancellationToken cancellationToken)
    {
        var response = await _sheetsService.Spreadsheets.Values
            .Get(_spreadsheetId, range)
            .ExecuteAsync(cancellationToken);
        return response.Values ?? [];
    }

    private async Task UpdateValuesAsync(
        string range,
        IList<IList<object>> values,
        CancellationToken cancellationToken,
        bool append = false)
    {
        var body = new ValueRange { Values = values };
        if (append)
        {
            var request = _sheetsService.Spreadsheets.Values.Append(body, _spreadsheetId, range);
            request.ValueInputOption =
                SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.RAW;
            request.InsertDataOption =
                SpreadsheetsResource.ValuesResource.AppendRequest.InsertDataOptionEnum.INSERTROWS;
            await request.ExecuteAsync(cancellationToken);
            return;
        }

        var updateRequest = _sheetsService.Spreadsheets.Values.Update(body, _spreadsheetId, range);
        updateRequest.ValueInputOption =
            SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;
        await updateRequest.ExecuteAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<StoredReservation>> ReadReservationsAsync(
        CancellationToken cancellationToken)
    {
        var rows = await ReadValuesAsync("Reservations!A2:J", cancellationToken);
        var reservations = new List<StoredReservation>(rows.Count);

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (row.All(value => string.IsNullOrWhiteSpace(Convert.ToString(value, CultureInfo.InvariantCulture))))
            {
                continue;
            }

            if (!Guid.TryParse(Cell(row, 0), out var id)
                || !DateOnly.TryParseExact(
                    Cell(row, 5),
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var reservationDate)
                || !TimeSpan.TryParse(Cell(row, 6), CultureInfo.InvariantCulture, out var startTime)
                || !TimeSpan.TryParse(Cell(row, 7), CultureInfo.InvariantCulture, out var endTime)
                || !DateTime.TryParse(
                    Cell(row, 9),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var createdAt))
            {
                throw new InvalidDataException(
                    $"Invalid reservation data in '{ReservationsTab}' row {index + 2}. Do not edit reservation rows manually.");
            }

            reservations.Add(new StoredReservation(
                index + 2,
                new ReservationResponse(
                    id,
                    Cell(row, 1),
                    Cell(row, 2),
                    Cell(row, 3),
                    Cell(row, 4),
                    reservationDate,
                    startTime,
                    endTime,
                    Cell(row, 8),
                    createdAt)));
        }

        return reservations;
    }

    private async Task DeleteRowsAsync(
        IEnumerable<int> sheetRowNumbers,
        CancellationToken cancellationToken)
    {
        var requests = sheetRowNumbers
            .Distinct()
            .OrderDescending()
            .Select(rowNumber => new Request
            {
                DeleteDimension = new DeleteDimensionRequest
                {
                    Range = new DimensionRange
                    {
                        SheetId = _reservationsSheetId,
                        Dimension = "ROWS",
                        StartIndex = rowNumber - 1,
                        EndIndex = rowNumber
                    }
                }
            })
            .ToList();

        if (requests.Count == 0)
        {
            return;
        }

        await _sheetsService.Spreadsheets
            .BatchUpdate(new BatchUpdateSpreadsheetRequest { Requests = requests }, _spreadsheetId)
            .ExecuteAsync(cancellationToken);
    }

    private async Task MarkRowsExpiredAsync(
        IEnumerable<StoredReservation> expiredRows,
        CancellationToken cancellationToken)
    {
        foreach (var row in expiredRows)
        {
            await UpdateValuesAsync(
                $"'{ReservationsTab}'!I{row.SheetRowNumber}",
                [[(object)"expired"]],
                cancellationToken);
        }
    }

    private static bool IsActiveAndExpired(ReservationResponse reservation, DateTime localNow)
    {
        return reservation.Status == "reserved" && IsExpired(reservation, localNow);
    }

    private static bool IsExpired(ReservationResponse reservation, DateTime localNow)
    {
        var today = DateOnly.FromDateTime(localNow);
        return reservation.ReservationDate < today
            || (reservation.ReservationDate == today && reservation.EndTime <= localNow.TimeOfDay);
    }

    private static string Cell(IList<object> row, int index)
    {
        return index < row.Count
            ? Convert.ToString(row[index], CultureInfo.InvariantCulture) ?? string.Empty
            : string.Empty;
    }

    private sealed record StoredReservation(int SheetRowNumber, ReservationResponse Reservation);
}
