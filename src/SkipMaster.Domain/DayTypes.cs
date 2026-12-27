namespace SkipMaster.Domain;

public class DayJournal
{
    private Dictionary<Subject, bool> asked = new Dictionary<Subject, bool>();

    public DayJournal()
    {
        foreach (Subject subject in Subjects.All)
            asked[subject] = false;
    }

    public static DayJournal Empty()
    {
        return new DayJournal();
    }

    public void SetAsked(Subject subject, bool value)
    {
        asked[subject] = value;
    }

    public bool WasAsked(Subject subject)
    {
        return asked[subject];
    }
}

public class DayDecision
{
    private Dictionary<Subject, bool> goes = new Dictionary<Subject, bool>();

    public DayDecision()
    {
        foreach (Subject subject in Subjects.All)
            goes[subject] = true;
    }

    public static DayDecision AttendAll()
    {
        return new DayDecision();
    }

    public void Skip(Subject subject)
    {
        goes[subject] = false;
    }

    public bool GoesTo(Subject subject)
    {
        return goes[subject];
    }

    public int SkipCount
    {
        get
        {
            int count = 0;
            foreach (Subject subject in Subjects.All)
            {
                if (!goes[subject])
                    count++;
            }
            return count;
        }
    }
}

public class DayLessons
{
    private Dictionary<Subject, LessonResult> results = new Dictionary<Subject, LessonResult>();

    public DayLessons()
    {
        foreach (Subject subject in Subjects.All)
            results[subject] = LessonResult.AttendedNotAsked;
    }

    public void Set(Subject subject, LessonResult result)
    {
        results[subject] = result;
    }

    public LessonResult Result(Subject subject)
    {
        return results[subject];
    }

    public bool Attended(Subject subject)
    {
        return results[subject] != LessonResult.Skipped;
    }

    public int SkippedCount
    {
        get
        {
            int count = 0;
            foreach (Subject subject in Subjects.All)
            {
                if (results[subject] == LessonResult.Skipped)
                    count++;
            }
            return count;
        }
    }

    public DayJournal ToJournal()
    {
        DayJournal journal = DayJournal.Empty();
        foreach (Subject subject in Subjects.All)
            journal.SetAsked(subject, results[subject] == LessonResult.AttendedAsked);
        return journal;
    }
}

public class DayVerdict
{
    public DayVerdict(DayLessons lessons, bool expelled)
    {
        Lessons = lessons;
        Expelled = expelled;
    }

    public DayLessons Lessons { get; }
    public bool Expelled { get; }
}

public class DayOutcome
{
    public DayOutcome(int semesterNumber, int day, DayDecision decision, DayJournal asked,
        DayLessons lessons, int totalPleasure, int skips, double averagePerDay,
        bool expelled, bool semesterFinished)
    {
        SemesterNumber = semesterNumber;
        Day = day;
        Decision = decision;
        Asked = asked;
        Lessons = lessons;
        TotalPleasure = totalPleasure;
        Skips = skips;
        AveragePerDay = averagePerDay;
        Expelled = expelled;
        SemesterFinished = semesterFinished;
    }

    public int SemesterNumber { get; }
    public int Day { get; }
    public DayDecision Decision { get; }
    public DayJournal Asked { get; }
    public DayLessons Lessons { get; }
    public int TotalPleasure { get; }
    public int Skips { get; }
    public double AveragePerDay { get; }
    public bool Expelled { get; }
    public bool SemesterFinished { get; }

    public int SkippedToday
    {
        get { return Decision.SkipCount; }
    }

    public int GainedToday
    {
        get { return Expelled ? 0 : 1 + Decision.SkipCount; }
    }
}
