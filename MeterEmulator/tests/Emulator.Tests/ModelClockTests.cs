using Xunit;
using Emulator.Core.Modules;

namespace Emulator.Tests;

public class ModelClockTests
{
    [Fact]
    public void Now_AtSpeed60_OneRealSecondIsOneModelMinute()
    {
        var start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var fakeNow = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);   // любое «реальное» время
        var clock = new ModelClock(start, speed: 60.0, () => fakeNow);

        fakeNow = fakeNow.AddSeconds(1);   // «прошла» 1 реальная секунда

        Assert.Equal(start.AddMinutes(1), clock.Now());   // точное равенство, без диапазонов
    }
    [Fact]
    public void Now_AtZeroSpeed_DoesNotAdvanceTime()
    {
        var start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var fakeNow = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var clock = new ModelClock(start, speed: 0.0, () => fakeNow);

        fakeNow = fakeNow.AddHours(5);

        Assert.Equal(start, clock.Now());
    }
    [Fact]
    public void SetSpeed_ChangesRateWithoutJumping()
    {
        var start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var fakeNow = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var clock = new ModelClock(start, speed: 10.0, () => fakeNow);

        fakeNow = fakeNow.AddSeconds(6);                              // 60 модельных секунд
        clock.SetSpeed(100.0);
        Assert.Equal(start.AddMinutes(1), clock.Now());               // скачка нет

        fakeNow = fakeNow.AddSeconds(2);                              // ещё 200 модельных секунд
        Assert.Equal(start.AddMinutes(1).AddSeconds(200), clock.Now());
    }
}
