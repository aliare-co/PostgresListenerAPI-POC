using Microsoft.Extensions.Diagnostics.HealthChecks;

using Npgsql;

public class ListenerHealthCheck : IHealthCheck
{
    private readonly PostgresListenerService _listenerService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ListenerHealthCheck> _logger;

    public ListenerHealthCheck(
        PostgresListenerService listenerService,
        IConfiguration configuration,
        ILogger<ListenerHealthCheck> logger)
    {
        _listenerService = listenerService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var data = new Dictionary<string, object>
            {
                ["listener_status"] = _listenerService.IsRunning ? "Running" : "Stopped",
                ["channel"] = _listenerService.Channel,
                ["messages_received"] = _listenerService.MessagesReceived.Count,
                ["last_message_at"] = _listenerService.MessagesReceived.LastOrDefault()?.ReceivedAt.ToString("o") ?? "N/A"
            };

            // Verificar conexão com o banco
            var connString = _configuration.GetConnectionString("DefaultConnection");
            await using var conn = new NpgsqlConnection(connString);
            await conn.OpenAsync(cancellationToken);

            await using var cmd = new NpgsqlCommand("SELECT version(), current_database(), pg_postmaster_start_time()", conn);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);

            if (await reader.ReadAsync(cancellationToken))
            {
                data["postgres_version"] = reader.GetString(0).Split(' ')[0..2].Aggregate((a, b) => a + " " + b);
                data["database_name"] = reader.GetString(1);
                data["postgres_uptime"] = reader.GetDateTime(2).ToString("o");
            }

            // Se o listener deveria estar rodando mas não está, retorna Degraded
            if (!_listenerService.IsRunning)
            {
                return HealthCheckResult.Degraded(
                    "Listener está parado",
                    data: data);
            }

            return HealthCheckResult.Healthy(
                "Sistema operacional com listener ativo",
                data: data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro no health check");

            return HealthCheckResult.Unhealthy(
                "Erro ao verificar status do sistema",
                ex,
                data: new Dictionary<string, object>
                {
                    ["listener_status"] = _listenerService.IsRunning ? "Running" : "Stopped",
                    ["error"] = ex.Message
                });
        }
    }
}