using SkipMaster.Domain;
using SkipMaster.Services;

bool isHistory = args.Length == 1 && args[0] == "history";
Subject subject = Subject.Calculus;
if (!isHistory && (args.Length != 2 || args[0] != "teacher" ||
    !Enum.TryParse(args[1], out subject) || !Enum.IsDefined(subject)))
{
    Console.Error.WriteLine("Запуск: history или teacher <предмет 0–5>");
    return 1;
}

int historyPort = int.Parse(Environment.GetEnvironmentVariable("SKIPMASTER_PORT") ?? "5180");
int port = isHistory ? historyPort : historyPort + 1 + (int)subject;
bool inDocker = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";
string session = Environment.GetEnvironmentVariable("SKIPMASTER_SESSION") ?? "local";
string? broker = Environment.GetEnvironmentVariable("SKIPMASTER_RABBITMQ");
WebApplicationBuilder builder = WebApplication.CreateBuilder();
builder.Logging.SetMinimumLevel(LogLevel.Warning);
WebApplication app = builder.Build();
app.MapGet("/health", () => Results.Text(session));

LessonQueue? queue = null;
if (!string.IsNullOrEmpty(broker))
    queue = await LessonQueue.Connect(broker, "skipmaster." + session);

using HttpClient historyClient = new HttpClient();
if (inDocker)
    historyClient.BaseAddress = new Uri("http://history:8080");
else
    historyClient.BaseAddress = new Uri($"http://127.0.0.1:{historyPort}");

if (isHistory)
{
    History history = new History();
    if (queue == null)
    {
        app.MapPost("/lessons", (Lesson lesson) =>
        {
            if (!history.Save(lesson, out _))
                return Results.BadRequest();
            return Results.NoContent();
        });
    }
    else
    {
        await queue.Listen(history);
    }

    app.Use(async (context, next) =>
    {
        try
        {
            await next();
        }
        catch (TimeoutException)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsync("Получены не все результаты за день.");
        }
    });

    app.MapGet("/days/{day:int}/ready", async (int day, CancellationToken token) =>
    {
        if (day < 0 || day > SemesterCalendar.Length)
            return Results.BadRequest();
        await history.WaitForDay(day, token);
        return Results.NoContent();
    });

    app.MapGet("/days/{day:int}/{course}", async (int day, Subject course, CancellationToken token) =>
    {
        if (day < 0 || day > SemesterCalendar.Length || !Enum.IsDefined(course))
            return Results.BadRequest();
        bool? asked = await history.WasAsked(day, course, token);
        if (asked == null)
            return Results.NotFound();
        return Results.Ok(asked.Value);
    });
}
else
{
    Teacher teacher = new Teacher();
    app.MapPost("/lessons/{day:int}", async (int day, bool attended, CancellationToken token) =>
    {
        if (day < 1 || day > SemesterCalendar.Length)
            return Results.BadRequest();

        bool asked = await teacher.Ask(day, historyClient, token);
        bool expelled = !attended && asked;
        Lesson lesson = new Lesson();
        lesson.Day = day;
        lesson.Subject = subject;
        lesson.Asked = asked;
        if (queue == null)
        {
            using HttpResponseMessage response = await historyClient.PostAsJsonAsync("/lessons", lesson, token);
            response.EnsureSuccessStatusCode();
        }
        else
        {
            lesson.Expelled = expelled;
            await queue.Publish(lesson, token);
        }

        return Results.Ok(new { asked, expelled });
    });
}

try
{
    if (inDocker)
        await app.RunAsync("http://0.0.0.0:8080");
    else
        await app.RunAsync($"http://127.0.0.1:{port}");
}
finally
{
    if (queue != null)
        await queue.Close();
}
return 0;
