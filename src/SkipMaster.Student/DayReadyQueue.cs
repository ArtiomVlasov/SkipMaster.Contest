using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SkipMaster.Domain;

namespace SkipMaster.Student;

public class DayReadyQueue : IAsyncDisposable
{
    private readonly IConnection connection;
    private volatile int currentDay;
    private readonly TaskCompletionSource[] ready = new TaskCompletionSource[SemesterCalendar.Length + 1];

    private DayReadyQueue(IConnection connection)
    {
        this.connection = connection;
        for (int day = 1; day <= SemesterCalendar.Length; day++)
            ready[day] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public static async Task<DayReadyQueue?> Connect(string? address, string name)
    {
        if (string.IsNullOrEmpty(address))
            return null;

        ConnectionFactory factory = new ConnectionFactory();
        factory.Uri = new Uri(address);
        IConnection connection = await factory.CreateConnectionAsync();
        DayReadyQueue queue = new DayReadyQueue(connection);
        IChannel channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(name, durable: false, exclusive: true, autoDelete: true);

        AsyncEventingBasicConsumer consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (sender, message) =>
        {
            try
            {
                int day = JsonSerializer.Deserialize<int>(message.Body.Span);
                if (day >= 1 && day == queue.currentDay)
                {
                    queue.ready[day].TrySetResult();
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
        return queue;
    }

    public void BeginDay(int day)
    {
        if (day != currentDay + 1 || day > SemesterCalendar.Length)
            throw new InvalidOperationException("Дни должны идти по порядку.");
        if (day > 1 && !ready[day - 1].Task.IsCompletedSuccessfully)
            throw new InvalidOperationException("Предыдущий день ещё не подтверждён.");
        currentDay = day;
    }

    public Task WaitForDay(int day)
    {
        return ready[day].Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    public ValueTask DisposeAsync()
    {
        return connection.DisposeAsync();
    }
}
