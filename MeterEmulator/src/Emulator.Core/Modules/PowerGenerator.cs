namespace Emulator.Core.Modules;

// цифры взяты из открытых источников.
public record LoadProfile(
    double BaseLoadKw,
    double PeakLoadKw,
    double CenterHour,
    double HalfWidthHours,
    double Steepness,
    double LunchDipKw,
    double WeekendFactor,
    double NoiseAmplitude
)
{
    public static LoadProfile Office => new(
        BaseLoadKw: 6.0,
        PeakLoadKw: 29.0,
        CenterHour: 14.0,
        HalfWidthHours: 4.5,
        Steepness: 2.0,
        LunchDipKw: 0.0,
        WeekendFactor: 0.05,
        NoiseAmplitude: 0.15
    );

    public static LoadProfile Factory => new(
        BaseLoadKw: 40.0,
        PeakLoadKw: 80.0,
        CenterHour: 12.5,
        HalfWidthHours: 4.5,
        Steepness: 4.0,
        LunchDipKw: 15.0,
        WeekendFactor: 0.10,
        NoiseAmplitude: 0.08
    );
}

public class PowerGenerator
{
    private readonly ulong _seed;
    private readonly LoadProfile _profile;

    public PowerGenerator(ulong seed, LoadProfile? profile = null)
    {
        _seed = seed;
        _profile = profile ?? LoadProfile.Office;
    }

    public double PowerAt(DateTime time)
    {
        double hour = time.Hour + time.Minute / 60.0;

        double workLoad = _profile.PeakLoadKw * Math.Exp(
            -Math.Pow(Math.Abs(hour - _profile.CenterHour) / _profile.HalfWidthHours, _profile.Steepness)
        );

        double lunchDip = -_profile.LunchDipKw * Math.Exp(
            -Math.Pow((hour - 12.5) / 0.6, 2)
        );

        bool isWeekend = time.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        double dayFactor = isWeekend ? _profile.WeekendFactor : 1.0;

        double curve = _profile.BaseLoadKw + dayFactor * Math.Max(0, workLoad + lunchDip);

        ulong slot = (ulong)(time.Ticks / TimeSpan.TicksPerMinute);
        double noise = SplitMix64.Next01(_seed, slot);

        return curve * (1.0 + _profile.NoiseAmplitude * (noise - 0.5));
    }
}
