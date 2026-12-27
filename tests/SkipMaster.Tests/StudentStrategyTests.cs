using NUnit.Framework;
using SkipMaster.Domain;

namespace SkipMaster.Tests;

public class StudentStrategyTests
{
    [Test]
    public void EmptyHistory_StudentAttendsEverything()
    {
        BayesianStudent student = new BayesianStudent();

        DayDecision decision = student.Decide();

        foreach (Subject subject in Subjects.All)
            Assert.That(decision.GoesTo(subject), Is.True, Subjects.Name(subject));
    }

    [Test]
    public void TwoQuietDays_StudentIsStillCareful()
    {
        BayesianStudent student = new BayesianStudent();
        Live(student, 2);

        DayDecision decision = student.Decide();

        Assert.That(decision.SkipCount, Is.EqualTo(0));
    }

    [Test]
    public void LongQuietHistory_StudentSkipsEverything()
    {
        BayesianStudent student = new BayesianStudent();
        Live(student, 20);

        DayDecision decision = student.Decide();

        Assert.That(decision.SkipCount, Is.EqualTo(Subjects.Count));
    }//TODO какая то зрень написать попонятнее

    [Test]
    public void AlwaysAskedHistory_StudentAttendsEverything()
    {
        BayesianStudent student = new BayesianStudent();
        for (int day = 0; day < 20; day++)
            student.SurviveDay(Days.AttendedWithAsked(Subjects.All));

        DayDecision decision = student.Decide();

        Assert.That(decision.SkipCount, Is.EqualTo(0));
    }

    [Test]
    public void MixedHistory_DecisionIsMadePerSubject()
    {
        Subject[] loudSubjects = [Subject.Programming, Subject.Physics, Subject.English];
        Subject[] quietSubjects = [Subject.Calculus, Subject.LinearAlgebra, Subject.DiscreteMath];

        BayesianStudent student = new BayesianStudent();
        for (int day = 0; day < 20; day++) //20 в константу вынести
            student.SurviveDay(Days.AttendedWithAsked(loudSubjects));

        DayDecision decision = student.Decide();

        foreach (Subject subject in quietSubjects)
            Assert.That(decision.GoesTo(subject), Is.False, Subjects.Name(subject));

        foreach (Subject subject in loudSubjects)
            Assert.That(decision.GoesTo(subject), Is.True, Subjects.Name(subject));
    }

    [Test]
    public void SameHistory_GivesSameDecision()
    {
        BayesianStudent first = new BayesianStudent();
        BayesianStudent second = new BayesianStudent();

        for (int day = 0; day < 15; day++)
        {
            DayLessons lessons = Days.AttendedWithAsked(Subject.English);
            first.SurviveDay(lessons);
            second.SurviveDay(lessons);
        }

        DayDecision firstDecision = first.Decide();
        DayDecision secondDecision = second.Decide();

        foreach (Subject subject in Subjects.All)
            Assert.That(firstDecision.GoesTo(subject), Is.EqualTo(secondDecision.GoesTo(subject)));
    }

    [Test]
    public void SurvivedDays_AddPleasureForPieAndSkips()
    {
        BayesianStudent student = new BayesianStudent();

        DayLessons lessons = Days.AttendedWithAsked();
        lessons.Set(Subject.Physics, LessonResult.Skipped);
        lessons.Set(Subject.English, LessonResult.Skipped);
        student.SurviveDay(lessons);

        Assert.That(student.TotalPleasure, Is.EqualTo(3));
        Assert.That(student.Skips, Is.EqualTo(2));
        Assert.That(student.AveragePerDay, Is.EqualTo(3));
    }

    [Test]
    public void Expel_WipesAllPleasure()
    {
        BayesianStudent student = new BayesianStudent();
        Live(student, 10);
        Assert.That(student.TotalPleasure, Is.GreaterThan(0));

        student.Expel();

        Assert.That(student.Expelled, Is.True);
        Assert.That(student.TotalPleasure, Is.EqualTo(0));
    }

    [Test]
    public void StartNewSemester_ForgetsHistory()
    {
        BayesianStudent student = new BayesianStudent();
        Live(student, 20);
        Assert.That(student.Decide().SkipCount, Is.EqualTo(Subjects.Count));

        student.StartNewSemester();

        Assert.That(student.TotalPleasure, Is.EqualTo(0));
        Assert.That(student.DaysLived, Is.EqualTo(0));
        Assert.That(student.Decide().SkipCount, Is.EqualTo(0));
    }

    private static void Live(BayesianStudent student, int days)
    {
        for (int day = 0; day < days; day++)
            student.SurviveDay(Days.AttendedWithAsked());
    }
}
