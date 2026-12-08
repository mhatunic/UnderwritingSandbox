using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public sealed class BindRabbitMqConnection(IOptions<BindRabbitMqOptions> options) : IAsyncDisposable
{
    private readonly SemaphoreSlim _connectionLock = new(1);
    private IConnection? _connection;

    public async Task<IConnection> GetAsync(CancellationToken cancellationToken)
    {
        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
                return _connection;

            if (_connection is not null)
                await _connection.DisposeAsync();

            var settings = options.Value;
            var factory = new ConnectionFactory
            {
                HostName = settings.HostName,
                Port = settings.Port,
                UserName = settings.UserName,
                Password = settings.Password,
                ClientProvidedName = "underwriting-bind",
                AutomaticRecoveryEnabled = false
            };
            _connection = await factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();

        _connectionLock.Dispose();
    }
}
