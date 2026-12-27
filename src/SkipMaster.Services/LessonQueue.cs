using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace SkipMaster.Services;

public class LessonQueue
{
    private readonly IConnection connection;
    private readonly IChannel channel;
    private readonly string name;
    private readonly SemaphoreSlim publisher = new SemaphoreSlim(1, 1);

    private LessonQueue(string name, IConnection connection, IChannel channel)
    {
        this.name = name;
        this.connection = connection;
        this.channel = channel;
    }

    public static async Task<LessonQueue> Connect(string address, string name)
    {
        ConnectionFactory factory = new ConnectionFactory();
        factory.Uri = new Uri(address);
        IConnection connection = await factory.CreateConnectionAsync();
        CreateChannelOptions options = new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
        IChannel channel = await connection.CreateChannelAsync(options);
        return new LessonQueue(name, connection, channel);
    }

    public async Task Close()
    {
        await channel.DisposeAsync();
        await connection.DisposeAsync();
    }

    public async Task Publish(Lesson lesson, CancellationToken token)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(lesson);
        await publisher.WaitAsync(token);
        try
        {
            await channel.BasicPublishAsync("", name, mandatory: true, body: body, cancellationToken: token);
        }
        finally
        {
            publisher.Release();
        }
    }

    public async Task Listen(History history)
    {
        await channel.QueueDeclareAsync(name, durable: false, exclusive: false, autoDelete: true);
        AsyncEventingBasicConsumer consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (sender, message) =>
        {
            try
            {
                Lesson? lesson = JsonSerializer.Deserialize<Lesson>(message.Body.Span);
                if (lesson != null && history.Save(lesson, out bool dayCompleted))
                {
                    if (dayCompleted)
                    {
                        byte[] day = JsonSerializer.SerializeToUtf8Bytes(lesson.Day);
                        await channel.BasicPublishAsync("", name + ".ready", mandatory: true, body: day);
                    }
                    await channel.BasicAckAsync(message.DeliveryTag, multiple: false);
                    return;
                }
            }
            catch (JsonException error)
            {
                Console.Error.WriteLine(error.Message);
            }

            await channel.BasicRejectAsync(message.DeliveryTag, requeue: false);
        };
        await channel.BasicConsumeAsync(name, autoAck: false, consumer: consumer);
    }
}
