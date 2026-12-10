using System.Diagnostics;
using Emulator.Api.Data;

namespace Emulator.Api.Services;

public class RequestLogMiddleware
{
    private readonly RequestDelegate next;

    public RequestLogMiddleware(RequestDelegate next)
    {
        this.next = next;
    }

    public async Task InvokeAsync(HttpContext context, EmulatorDb db)
    {
        // Не засоряем журнал самими запросами на просмотр журнала (особенно при автообновлении в вебе)
        if (context.Request.Path.StartsWithSegments("/requests"))
        {
            await this.next(context);
            return;
        }

        var sw = Stopwatch.StartNew();
        try
        {
            await this.next(context);
        }
        finally
        {
            sw.Stop();
            var entry = new RequestLogEntity
            {
                Time = DateTime.Now,
                Method = context.Request.Method,
                Path = context.Request.Path + context.Request.QueryString,
                StatusCode = context.Response.StatusCode,
                DurationMs = (int)sw.ElapsedMilliseconds,
                ClientAddress = context.Connection.RemoteIpAddress?.ToString() ?? "unknown"
            };

            db.RequestLog.Add(entry);
            await db.SaveChangesAsync();
        }
    }
}
