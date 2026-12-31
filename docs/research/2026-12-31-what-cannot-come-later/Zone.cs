// What the time zone of a player adds to a game of IL2CPP: zone.sh builds it four times.
static class Zone
{
    static void Main()
    {
        long now = System.DateTime.UtcNow.Ticks;
#if NOW
        now -= System.DateTime.Now.Ticks;
#endif
#if OFFSET
        // Two moments, in summer and in winter.
        foreach (int month in new[] { 7, 12 })
            System.Console.WriteLine(
                System
                    .TimeZoneInfo.Local.GetUtcOffset(
                        new System.DateTime(2026, month, 2, 0, 0, 0, System.DateTimeKind.Utc)
                    )
                    .TotalMinutes
            );
#endif
        System.Console.WriteLine(now == 0);
    }
}
