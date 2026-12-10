using Emulator.Api.Data;
using Emulator.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);

builder.Services.AddControllers();
builder.Services.AddDbContext<EmulatorDb>(o => o.UseSqlite("Data Source=emulator.db"));
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

builder.Services.AddSingleton(sp =>
{
    using var scope = sp.CreateScope();
    return ClockStore.Load(scope.ServiceProvider.GetRequiredService<EmulatorDb>());
});

builder.Services.AddSingleton(sp =>
{
    var registry = new MeterRegistry();
    using var scope = sp.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<EmulatorDb>();
    foreach (var e in db.Meters.ToList())
    {
        registry.Add(e.Id, MeterRegistry.FromEntity(e));
    }
    return registry;
});

builder.Services.AddHostedService<SimulationService>();

var app = builder.Build();
app.UseCors();
app.UseMiddleware<RequestLogMiddleware>();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<EmulatorDb>().Database.EnsureCreated();
}

app.MapControllers();

app.Run();
