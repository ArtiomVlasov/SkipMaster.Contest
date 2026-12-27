using SkipMaster.Domain;

namespace SkipMaster.Services;

public class Teacher
{
    private readonly SeededRandomSource random = new SeededRandomSource(Random.Shared.Next());
    private readonly TeacherRule rule;

    public Teacher()
    {
        rule = TeacherRuleFactory.Create(random);
    }

    public async Task<bool> Ask(int day, HttpClient history, CancellationToken token)
    {
        DayJournal yesterday = DayJournal.Empty();
        if (rule.Kind != RuleKind.Coin)
        {
            bool a = await history.GetFromJsonAsync<bool>($"/days/{day - 1}/{rule.A}", token);
            yesterday.SetAsked(rule.A, a);
        }
        if (rule.Kind == RuleKind.Xor)
        {
            bool b = await history.GetFromJsonAsync<bool>($"/days/{day - 1}/{rule.B}", token);
            yesterday.SetAsked(rule.B, b);
        }

        lock (random)
        {
            random.StartDay(day);
            return rule.WillAsk(yesterday, random);
        }
    }
}
