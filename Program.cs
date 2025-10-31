using System.Text.Json;

using Microsoft.AspNetCore.Mvc;

using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton<PostgresListenerService>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<PostgresListenerService>());

// Configurar Health Checks
builder.Services.AddHealthChecks()
    .AddNpgSql(
        builder.Configuration.GetConnectionString("DefaultConnection")!,
        name: "postgresql",
        tags: new[] { "db", "postgres" })
    .AddCheck<ListenerHealthCheck>("listener", tags: new[] { "listener" });

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Health Check Endpoint customizado com detalhes
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";

        var result = JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            timestamp = DateTime.UtcNow,
            duration = report.TotalDuration,
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration,
                data = e.Value.Data,
                exception = e.Value.Exception?.Message
            })
        }, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        await context.Response.WriteAsync(result);
    }
})
.WithName("HealthCheck")
.WithOpenApi();

app.MapGet("/listener/status", (PostgresListenerService service) =>
{
    return Results.Ok(new
    {
        IsRunning = service.IsRunning,
        Channel = service.Channel,
        MessagesReceived = service.MessagesReceived.Count,
        LastMessage = service.MessagesReceived.LastOrDefault()
    });
})
.WithName("GetListenerStatus")
.WithOpenApi();

app.MapPost("/listener/start", async (PostgresListenerService service) =>
{
    if (service.IsRunning)
    {
        return Results.BadRequest(new { message = "Listener já está em execução" });
    }

    await service.StartListeningAsync();
    return Results.Ok(new { message = "Listener iniciado com sucesso" });
})
.WithName("StartListener")
.WithOpenApi();

app.MapPost("/listener/stop", async (PostgresListenerService service) =>
{
    if (!service.IsRunning)
    {
        return Results.BadRequest(new { message = "Listener já está parado" });
    }

    await service.StopListeningAsync();
    return Results.Ok(new { message = "Listener parado com sucesso" });
})
.WithName("StopListener")
.WithOpenApi();

app.MapGet("/listener/messages", (PostgresListenerService service) =>
{
    return Results.Ok(service.MessagesReceived.ToList());
})
.WithName("GetMessages")
.WithOpenApi();

app.MapPost("/trigger-notification", async ([FromServices] IConfiguration config) =>
{
    var connString = config.GetConnectionString("DefaultConnection");
    await using var conn = new NpgsqlConnection(connString);
    await conn.OpenAsync();

    await using var cmd = new NpgsqlCommand("SELECT pg_notify('test_channel', 'Mensagem de teste: ' || NOW())", conn);
    await cmd.ExecuteNonQueryAsync();

    return Results.Ok(new { message = "Notificação enviada" });
})
.WithName("TriggerNotification")
.WithOpenApi();

app.Run();