using SkipMaster.Domain;

namespace SkipMaster.Tests;

public class QueuedRandomSource : IRandomSource
{
    private Queue<int> numbers = new Queue<int>();
    private Queue<bool> coins = new Queue<bool>();

    public List<int> StartedDays { get; } = new List<int>();
    public List<int> UsedSeeds { get; } = new List<int>();

    public void EnqueueNumbers(params int[] values)
    {
        foreach (int value in values)
            numbers.Enqueue(value);
    }

    public void EnqueueCoins(params bool[] values)
    {
        foreach (bool value in values)
            coins.Enqueue(value);
    }

    public void UseSeed(int seed)
    {
        UsedSeeds.Add(seed);
    }

    public void StartDay(int day)
    {
        StartedDays.Add(day);
    }

    public int Next(int maxExclusive)
    {
        if (numbers.Count == 0)
            throw new InvalidOperationException("Тест не подготовил число для Next.");
        return numbers.Dequeue();
    }

    public bool NextBool()
    {
        if (coins.Count == 0)
            throw new InvalidOperationException("Тест не подготовил значение для NextBool.");
        return coins.Dequeue();
    }
}

public class StubFaculty : IFaculty
{
    private Queue<DayJournal> plannedDays = new Queue<DayJournal>();

    public List<DayJournal> SeenYesterday { get; } = new List<DayJournal>();
    public int NewSemesterCalls { get; private set; }

    public void Plan(params DayJournal[] days)
    {
        foreach (DayJournal day in days)
            plannedDays.Enqueue(day);
    }

    public IReadOnlyList<TeacherRule> Rules { get; } = new List<TeacherRule>();

    public void StartNewSemester()
    {
        NewSemesterCalls++;
    }

    public void UseRules(IReadOnlyList<TeacherRule> rules)
    {
    }

    public DayJournal AskToday(DayJournal yesterday)
    {
        SeenYesterday.Add(yesterday);
        if (plannedDays.Count == 0)
            throw new InvalidOperationException("Тест не подготовил день для AskToday.");
        return plannedDays.Dequeue();
    }

    public string Describe(Subject subject)
    {
        return "заглушка";
    }
}

public class ScriptedStudent : IStudent
{
    private Queue<DayDecision> plannedDecisions = new Queue<DayDecision>();
    private PleasureLedger ledger = new PleasureLedger();

    public List<DayLessons> Remembered { get; } = new List<DayLessons>();
    public int NewSemesterCalls { get; private set; }

    public void Plan(params DayDecision[] decisions)
    {
        foreach (DayDecision decision in decisions)
            plannedDecisions.Enqueue(decision);
    }

    public int TotalPleasure
    {
        get { return ledger.TotalPleasure; }
    }

    public int Skips
    {
        get { return ledger.Skips; }
    }

    public int DaysLived
    {
        get { return Remembered.Count; }
    }

    public bool Expelled
    {
        get { return ledger.Expelled; }
    }

    public double AveragePerDay
    {
        get { return ledger.AveragePerDay; }
    }

    public void StartNewSemester()
    {
        NewSemesterCalls++;
        Remembered.Clear();
        ledger.Reset();
    }

    public DayDecision Decide()
    {
        if (plannedDecisions.Count == 0)
            throw new InvalidOperationException("Тест не подготовил решение для Decide.");
        return plannedDecisions.Dequeue();
    }

    public void SurviveDay(DayLessons lessons)
    {
        Remembered.Add(lessons);
        ledger.AddDay(lessons.SkippedCount);
    }

    public void Expel()
    {
        ledger.Expel();
    }
}

public static class Days
{
    public static DayJournal Journal(params Subject[] askedSubjects)
    {
        DayJournal journal = DayJournal.Empty();
        foreach (Subject subject in askedSubjects)
            journal.SetAsked(subject, true);
        return journal;
    }

    public static DayJournal QuietDay()
    {
        return DayJournal.Empty();
    }

    public static DayJournal LoudDay()
    {
        return Journal(Subjects.All);
    }

    public static DayDecision Attend()
    {
        return DayDecision.AttendAll();
    }

    public static DayDecision Skipping(params Subject[] skippedSubjects)
    {
        DayDecision decision = DayDecision.AttendAll();
        foreach (Subject subject in skippedSubjects)
            decision.Skip(subject);
        return decision;
    }

    public static DayLessons AttendedWithAsked(params Subject[] askedSubjects)
    {
        DayLessons lessons = new DayLessons();
        foreach (Subject subject in Subjects.All)
            lessons.Set(subject, LessonResult.AttendedNotAsked);
        foreach (Subject subject in askedSubjects)
            lessons.Set(subject, LessonResult.AttendedAsked);
        return lessons;
    }
}
