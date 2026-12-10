namespace Emulator.Api.Data;

public class MeterEntity
{
    public int Id { get; set; }
    public string SerialNumber { get; set; } = "";
    public string Model { get; set; } = "";
    public int Port { get; set; }
    public int ConsumerType { get; set; }        // 0 = Office, 1 = Factory
    public long Seed { get; set; }               // в ядре ulong, при чтении приводится обратно
    public DateTime StartTime { get; set; }
    public DateTime LastTime { get; set; }       // до какого модельного времени дошёл счётчик
    public double TotalEnergyKwh { get; set; }
    public int ActiveFaults { get; set; }        // флаги FaultType
    public int ProfilePeriodMinutes { get; set; } = 30;
}

public class ProfileRecordEntity
{
    public int Id { get; set; }
    public int MeterId { get; set; }
    public DateTime Time { get; set; }
    public double PowerKw { get; set; }
    public double TotalEnergyKwh { get; set; }
}

public class EventEntity
{
    public int Id { get; set; }
    public int MeterId { get; set; }
    public DateTime Time { get; set; }
    public string Type { get; set; } = "";
}

public class RequestLogEntity
{
    public int Id { get; set; }
    public DateTime Time { get; set; }
    public string Method { get; set; } = "";
    public string Path { get; set; } = "";
    public int StatusCode { get; set; }
    public int DurationMs { get; set; }
    public string ClientAddress { get; set; } = "";
}

public class SettingEntity
{
    public string Key { get; set; } = "";        // например "Speed", "ModelTime"
    public string Value { get; set; } = "";
}
