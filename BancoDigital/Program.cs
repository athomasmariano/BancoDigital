using BancoDigital.Data;
using BancoDigital.Messaging;
using BancoDigital.Services;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;

// ─── Serilog bootstrap ─────────────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/banco-digital-.txt",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7)
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    // ─── Database ──────────────────────────────────────────────────────────
    if (builder.Environment.IsEnvironment("Testing"))
    {
        builder.Services.AddDbContext<AppDbContext>(opt =>
            opt.UseInMemoryDatabase("TestDb"));
    }
    else
    {
        var connStr = builder.Configuration.GetConnectionString("Oracle");
        builder.Services.AddDbContext<AppDbContext>(opt =>
            opt.UseOracle(connStr));
    }

    // ─── Services ──────────────────────────────────────────────────────────
    builder.Services.AddScoped<IScoreService, ScoreService>();
    builder.Services.AddSingleton<IRabbitMqProducer, RabbitMqProducer>();
    builder.Services.AddHostedService<ContratacaoConsumer>();

    // ─── Controllers + Swagger ─────────────────────────────────────────────
    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new()
        {
            Title       = "Banco Digital API",
            Version     = "v1",
            Description = "API de banco digital com mensageria RabbitMQ\n\nIntegrantes:\n- RM 561061 - Arthur Thomas Mariano de Souza\n- RM 559873 - Davi Cavalcanti Jorge\n- RM 559728 - Mateus da Silveira Lima"
        });
    });

    // ─── Health Checks ─────────────────────────────────────────────────────
    var hcBuilder = builder.Services.AddHealthChecks();
    if (!builder.Environment.IsEnvironment("Testing"))
    {
        hcBuilder.AddDbContextCheck<AppDbContext>("oracle-db");
    }

    // ─── OpenTelemetry ─────────────────────────────────────────────────────
    builder.Services.AddOpenTelemetry()
        .WithTracing(tracing =>
        {
            tracing
                .SetResourceBuilder(ResourceBuilder.CreateDefault()
                    .AddService("BancoDigital"))
                .AddAspNetCoreInstrumentation();

            if (builder.Environment.IsEnvironment("Testing"))
            {
                tracing.AddConsoleExporter();
            }
            else
            {
                var jaegerHost = builder.Configuration["Jaeger:Host"] ?? "localhost";
                var jaegerPort = int.Parse(builder.Configuration["Jaeger:Port"] ?? "6831");

                tracing
                    .AddConsoleExporter()
                    .AddJaegerExporter(opt =>
                    {
                        opt.AgentHost = jaegerHost;
                        opt.AgentPort = jaegerPort;
                    });
            }
        });

    // ─── Build ─────────────────────────────────────────────────────────────
    var app = builder.Build();

    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Banco Digital v1");
        c.RoutePrefix = string.Empty;
    });

    app.UseSerilogRequestLogging();
    app.MapControllers();
    app.MapHealthChecks("/health", new()
    {
        ResponseWriter = HealthChecks.UI.Client.UIResponseWriter.WriteHealthCheckUIResponse
    });

    if (!app.Environment.IsEnvironment("Testing"))
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.Migrate();
    }

    Log.Information("Banco Digital API iniciada.");
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Aplicação encerrada inesperadamente.");
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program { }
