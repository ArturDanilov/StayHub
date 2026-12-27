namespace StayHub.Business.Managers;

internal static class BusinessDate
{
    private static readonly TimeZoneInfo BusinessTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public static DateOnly GetToday(TimeProvider timeProvider)
    {
        var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), BusinessTimeZone);
        return DateOnly.FromDateTime(localNow.DateTime);
    }
}
