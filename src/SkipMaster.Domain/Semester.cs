namespace SkipMaster.Domain;

public interface IDean
{
    DayVerdict Review(DayDecision decision, DayJournal askedToday);
}

public class Dean : IDean
{
    public DayVerdict Review(DayDecision decision, DayJournal askedToday)
    {
        DayLessons lessons = new DayLessons();
        bool expelled = false;

        foreach (Subject subject in Subjects.All)
        {
            bool asked = askedToday.WasAsked(subject);

            if (!decision.GoesTo(subject))
            {
                lessons.Set(subject, LessonResult.Skipped);
                if (asked)
                    expelled = true;
            }
            else if (asked)
                lessons.Set(subject, LessonResult.AttendedAsked);
            else
                lessons.Set(subject, LessonResult.AttendedNotAsked);
        }

        return new DayVerdict(lessons, expelled);
    }
}

public interface ISemester
{
    int Number { get; }

    int Day { get; }

    int TotalPleasure { get; }

    int Skips { get; }

    double AveragePerDay { get; }

    bool Expelled { get; }

    bool IsFinished { get; }

    IFaculty Faculty { get; }

    void StartNewSemester();

    void RestoreDay(int day, DayJournal yesterday);

    DayOutcome SimulateDay();
}

public class Semester : ISemester
{
    private IFaculty faculty;
    private IStudent student;
    private IDean dean;
    private IRandomSource random;
    private DayJournal yesterday = DayJournal.Empty();

    public Semester(IFaculty faculty, IStudent student, IDean dean, IRandomSource random)
    {
        this.faculty = faculty;
        this.student = student;
        this.dean = dean;
        this.random = random;
        Number = 1;
    }

    public int Number { get; private set; }
    public int Day { get; private set; }

    public int TotalPleasure
    {
        get { return student.TotalPleasure; }
    }

    public int Skips
    {
        get { return student.Skips; }
    }

    public double AveragePerDay
    {
        get { return student.AveragePerDay; }
    }

    public bool Expelled
    {
        get { return student.Expelled; }
    }

    public bool IsFinished
    {
        get { return Expelled || Day >= SemesterCalendar.Length; }
    }

    public IFaculty Faculty
    {
        get { return faculty; }
    }

    public void StartNewSemester()
    {
        if (Day > 0)
            Number++;
        Day = 0;
        yesterday = DayJournal.Empty();
        random.StartDay(0);
        faculty.StartNewSemester();
        student.StartNewSemester();
    }

    public void RestoreDay(int day, DayJournal yesterdayJournal)
    {
        Day = day;
        yesterday = yesterdayJournal;
    }

    public DayOutcome SimulateDay()
    {
        if (IsFinished)
            throw new InvalidOperationException("Семестр закончен, новые дни не обрабатываются.");

        int day = Day + 1;
        random.StartDay(day);

        DayDecision decision = student.Decide();
        DayJournal askedToday = faculty.AskToday(yesterday);
        DayVerdict verdict = dean.Review(decision, askedToday);

        Day = day;
        yesterday = askedToday;

        if (verdict.Expelled)
            student.Expel();
        else
            student.SurviveDay(verdict.Lessons);

        return new DayOutcome(Number, Day, decision, askedToday, verdict.Lessons,
            student.TotalPleasure, student.Skips, student.AveragePerDay,
            student.Expelled, !student.Expelled && Day >= SemesterCalendar.Length);
    }
}
