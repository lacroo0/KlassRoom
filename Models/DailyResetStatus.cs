namespace KlassRoom.Models;

public sealed record DailyResetStatus(DateTimeOffset ServerNow, DateTimeOffset ResetAt);
