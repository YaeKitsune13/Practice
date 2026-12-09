using Emulator.Core.Modules;
using Xunit;

namespace Emulator.Tests;

public class VirtualMeterFaultsTests
{
    private static readonly DateTime Start = new(2026, 5, 13, 8, 0, 0, DateTimeKind.Utc);

    private static VirtualMeter NewMeter(double initialEnergyKwh = 0.0) =>
        new("SN-F", "Mercury-230", 502, ConsumerType.Office, seed: 42, Start, initialEnergyKwh);

    [Fact]
    public void ProfileGap_StopsRecordingButEnergyKeepsGrowing()
    {
        var meter = NewMeter();
        meter.Tick(Start.AddHours(1));
        Assert.Equal(2, meter.LoadProfile.Count);          // 08:30 и 09:00
        double energyBefore = meter.TotalEnergyKwh;

        meter.SetFault(FaultType.ProfileGap, true, Start.AddHours(1));
        meter.Tick(Start.AddHours(3));

        Assert.Equal(2, meter.LoadProfile.Count);          // новых записей нет
        Assert.True(meter.TotalEnergyKwh > energyBefore);  // прибор жил, потерялся только журнал

        meter.SetFault(FaultType.ProfileGap, false, Start.AddHours(3));
        meter.Tick(Start.AddHours(4));

        Assert.Equal(4, meter.LoadProfile.Count);
        Assert.Equal(Start.AddHours(3).AddMinutes(30), meter.LoadProfile[2].Time);
        Assert.Equal(Start.AddHours(4), meter.LoadProfile[3].Time);
    }

    [Fact]
    public void DeviceTime_IncludesShiftOnlyWhileFaultIsOn()
    {
        var meter = NewMeter();
        meter.Tick(Start.AddHours(1));
        Assert.Equal(Start.AddHours(1), meter.DeviceTime);

        meter.SetFault(FaultType.TimeShift, true, Start.AddHours(1));
        Assert.Equal(Start.AddHours(1) + meter.Faults.TimeOffset, meter.DeviceTime);

        meter.SyncTime(Start.AddHours(1));
        Assert.Equal(Start.AddHours(1), meter.DeviceTime);
    }

    [Fact]
    public void TimeShift_ShiftsRecordTimesByOffset()
    {
        var meter = NewMeter();
        meter.SetFault(FaultType.TimeShift, true, Start);

        meter.Tick(Start.AddHours(1));

        Assert.Equal(2, meter.LoadProfile.Count);
        Assert.Equal(Start.AddMinutes(30) + meter.Faults.TimeOffset, meter.LoadProfile[0].Time);
        Assert.Equal(Start.AddMinutes(60) + meter.Faults.TimeOffset, meter.LoadProfile[1].Time);
    }

    [Fact]
    public void TakeUnsaved_ReturnsOnlyNewDataSinceLastCall()
    {
        var meter = NewMeter();

        var first = meter.TakeUnsaved();
        Assert.Empty(first.Profile);
        Assert.Single(first.Events);                      // только PowerOn
        Assert.Equal("PowerOn", first.Events[0].Type);

        meter.Tick(Start.AddHours(1));
        meter.SetFault(FaultType.Error, true, Start.AddHours(1));
        var second = meter.TakeUnsaved();
        Assert.Equal(2, second.Profile.Count);            // 08:30 и 09:00
        Assert.Single(second.Events);                     // FaultOn:Error

        var third = meter.TakeUnsaved();
        Assert.Empty(third.Profile);
        Assert.Empty(third.Events);

        meter.Tick(Start.AddHours(2));
        var fourth = meter.TakeUnsaved();
        Assert.Equal(2, fourth.Profile.Count);
        Assert.Equal(Start.AddMinutes(90), fourth.Profile[0].Time);

        Assert.Equal(4, meter.LoadProfile.Count);         // вся история на месте
        Assert.Equal(2, meter.Events.Count);
    }

    [Fact]
    public void SyncTime_RemovesShiftAndWritesCorrectionToJournal()
    {
        var meter = NewMeter();
        meter.SetFault(FaultType.TimeShift, true, Start);
        meter.Tick(Start.AddHours(1));                       // две записи со сдвигом +1 час
        meter.SyncTime(Start.AddHours(1));
        meter.Tick(Start.AddHours(2));                       // две записи уже без сдвига

        var profile = meter.LoadProfile;
        Assert.Equal(4, profile.Count);
        Assert.Equal(Start.AddMinutes(30) + meter.Faults.TimeOffset, profile[0].Time);   // старые остались сдвинутыми
        Assert.Equal(Start.AddMinutes(90), profile[2].Time);
        Assert.Equal(Start.AddMinutes(120), profile[3].Time);
        Assert.False(meter.Faults.Has(FaultType.TimeShift));
        Assert.Equal("TimeSync:01:00:00", meter.Events[^1].Type);
        Assert.Equal(Start.AddHours(1), meter.Events[^1].Time);
    }

    [Fact]
    public void SyncTime_WithoutShift_WritesZeroCorrection()
    {
        var meter = NewMeter();
        meter.SyncTime(Start.AddMinutes(10));
        Assert.Equal("TimeSync:00:00:00", meter.Events[^1].Type);
    }

    [Fact]
    public void ReverseEnergy_DecreasesEnergyByTheSameAmount()
    {
        var normal = NewMeter(1000);
        normal.Tick(Start.AddHours(1));
        double gain = normal.TotalEnergyKwh - 1000;

        var reversed = NewMeter(1000);
        reversed.SetFault(FaultType.ReverseEnergy, true, Start);
        reversed.Tick(Start.AddHours(1));

        Assert.True(reversed.TotalEnergyKwh < 1000);
        Assert.Equal(1000 - gain, reversed.TotalEnergyKwh, precision: 9);
    }

    [Fact]
    public void SetFault_WritesEventsToJournal()
    {
        var meter = NewMeter();
        var on = Start.AddMinutes(10);
        var off = Start.AddMinutes(50);

        meter.SetFault(FaultType.ProfileGap, true, on);
        meter.SetFault(FaultType.ProfileGap, false, off);

        Assert.Equal(3, meter.Events.Count);               // PowerOn + два переключения
        Assert.Equal("FaultOn:ProfileGap", meter.Events[1].Type);
        Assert.Equal(on, meter.Events[1].Time);
        Assert.Equal("FaultOff:ProfileGap", meter.Events[2].Type);
        Assert.Equal(off, meter.Events[2].Time);
    }

    [Fact]
    public void GetProfile_ReturnsOnlyRecordsInInterval()
    {
        var meter = NewMeter();
        meter.Tick(Start.AddHours(3));
        Assert.Equal(6, meter.LoadProfile.Count);          // 08:30 ... 11:00

        // граница слева включается, справа нет: остаются 09:00 и 09:30
        var part = meter.GetProfile(Start.AddHours(1), Start.AddHours(2));

        Assert.Equal(2, part.Count);
        Assert.Equal(Start.AddHours(1), part[0].Time);
        Assert.Equal(Start.AddHours(1).AddMinutes(30), part[1].Time);
    }

    [Fact]
    public void NoResponseAndDelay_AreTrackedIndependently()
    {
        var meter = NewMeter();

        meter.SetFault(FaultType.NoResponse, true, Start.AddMinutes(1));
        meter.SetFault(FaultType.Delay, true, Start.AddMinutes(2));
        Assert.True(meter.Faults.Has(FaultType.NoResponse));
        Assert.True(meter.Faults.Has(FaultType.Delay));

        meter.SetFault(FaultType.NoResponse, false, Start.AddMinutes(3));
        Assert.False(meter.Faults.Has(FaultType.NoResponse));
        Assert.Equal(FaultType.Delay, meter.Faults.Active);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Result_DoesNotDependOnTickStep(bool withProfileGap)
    {
        var step1 = Simulate(TimeSpan.FromMinutes(1), withProfileGap);
        var step7 = Simulate(TimeSpan.FromMinutes(7), withProfileGap);
        var step90s = Simulate(TimeSpan.FromSeconds(90), withProfileGap);

        foreach (var other in new[] { step7, step90s })
        {
            Assert.Equal(step1.LoadProfile.Count, other.LoadProfile.Count);
            Assert.Equal(step1.TotalEnergyKwh, other.TotalEnergyKwh, precision: 9);
            for (int i = 0; i < step1.LoadProfile.Count; i++)
            {
                Assert.Equal(step1.LoadProfile[i].Time, other.LoadProfile[i].Time);
                Assert.Equal(step1.LoadProfile[i].TotalEnergyKwh, other.LoadProfile[i].TotalEnergyKwh, precision: 9);
            }
        }

        // 4 часа = 8 слотов; с потерей 09:30, 10:00 и 10:30 остаётся 5
        Assert.Equal(withProfileGap ? 5 : 8, step1.LoadProfile.Count);
    }

    private static VirtualMeter Simulate(TimeSpan step, bool withProfileGap)
    {
        var meter = NewMeter();
        var gapOn = Start.AddHours(1);
        var gapOff = Start.AddMinutes(150);
        bool onDone = false, offDone = false;
        var end = Start.AddHours(4);

        for (var t = Start + step; t <= end; t += step)
        {
            if (withProfileGap && !onDone && gapOn <= t)
            {
                meter.SetFault(FaultType.ProfileGap, true, gapOn);
                onDone = true;
            }
            if (withProfileGap && !offDone && gapOff <= t)
            {
                meter.SetFault(FaultType.ProfileGap, false, gapOff);
                offDone = true;
            }
            meter.Tick(t);
        }

        meter.Tick(end);
        return meter;
    }
}
