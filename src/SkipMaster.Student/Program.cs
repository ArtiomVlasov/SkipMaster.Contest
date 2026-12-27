using System.Net.Http.Json;
using SkipMaster.Domain;
using SkipMaster.Student;

int historyPort = int.Parse(Environment.GetEnvironmentVariable("SKIPMASTER_PORT") ?? "5180");
bool inDocker = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true";
string historyUrl = inDocker ? "http://history:8080" : $"http://127.0.0.1:{historyPort}";
string? broker = Environment.GetEnvironmentVariable("SKIPMASTER_RABBITMQ");
string session = Environment.GetEnvironmentVariable("SKIPMASTER_SESSION") ?? "local";
await using DayReadyQueue? readyQueue = await DayReadyQueue.Connect(broker, "skipmaster." + session + ".ready");
using HttpClient client = new HttpClient();
client.Timeout = TimeSpan.FromSeconds(20);
BayesianStudent student = new BayesianStudent();
Dean dean = new Dean();
student.StartNewSemester();

for (int day = 1; day <= SemesterCalendar.Length; day++)
{
    DayDecision decision = student.Decide();
    DayJournal askedToday = DayJournal.Empty();
    if (readyQueue != null)
        readyQueue.BeginDay(day);

    foreach (Subject subject in Subjects.All)
    {
        int port = historyPort + 1 + (int)subject;
        bool attended = decision.GoesTo(subject);
        string teacherUrl = inDocker ? $"http://teacher-{(int)subject}:8080" : $"http://127.0.0.1:{port}";
        string url = $"{teacherUrl}/lessons/{day}?attended={attended}";
        using HttpResponseMessage response = await client.PostAsync(url, null);
        response.EnsureSuccessStatusCode();
        TeacherAnswer? answer = await response.Content.ReadFromJsonAsync<TeacherAnswer>();
        if (answer == null)
            throw new InvalidOperationException("Преподаватель не вернул результат пары.");
        askedToday.SetAsked(subject, answer.Asked);
        if (readyQueue != null && answer.Expelled)
            break;
    }

    if (readyQueue == null)
    {
        using HttpResponseMessage ready = await client.GetAsync($"{historyUrl}/days/{day}/ready");
        ready.EnsureSuccessStatusCode();
    }
    else
    {
        await readyQueue.WaitForDay(day);
    }

    DayVerdict verdict = dean.Review(decision, askedToday);
    if (verdict.Expelled)
    {
        student.Expel();
        Console.WriteLine($"День {day}. Студент вылетел, удовольствие обнулено.");
        break;
    }

    student.SurviveDay(verdict.Lessons);
    Console.WriteLine($"День {day}. Прогулов {decision.SkipCount}, всего {student.TotalPleasure}, среднее {student.AveragePerDay:F2}");
}

Console.WriteLine($"Общее удовольствие за семестр: {student.TotalPleasure}");
Console.WriteLine($"Среднее удовольствие в день: {student.AveragePerDay:F2}");
return 0;

class TeacherAnswer
{
    public bool Asked { get; set; }
    public bool Expelled { get; set; }
}
