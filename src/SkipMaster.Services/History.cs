using SkipMaster.Domain;

namespace SkipMaster.Services;

public class Lesson
{
    public int Day { get; set; }
    public Subject Subject { get; set; }
    public bool Asked { get; set; }
    public bool Expelled { get; set; }
}

public class History
{
    private readonly Dictionary<Subject, bool>[] days = new Dictionary<Subject, bool>[SemesterCalendar.Length + 1];
    private readonly Subject?[] expelledAt = new Subject?[SemesterCalendar.Length + 1];
    private readonly TaskCompletionSource[] ready = new TaskCompletionSource[SemesterCalendar.Length + 1];

    public History()
    {
        for (int day = 0; day <= SemesterCalendar.Length; day++)
        {
            days[day] = new Dictionary<Subject, bool>();
            ready[day] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        foreach (Subject subject in Subjects.All)
            days[0][subject] = false;
        ready[0].SetResult();
    }

    public bool Save(Lesson lesson, out bool dayCompleted)
    {
        dayCompleted = false;
        if (lesson.Day < 1 || lesson.Day > SemesterCalendar.Length || !Enum.IsDefined(lesson.Subject))
            return false;
        if (lesson.Expelled && !lesson.Asked)
            return false;

        Dictionary<Subject, bool> results = days[lesson.Day];
        lock (results)
        {
            Subject? last = expelledAt[lesson.Day];
            if (last.HasValue && lesson.Subject > last.Value)
                return false;
            if (results.TryGetValue(lesson.Subject, out bool previous))
                return previous == lesson.Asked && lesson.Expelled == (lesson.Subject == last);

            if (lesson.Expelled)
                expelledAt[lesson.Day] = lesson.Subject;
            results.Add(lesson.Subject, lesson.Asked);
            foreach (Subject subject in Subjects.All)
            {
                if (!results.ContainsKey(subject))
                    return true;
                if (subject == expelledAt[lesson.Day])
                    break;
            }
            ready[lesson.Day].SetResult();
            dayCompleted = true;
            return true;
        }
    }

    public Task WaitForDay(int day, CancellationToken token)
    {
        return ready[day].Task.WaitAsync(TimeSpan.FromSeconds(10), token);
    }

    public async Task<bool?> WasAsked(int day, Subject subject, CancellationToken token)
    {
        await WaitForDay(day, token);
        if (days[day].TryGetValue(subject, out bool asked))
            return asked;
        return null;
    }
}
