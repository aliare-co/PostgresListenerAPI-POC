using System.Collections.Concurrent;

using Npgsql;

public class PostgresListenerService : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<PostgresListenerService> _logger;
    private NpgsqlConnection? _connection;
    private CancellationTokenSource? _cts;
    private Task? _listeningTask;

    public bool IsRunning { get; private set; }
    public string Channel { get; } = "test_channel";
    public ConcurrentBag<NotificationMessage> MessagesReceived { get; } = new();

    public PostgresListenerService(IConfiguration configuration, ILogger<PostgresListenerService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("PostgresListenerService iniciado");

        // Aguarda um pouco antes de iniciar automaticamente
        await Task.Delay(2000, stoppingToken);

        if (!stoppingToken.IsCancellationRequested)
        {
            await StartListeningAsync();
        }

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public async Task StartListeningAsync()
    {
        if (IsRunning)
        {
            _logger.LogWarning("Tentativa de iniciar listener que já está em execução");
            return;
        }

        try
        {
            var connString = _configuration.GetConnectionString("DefaultConnection");
            _connection = new NpgsqlConnection(connString);
            await _connection.OpenAsync();

            _connection.Notification += OnNotification;

            await using (var cmd = new NpgsqlCommand($"LISTEN {Channel}", _connection))
            {
                await cmd.ExecuteNonQueryAsync();
            }

            _cts = new CancellationTokenSource();
            _listeningTask = Task.Run(() => ListenLoop(_cts.Token));

            IsRunning = true;
            _logger.LogInformation($"Listener iniciado no canal: {Channel}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao iniciar listener");
            throw;
        }
    }

    public async Task StopListeningAsync()
    {
        if (!IsRunning)
        {
            _logger.LogWarning("Tentativa de parar listener que já está parado");
            return;
        }

        try
        {
            _cts?.Cancel();

            if (_listeningTask != null)
            {
                await _listeningTask;
            }

            if (_connection != null)
            {
                _connection.Notification -= OnNotification;

                if (_connection.State == System.Data.ConnectionState.Open)
                {
                    await using var cmd = new NpgsqlCommand($"UNLISTEN {Channel}", _connection);
                    await cmd.ExecuteNonQueryAsync();
                }

                await _connection.CloseAsync();
                await _connection.DisposeAsync();
                _connection = null;
            }

            IsRunning = false;
            _logger.LogInformation("Listener parado");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao parar listener");
            throw;
        }
    }

    private async Task ListenLoop(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && _connection != null)
        {
            try
            {
                await _connection.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro no loop de listening");
                await Task.Delay(5000, cancellationToken);
            }
        }
    }

    private void OnNotification(object? sender, NpgsqlNotificationEventArgs e)
    {
        var message = new NotificationMessage
        {
            Channel = e.Channel,
            Payload = e.Payload,
            ReceivedAt = DateTime.UtcNow
        };

        MessagesReceived.Add(message);
        _logger.LogInformation($"Notificação recebida - Canal: {e.Channel}, Payload: {e.Payload}");
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await StopListeningAsync();
        await base.StopAsync(cancellationToken);
    }
}