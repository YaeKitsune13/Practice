using System.Globalization;
using Emulator.Api.Data;
using Emulator.Core.Modules;

namespace Emulator.Api.Services;

/// Хранение модельного времени и скорости в таблице Settings
public static class ClockStore
{
    private const string TimeKey = "ModelTime";
    private const string SpeedKey = "Speed";

    public static ModelClock Load(EmulatorDb db)
    {
        var timeRow = db.Settings.Find(TimeKey);
        var speedRow = db.Settings.Find(SpeedKey);

        // время счётчиков считается местным временем прибора: тип Unspecified, без перевода в UTC
        var start = timeRow is null
            ? DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Unspecified)
            : DateTime.Parse(timeRow.Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        var speed = speedRow is null
            ? 1.0
            : double.Parse(speedRow.Value, CultureInfo.InvariantCulture);

        return new ModelClock(start, speed);
    }

    public static void Save(EmulatorDb db, ModelClock clock)
    {
        Upsert(db, TimeKey, clock.Now().ToString("o", CultureInfo.InvariantCulture));
        Upsert(db, SpeedKey, clock.Speed.ToString("R", CultureInfo.InvariantCulture));
    }

    private static void Upsert(EmulatorDb db, string key, string value)
    {
        var row = db.Settings.Find(key);
        if (row is null)
        {
            db.Settings.Add(new SettingEntity { Key = key, Value = value });
        }
        else
        {
            row.Value = value;
        }
    }
}
