using NUnit.Framework;
using SkipMaster.Domain;

namespace SkipMaster.Tests;

public class TeacherRuleTests
{
    [Test]
    public void Coin_TakesEveryAnswerFromRandomSource()
    {
        QueuedRandomSource random = new QueuedRandomSource();
        random.EnqueueCoins(true, false, true);
        TeacherRule rule = new TeacherRule(RuleKind.Coin, Subject.Calculus, Subject.Physics);

        Assert.That(rule.WillAsk(Days.QuietDay(), random), Is.True);
        Assert.That(rule.WillAsk(Days.LoudDay(), random), Is.False);
        Assert.That(rule.WillAsk(Days.QuietDay(), random), Is.True);
    }

    [Test]
    public void Echo_AsksWhenSubjectAWasAskedYesterday()
    {
        TeacherRule rule = new TeacherRule(RuleKind.Echo, Subject.Calculus, Subject.Physics);
        QueuedRandomSource random = new QueuedRandomSource();

        Assert.That(rule.WillAsk(Days.Journal(Subject.Calculus), random), Is.True);
        Assert.That(rule.WillAsk(Days.Journal(Subject.Physics), random), Is.False);
        Assert.That(rule.WillAsk(Days.QuietDay(), random), Is.False);
    }

    [Test]
    public void Echo_IgnoresEveryOtherSubject()
    {
        TeacherRule rule = new TeacherRule(RuleKind.Echo, Subject.English, Subject.Physics);
        QueuedRandomSource random = new QueuedRandomSource();

        DayJournal everyoneButEnglish = Days.Journal(Subject.Calculus, Subject.LinearAlgebra,
            Subject.DiscreteMath, Subject.Programming, Subject.Physics);

        Assert.That(rule.WillAsk(everyoneButEnglish, random), Is.False);
    }

    [TestCase(false, false, false)]
    [TestCase(true, false, true)]
    [TestCase(false, true, true)]
    [TestCase(true, true, false)]
    public void Xor_AsksWhenExactlyOneOfTwoSubjectsWasAsked(bool askedA, bool askedB, bool expected)
    {
        TeacherRule rule = new TeacherRule(RuleKind.Xor, Subject.Calculus, Subject.Physics);
        QueuedRandomSource random = new QueuedRandomSource();

        DayJournal yesterday = DayJournal.Empty();
        yesterday.SetAsked(Subject.Calculus, askedA);
        yesterday.SetAsked(Subject.Physics, askedB);

        Assert.That(rule.WillAsk(yesterday, random), Is.EqualTo(expected));
    }

    [Test]
    public void DeterministicRules_StaySilentOnTheFirstDay()
    {
        QueuedRandomSource random = new QueuedRandomSource();
        DayJournal beforeSemester = DayJournal.Empty();

        foreach (Subject a in Subjects.All)
        {
            TeacherRule echo = new TeacherRule(RuleKind.Echo, a, Subject.English);
            Assert.That(echo.WillAsk(beforeSemester, random), Is.False);

            foreach (Subject b in Subjects.All)
            {
                if (a == b)
                    continue;
                TeacherRule xor = new TeacherRule(RuleKind.Xor, a, b);
                Assert.That(xor.WillAsk(beforeSemester, random), Is.False);
            }
        }
    }

    [Test]
    public void Factory_ReadsKindThenSubjectAThenSubjectB()
    {
        QueuedRandomSource random = new QueuedRandomSource();
        random.EnqueueNumbers(1, 2, 5);

        TeacherRule rule = TeacherRuleFactory.Create(random);

        Assert.That(rule.Kind, Is.EqualTo(RuleKind.Echo));
        Assert.That(rule.A, Is.EqualTo(Subject.DiscreteMath));
        Assert.That(rule.B, Is.EqualTo(Subject.English));
    }

    [Test]
    public void Factory_DrawsSubjectBAgainWhenItRepeatsSubjectA()
    {
        QueuedRandomSource random = new QueuedRandomSource();
        random.EnqueueNumbers(2, 3, 3, 3, 0);

        TeacherRule rule = TeacherRuleFactory.Create(random);

        Assert.That(rule.Kind, Is.EqualTo(RuleKind.Xor));
        Assert.That(rule.A, Is.EqualTo(Subject.Programming));
        Assert.That(rule.B, Is.EqualTo(Subject.Calculus));
    }

    [Test]
    public void Factory_MakesOneRulePerSubject()
    {
        QueuedRandomSource random = new QueuedRandomSource();
        for (int i = 0; i < Subjects.Count; i++)
            random.EnqueueNumbers(0, 0, 1);

        TeacherRule[] rules = TeacherRuleFactory.CreateAll(random);

        Assert.That(rules.Length, Is.EqualTo(Subjects.Count));
    }

    [Test]
    public void Factory_NeverMakesRuleWithEqualSubjects()
    {
        SeededRandomSource random = new SeededRandomSource(1234);

        for (int day = 0; day < 200; day++)
        {
            random.StartDay(day);
            TeacherRule[] rules = TeacherRuleFactory.CreateAll(random);
            foreach (TeacherRule rule in rules)
                Assert.That(rule.A, Is.Not.EqualTo(rule.B));
        }
    }
}
