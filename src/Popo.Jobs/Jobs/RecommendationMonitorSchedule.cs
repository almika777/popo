using Popo.Core.Common;

namespace Popo.Jobs.Jobs;

public static class RecommendationMonitorSchedule
{
    public const string CronExpression = "*/5 9-21 * * *";
    private static readonly TimeSpan SlotDuration = TimeSpan.FromMinutes(5);
    private static readonly long UnixEpochTicks = DateTime.UnixEpoch.Ticks;

    public static bool IsWithinWindow(DateTimeOffset value)
    {
        var moscow = MoscowTime.ToMoscow(value);
        var time = moscow.TimeOfDay;
        return time >= TimeSpan.FromHours(9) && time < TimeSpan.FromHours(22);
    }

    public static DateTimeOffset GetScheduledSlot(DateTimeOffset value)
    {
        var utcTicks = value.UtcDateTime.Ticks;
        var slotTicks = UnixEpochTicks + (utcTicks - UnixEpochTicks) / SlotDuration.Ticks * SlotDuration.Ticks;
        return new DateTimeOffset(slotTicks, TimeSpan.Zero);
    }
}
