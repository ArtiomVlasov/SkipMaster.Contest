using NUnit.Framework;
using SkipMaster.Domain;

namespace SkipMaster.Tests;

public class SemesterTests
{
    private StubFaculty faculty;
    private ScriptedStudent student;
    private QueuedRandomSource random;
    private Semester semester;
    private Dean dean = new Dean();

    [SetUp]
    public void SetUp()
    {
        faculty = new StubFaculty();
        student = new ScriptedStudent();
        random = new QueuedRandomSource();
        semester = new Semester(faculty, student, new Dean(), random);
    }

    [Test]
    public void Dean_AttendedAndAsked_IsRecordedAndSafe()
    {
        DayVerdict verdict = dean.Review(Days.Attend(), Days.Journal(Subject.Physics));//TODO Days.Attend() в переменную более читаемую

        Assert.That(verdict.Expelled, Is.False);
        Assert.That(verdict.Lessons.Result(Subject.Physics), Is.EqualTo(LessonResult.AttendedAsked));
    }

    [Test]
    public void Dean_AttendedAndNotAsked_IsRecordedAndSafe()
    {
        DayVerdict verdict = dean.Review(Days.Attend(), Days.QuietDay());

        Assert.That(verdict.Expelled, Is.False);
        Assert.That(verdict.Lessons.Result(Subject.Physics), Is.EqualTo(LessonResult.AttendedNotAsked));
    }

    [Test]
    public void Dean_SkippedAndNotAsked_IsRecordedAndSafe()
    {
        DayVerdict verdict = dean.Review(Days.Skipping(Subject.Physics), Days.QuietDay());

        Assert.That(verdict.Expelled, Is.False);
        Assert.That(verdict.Lessons.Result(Subject.Physics), Is.EqualTo(LessonResult.Skipped));
        Assert.That(verdict.Lessons.SkippedCount, Is.EqualTo(1));
    }

    [Test]
    public void Dean_SkippedAndAsked_MeansExpelled()
    {
        DayVerdict verdict = dean.Review(Days.Skipping(Subject.Physics), Days.Journal(Subject.Physics));

        Assert.That(verdict.Expelled, Is.True);
    }

    [Test]
    public void Dean_OneCaughtSkipIsEnoughToExpel()
    {
        DayVerdict verdict = dean.Review(
            Days.Skipping(Subject.Physics, Subject.English), Days.Journal(Subject.English));

        Assert.That(verdict.Expelled, Is.True);
    }

    [Test]
    public void Dean_SkippedLessonsNeverLookAsked()
    {
        DayVerdict verdict = dean.Review(Days.Skipping(Subject.Calculus), Days.QuietDay());

        Assert.That(verdict.Lessons.ToJournal().WasAsked(Subject.Calculus), Is.False);
    }

    [Test]
    public void AttendedDay_AddsPleasureForThePie()
    {
        student.Plan(Days.Attend());
        faculty.Plan(Days.Journal(Subject.Physics));

        DayOutcome outcome = semester.SimulateDay();

        Assert.That(outcome.Expelled, Is.False);
        Assert.That(outcome.TotalPleasure, Is.EqualTo(1));
        Assert.That(outcome.Lessons.Result(Subject.Physics), Is.EqualTo(LessonResult.AttendedAsked));
    }

    [Test]
    public void SkippedAndNotAsked_AddsPleasureForEverySkip()
    {
        student.Plan(Days.Skipping(Subject.Physics, Subject.English));
        faculty.Plan(Days.QuietDay());

        DayOutcome outcome = semester.SimulateDay();

        Assert.That(outcome.Expelled, Is.False);
        Assert.That(outcome.TotalPleasure, Is.EqualTo(3));
        Assert.That(outcome.SkippedToday, Is.EqualTo(2));
    }

    [Test]
    public void SkippedAndAsked_MeansExpelledAndEverythingLost()
    {
        student.Plan(Days.Attend(), Days.Skipping(Subject.Physics));
        faculty.Plan(Days.QuietDay(), Days.Journal(Subject.Physics));

        semester.SimulateDay();
        DayOutcome outcome = semester.SimulateDay();

        Assert.That(outcome.Expelled, Is.True);
        Assert.That(outcome.TotalPleasure, Is.EqualTo(0));
        Assert.That(semester.TotalPleasure, Is.EqualTo(0));
    }

    [Test]
    public void AfterExpulsion_NoMoreDaysAreSimulated()
    {
        student.Plan(Days.Skipping(Subject.Physics));
        faculty.Plan(Days.Journal(Subject.Physics));

        semester.SimulateDay();

        Assert.That(semester.IsFinished, Is.True);
        Assert.Throws<InvalidOperationException>(() => semester.SimulateDay());
        Assert.That(student.Remembered.Count, Is.EqualTo(0));
    }

    [Test]
    public void FirstDay_TeachersSeeNobodyAskedYesterday()
    {
        student.Plan(Days.Attend());
        faculty.Plan(Days.QuietDay());

        semester.SimulateDay();

        DayJournal seen = faculty.SeenYesterday[0];
        foreach (Subject subject in Subjects.All)
            Assert.That(seen.WasAsked(subject), Is.False);
    }

    [Test]
    public void SecondDay_TeachersSeeWhatHappenedYesterday() //ещвщ мб убрать 
    {
        student.Plan(Days.Attend(), Days.Attend());
        faculty.Plan(Days.Journal(Subject.Calculus, Subject.English), Days.QuietDay());

        semester.SimulateDay();
        semester.SimulateDay();

        DayJournal seen = faculty.SeenYesterday[1];
        Assert.That(seen.WasAsked(Subject.Calculus), Is.True);
        Assert.That(seen.WasAsked(Subject.English), Is.True);
        Assert.That(seen.WasAsked(Subject.Physics), Is.False);
    }

    [Test]
    public void YesterdayIsTakenFromTeachers_NotFromWhatStudentSaw() // тоже
    {
        student.Plan(Days.Skipping(Subject.Calculus), Days.Attend());
        faculty.Plan(Days.Journal(Subject.English), Days.QuietDay());

        semester.SimulateDay();
        semester.SimulateDay();

        Assert.That(faculty.SeenYesterday[1].WasAsked(Subject.English), Is.True);
    }

    [Test]
    public void EveryDayGetsItsOwnRandomSeed()
    {
        student.Plan(Days.Attend(), Days.Attend());
        faculty.Plan(Days.QuietDay(), Days.QuietDay());

        semester.SimulateDay();
        semester.SimulateDay();

        Assert.That(random.StartedDays, Is.EqualTo(new List<int> { 1, 2 })); //TODO явно создавать random
    }

    [Test]
    public void StartNewSemester_ResetsEverybody()
    {
        student.Plan(Days.Attend());
        faculty.Plan(Days.QuietDay());
        semester.SimulateDay();

        semester.StartNewSemester();

        Assert.That(semester.Day, Is.EqualTo(0));
        Assert.That(semester.Number, Is.EqualTo(2));
        Assert.That(faculty.NewSemesterCalls, Is.EqualTo(1));
        Assert.That(student.NewSemesterCalls, Is.EqualTo(1));
    }

    [Test]
    public void Semester_EndsAfterHundredDays()
    {
        for (int day = 0; day < SemesterCalendar.Length; day++)
        {
            student.Plan(Days.Attend());
            faculty.Plan(Days.QuietDay());
        }

        for (int day = 0; day < SemesterCalendar.Length; day++)
            semester.SimulateDay();

        Assert.That(semester.IsFinished, Is.True);
        Assert.That(semester.Expelled, Is.False);
        Assert.That(semester.TotalPleasure, Is.EqualTo(SemesterCalendar.Length));
        Assert.Throws<InvalidOperationException>(() => semester.SimulateDay());
    }
}
