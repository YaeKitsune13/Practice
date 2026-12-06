using Emulator.Core.Modules;
using Xunit;

namespace Emulator.Tests;

public class PowerGeneratorTests
{
    private static readonly DateTime Workday = new(2026, 5, 13, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Weekend = new(2026, 5, 16, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void PowerAt_SameSeedAndTime_ReturnsIdenticalValues()
    {
        var gen1 = new PowerGenerator(seed: 12345, LoadProfile.Office);
        var gen2 = new PowerGenerator(seed: 12345, LoadProfile.Office);
        var time = Workday.AddHours(14).AddMinutes(25);

        Assert.Equal(gen1.PowerAt(time), gen2.PowerAt(time));
    }

    [Fact]
    public void PowerAt_DifferentSeeds_ProducesDifferentValues()
    {
        var gen1 = new PowerGenerator(seed: 1, LoadProfile.Office);
        var gen2 = new PowerGenerator(seed: 2, LoadProfile.Office);
        var time = Workday.AddHours(14);

        Assert.NotEqual(gen1.PowerAt(time), gen2.PowerAt(time));
    }

    [Fact]
    public void PowerAt_WithinSameMinute_ReturnsSameValue()
    {
        var gen = new PowerGenerator(seed: 42, LoadProfile.Factory);
        var startOfMinute = Workday.AddHours(10).AddMinutes(15);
        var endOfMinute = Workday.AddHours(10).AddMinutes(15).AddSeconds(59);

        Assert.Equal(gen.PowerAt(startOfMinute), gen.PowerAt(endOfMinute));
    }

    [Fact]
    public void PowerAt_OfficeProfile_PeaksInAfternoonAndDropsAtNight()
    {
        // Для офиса: ночь (03:00) < утро (09:00) < дневной пик (14:00), а вечером (21:00) спад
        var gen = new PowerGenerator(seed: 777, LoadProfile.Office);

        double night = gen.PowerAt(Workday.AddHours(3));
        double morning = gen.PowerAt(Workday.AddHours(9));
        double afternoon = gen.PowerAt(Workday.AddHours(14));
        double evening = gen.PowerAt(Workday.AddHours(21));

        Assert.True(night < morning, $"Expected night ({night}) < morning ({morning})");
        Assert.True(morning < afternoon, $"Expected morning ({morning}) < afternoon ({afternoon})");
        Assert.True(evening < afternoon, $"Expected evening ({evening}) < afternoon ({afternoon})");
    }

    [Fact]
    public void PowerAt_FactoryProfile_HasHighDaytimePlateauAndLunchDip()
    {
        // Для завода: ночь (03:00) < обед (12:30) < полная смена (10:30 и 15:00)
        var gen = new PowerGenerator(seed: 777, LoadProfile.Factory);

        double night = gen.PowerAt(Workday.AddHours(3));
        double morningShift = gen.PowerAt(Workday.AddHours(10).AddMinutes(30));
        double lunchDip = gen.PowerAt(Workday.AddHours(12).AddMinutes(30));
        double afternoonShift = gen.PowerAt(Workday.AddHours(15));

        Assert.True(night < lunchDip, $"Expected night ({night}) < lunchDip ({lunchDip})");
        Assert.True(lunchDip < morningShift, $"Expected lunchDip ({lunchDip}) < morningShift ({morningShift})");
        Assert.True(lunchDip < afternoonShift, $"Expected lunchDip ({lunchDip}) < afternoonShift ({afternoonShift})");
    }

    [Fact]
    public void PowerAt_Weekend_IsSignificantlyLowerThanWorkday()
    {
        var officeGen = new PowerGenerator(seed: 100, LoadProfile.Office);
        var factoryGen = new PowerGenerator(seed: 100, LoadProfile.Factory);

        double officeWorkday = officeGen.PowerAt(Workday.AddHours(14));
        double officeWeekend = officeGen.PowerAt(Weekend.AddHours(14));

        double factoryWorkday = factoryGen.PowerAt(Workday.AddHours(10));
        double factoryWeekend = factoryGen.PowerAt(Weekend.AddHours(10));

        Assert.True(officeWeekend < officeWorkday * 0.4);
        Assert.True(factoryWeekend < factoryWorkday * 0.5);
    }

    [Fact]
    public void PowerAt_ZeroNoise_MatchesExactBaseCurveAtCenter()
    {
        // Проверяем чистую математику кривой, отключив шум (NoiseAmplitude = 0)
        var zeroNoiseProfile = LoadProfile.Office with { NoiseAmplitude = 0.0 };
        var gen = new PowerGenerator(seed: 1, zeroNoiseProfile);

        // В час CenterHour (14:00) exp(0) == 1, поэтому мощность равна BaseLoadKw + PeakLoadKw (6 + 29 = 35 кВт)
        double exactPeak = gen.PowerAt(Workday.AddHours(14));

        Assert.Equal(35.0, exactPeak, precision: 6);
    }

    [Theory]
    [InlineData(true)]  // Office
    [InlineData(false)] // Factory
    public void PowerAt_NoiseStaysWithinProfileAmplitude(bool isOffice)
    {
        var profile = isOffice ? LoadProfile.Office : LoadProfile.Factory;
        var baseProfile = profile with { NoiseAmplitude = 0.0 };
        var time = Workday.AddHours(11);

        double expectedCurve = new PowerGenerator(seed: 0, baseProfile).PowerAt(time);
        double halfSpread = profile.NoiseAmplitude / 2.0;

        for (ulong seed = 0; seed < 100; seed++)
        {
            var gen = new PowerGenerator(seed, profile);
            double actual = gen.PowerAt(time);

            Assert.InRange(
                actual,
                expectedCurve * (1.0 - halfSpread - 1e-9),
                expectedCurve * (1.0 + halfSpread + 1e-9)
            );
        }
    }
}
