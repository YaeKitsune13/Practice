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
    public async Task Now_AtZeroSpeed_DoesNotAdvanceTime()
    {
        // Arrange
        var start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var clock = new ModelClock(start, speed: 0.0);

        // Act
        await Task.Delay(TimeSpan.FromMilliseconds(100));

        // Assert
        Assert.Equal(start, clock.Now());
    }
    [Fact]
    public async Task SetSpeed_ChangesRateWithoutJumpingBackward()
    {
        // Arrange
        var start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var clock = new ModelClock(start, speed: 10.0);

        await Task.Delay(TimeSpan.FromMilliseconds(100));
        var timeBeforeChange = clock.Now();

        // Act — ускоряем до 100x и ждём ещё 100 мс (~10 сек модельного времени)
        clock.SetSpeed(100.0);
        await Task.Delay(TimeSpan.FromMilliseconds(100));
        var timeAfterChange = clock.Now();

        // Assert
        Assert.True(timeAfterChange > timeBeforeChange);
        Assert.InRange(
            timeAfterChange - timeBeforeChange,
            TimeSpan.FromSeconds(8),
            TimeSpan.FromSeconds(15)
        );
    }
}
