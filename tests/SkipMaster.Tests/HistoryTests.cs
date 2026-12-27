using SkipMaster.Domain;
using SkipMaster.Services;

namespace SkipMaster.Tests;

public class HistoryTests
{
    [Test]
    public async Task OnlySixDifferentSubjectsCompleteTheDay()
    {
        History history = new History();
        Task<bool> reading = history.WasAsked(1, Subject.Calculus, CancellationToken.None);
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
}
