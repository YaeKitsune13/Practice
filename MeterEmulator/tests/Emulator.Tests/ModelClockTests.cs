using Xunit;
using Emulator.Core.Modules;

namespace Emulator.Tests;

public class ModelClockTests
{
    [Fact]
    public async Task Tick_AtSpeed60_OneMinuteAfterOneSecond()
    {
        var start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var clock = new ModelClock(start, speed: 60.0);

        // Act — ждём 1 реальную секунду
        await Task.Delay(TimeSpan.FromSeconds(1));
        var elapsedModelTime = clock.Now() - start;

        // Assert — проверяем, что прошла ~1 минута (60 сек)
        Assert.InRange(
            elapsedModelTime,
            TimeSpan.FromSeconds(58),
                TimeSpan.FromSeconds(65)
            );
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
