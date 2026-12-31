using System.Text.Json;
using EduSubmit.Contracts;
using RabbitMQ.Client;

// Gửi công việc chấm bài vào hàng đợi (vai trò Producer).
public sealed class RabbitMqPublisher(IConfiguration configuration) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1); // channel không an toàn khi dùng đồng thời
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(GradingJobMessage message)
    {
        await _lock.WaitAsync();
        try
        {
            var channel = await GetChannelAsync();
            var body = JsonSerializer.SerializeToUtf8Bytes(message);

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: MessagingNames.GradingQueue,
                mandatory: true,
                basicProperties: new BasicProperties { Persistent = true }, // lưu thông điệp xuống đĩa
                body: body);
        }
        finally
        {
            _lock.Release();
        }
    }

    // Chỉ kết nối ở lần gửi đầu tiên, các lần sau dùng lại.
    private async Task<IChannel> GetChannelAsync()
    {
        if (_channel is { IsOpen: true }) return _channel;

        var uri = configuration["RabbitMq:Uri"]
            ?? throw new InvalidOperationException("Thiếu cấu hình RabbitMq:Uri.");

        if (_connection is not { IsOpen: true })
            _connection = await new ConnectionFactory { Uri = new Uri(uri) }.CreateConnectionAsync();

        // Bật xác nhận từ broker để biết chắc thông điệp đã được nhận.
        _channel = await _connection.CreateChannelAsync(new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true));

        await _channel.QueueDeclareAsync(
            queue: MessagingNames.GradingQueue,
            durable: true, exclusive: false, autoDelete: false);

        return _channel;
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null) await _channel.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
    }
}