using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;

public class MessageConsumerService : BackgroundService
{
    private readonly IConnection _connection;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<MessageConsumerService> _logger;

    private const string QueueName = "notes.events";
    private const string ExchangeName = "notes";

    public MessageConsumerService(
        IConnection connection,
        IServiceProvider serviceProvider,
        ILogger<MessageConsumerService> logger)
    {
        _connection = connection;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

            // Объявляем exchange и очередь
            await channel.ExchangeDeclareAsync(
                exchange: ExchangeName,
                type: ExchangeType.Fanout,
                durable: true,
                cancellationToken: stoppingToken);

            await channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            await channel.QueueBindAsync(
                queue: QueueName,
                exchange: ExchangeName,
                routingKey: string.Empty,
                cancellationToken: stoppingToken);

            var consumer = new NotesEventConsumer(channel, _serviceProvider, _logger);
            await channel.BasicConsumeAsync(
                queue: QueueName,
                autoAck: false,
                consumer: consumer,
                cancellationToken: stoppingToken);

            _logger.LogInformation("Started consuming from queue '{QueueName}'", QueueName);

            // Ожидаем отмены
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Consumer was cancelled.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Consumer failed");
            throw;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Stopping RabbitMQ consumer...");
        await base.StopAsync(cancellationToken);
    }
}

// Вложенный consumer
internal class NotesEventConsumer : IAsyncBasicConsumer
{
    private readonly IChannel _channel;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger _logger;

    public IChannel? Channel => _channel;

    public NotesEventConsumer(IChannel channel, IServiceProvider serviceProvider, ILogger logger)
    {
        _channel = channel;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task HandleBasicDeliverAsync(
        string consumerTag,
        ulong deliveryTag,
        bool redelivered,
        string exchange,
        string routingKey,
        IReadOnlyBasicProperties properties,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken)
    {
        try
        {
            // ВАЖНО: копируем тело сразу (memory safety)
            var json = Encoding.UTF8.GetString(body.ToArray());

            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("EventType", out var eventTypeElem))
            {
                _logger.LogWarning("Missing 'EventType' in message");
                await _channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken);
                return;
            }

            var eventType = eventTypeElem.GetString();
            bool handled = false;

            switch (eventType)
            {
                case "NoteCreated":
                    var created = JsonSerializer.Deserialize<NoteCreatedEvent>(json);
                    if (created != null) await HandleEventAsync(created);
                    handled = true;
                    break;
                case "NoteUpdated":
                    var updated = JsonSerializer.Deserialize<NoteUpdatedEvent>(json);
                    if (updated != null) await HandleEventAsync(updated);
                    handled = true;
                    break;
                case "NoteDeleted":
                    var deleted = JsonSerializer.Deserialize<NoteDeletedEvent>(json);
                    if (deleted != null) await HandleEventAsync(deleted);
                    handled = true;
                    break;
                default:
                    _logger.LogWarning("Unknown event type: {EventType}", eventType);
                    break;
            }

            if (handled)
                await _channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken);
            else
                await _channel.BasicNackAsync(deliveryTag, multiple: false, requeue: false, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing message");
            try
            {
                await _channel.BasicNackAsync(deliveryTag, multiple: false, requeue: false, cancellationToken);
            }
            catch { /* safe to ignore */ }
        }
    }

    private async Task HandleEventAsync<TEvent>(TEvent @event)
    {
        using var scope = _serviceProvider.CreateScope();
        var handler = scope.ServiceProvider.GetService<INoteEventHandler<TEvent>>();
        if (handler != null)
            await handler.HandleAsync(@event);
        else
            _logger.LogWarning("No handler registered for event type: {EventType}", typeof(TEvent).Name);
    }

    // Обязательные методы интерфейса (согласно документации)
    public Task HandleBasicConsumeOkAsync(string consumerTag, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task HandleBasicCancelOkAsync(string consumerTag, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task HandleBasicCancelAsync(string consumerTag, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task HandleChannelShutdownAsync(object channel, ShutdownEventArgs reason) => Task.CompletedTask;
}