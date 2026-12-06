using Emulator.Core.Modules;
using Xunit;

namespace Emulator.Tests;

public class VirtualMeterTests
{
    [Fact]
    public void Tick_Speed1VsSpeed60_ProducesIdenticalLoadProfiles()
    {
        // Arrange: два одинаковых счётчика стартуют в одно и то же модельное время
        var start = new DateTime(2026, 5, 13, 10, 0, 0, DateTimeKind.Utc);
        var duration = TimeSpan.FromHours(2); // 2 часа модельного времени -> 4 слота по 30 мин

        var meterSpeed1 = new VirtualMeter("SN-001", "Mercury-230", 502, ConsumerType.Office, seed: 42, start);
        var meterSpeed60 = new VirtualMeter("SN-001", "Mercury-230", 502, ConsumerType.Office, seed: 42, start);

        // Act 1: имитируем скорость 1x — тикаем каждую модельную секунду (7200 тиков)
        var step1 = TimeSpan.FromSeconds(1);
        for (var t = start + step1; t <= start + duration; t += step1)
        {
            meterSpeed1.Tick(t);
        }

        // Act 2: имитируем скорость 60x — тикаем раз в модельную минуту (120 тиков)
        var step60 = TimeSpan.FromMinutes(1);
        for (var t = start + step60; t <= start + duration; t += step60)
        {
            meterSpeed60.Tick(t);
        }

        Assert.Equal(4, meterSpeed1.LoadProfile.Count);
        Assert.Equal(meterSpeed1.LoadProfile.Count, meterSpeed60.LoadProfile.Count);

        for (int i = 0; i < meterSpeed1.LoadProfile.Count; i++)
        {
            Assert.Equal(meterSpeed1.LoadProfile[i].Time, meterSpeed60.LoadProfile[i].Time);
            Assert.Equal(meterSpeed1.LoadProfile[i].PowerKw, meterSpeed60.LoadProfile[i].PowerKw, precision: 9);
            Assert.Equal(meterSpeed1.LoadProfile[i].TotalEnergyKwh, meterSpeed60.LoadProfile[i].TotalEnergyKwh, precision: 9);
        }

        Assert.Equal(meterSpeed1.TotalEnergyKwh, meterSpeed60.TotalEnergyKwh, precision: 9);
    }

    [Fact]
    public void Tick_LargeJump_CreatesAllMissedSlotsWithoutLosingRecords()
    {
        // Arrange: проверяем экстремальный скачок сразу на 3 часа одним тиком
        var start = new DateTime(2026, 5, 13, 8, 0, 0, DateTimeKind.Utc);
        var meter = new VirtualMeter("SN-002", "Energomera", 503, ConsumerType.Factory, seed: 99, start);

        // Act
        meter.Tick(start.AddHours(3));

        Assert.Equal(6, meter.LoadProfile.Count);
        Assert.Equal(start.AddMinutes(30), meter.LoadProfile[0].Time);
        Assert.Equal(start.AddHours(3), meter.LoadProfile[^1].Time);
        Assert.True(meter.TotalEnergyKwh > 0);
    }

    [Fact]
    public void Events_RecordsInitialPowerOnAndCustomEvents()
    {
        var start = new DateTime(2026, 5, 13, 8, 0, 0, DateTimeKind.Utc);
        var meter = new VirtualMeter("SN-003", "Mercury-230", 502, ConsumerType.Office, seed: 1, start);

        meter.LogEvent(start.AddMinutes(15), "TimeSync");

        Assert.Equal(2, meter.Events.Count);
        Assert.Equal("PowerOn", meter.Events[0].Type);
        Assert.Equal("TimeSync", meter.Events[1].Type);
    }
}
