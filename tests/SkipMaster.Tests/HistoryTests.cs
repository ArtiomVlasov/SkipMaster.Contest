using SkipMaster.Domain;
using SkipMaster.Services;

namespace SkipMaster.Tests;

public class HistoryTests
{
    [Test]
    public async Task OnlySixDifferentSubjectsCompleteTheDay()
    {
        History history = new History();
        Task<bool?> reading = history.WasAsked(1, Subject.Calculus, CancellationToken.None);
        Lesson lesson = new Lesson { Day = 1, Asked = true };
        bool completed;

        foreach (Subject subject in Subjects.All)
        {
            if (subject == Subject.English)
                continue;
            lesson.Subject = subject;
            Assert.That(history.Save(lesson, out completed), Is.True);
            Assert.That(completed, Is.False);
        }

        Assert.That(history.Save(lesson, out completed), Is.True);
        Assert.That(completed, Is.False);
        Assert.That(reading.IsCompleted, Is.False);

        lesson.Subject = Subject.English;
        Assert.That(history.Save(lesson, out completed), Is.True);
        Assert.That(completed, Is.True);
        Assert.That(await reading, Is.True);

        Assert.That(history.Save(lesson, out completed), Is.True);
        Assert.That(completed, Is.False);
    }

    [Test]
    public async Task ExpulsionOnThirdLessonWaitsForFirstTwoResultsOnly()
    {
        History history = new History();
        Lesson third = new Lesson { Day = 1, Subject = Subject.DiscreteMath, Asked = true, Expelled = true };
        Lesson first = new Lesson { Day = 1, Subject = Subject.Calculus };
        Lesson second = new Lesson { Day = 1, Subject = Subject.LinearAlgebra };
        Task ready = history.WaitForDay(1, CancellationToken.None);

        Assert.That(history.Save(third, out bool completed), Is.True);
        Assert.That(completed, Is.False);
        Assert.That(history.Save(first, out completed), Is.True);
        Assert.That(completed, Is.False);
        Assert.That(ready.IsCompleted, Is.False);

        Assert.That(history.Save(second, out completed), Is.True);
        Assert.That(completed, Is.True);
        await ready;
        Assert.That(await history.WasAsked(1, Subject.DiscreteMath, CancellationToken.None), Is.True);
        Assert.That(await history.WasAsked(1, Subject.English, CancellationToken.None), Is.Null);
        Assert.That(history.Save(third, out completed), Is.True);
        Assert.That(completed, Is.False);
        Assert.That(history.Save(new Lesson { Day = 1, Subject = Subject.Physics }, out completed), Is.False);
    }
}
