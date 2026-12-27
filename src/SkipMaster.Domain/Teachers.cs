namespace SkipMaster.Domain;

public class TeacherRule
{
    public TeacherRule(RuleKind kind, Subject a, Subject b)
    {
        Kind = kind;
        A = a;
        B = b;
    }

    public RuleKind Kind { get; }
    public Subject A { get; }
    public Subject B { get; }

    public bool WillAsk(DayJournal yesterday, IRandomSource random)
    {
        if (Kind == RuleKind.Coin)
            return random.NextBool();
        if (Kind == RuleKind.Echo)
            return yesterday.WasAsked(A);
        return yesterday.WasAsked(A) != yesterday.WasAsked(B);
    }

    public string Describe()
    {
        if (Kind == RuleKind.Coin)
            return "спрашивает случайно (50%)";
        if (Kind == RuleKind.Echo)
            return "спрашивает, если вчера спросили по предмету " + Subjects.Name(A);
        return "спрашивает, если вчера спросили ровно по одному из предметов "
               + Subjects.Name(A) + " и " + Subjects.Name(B);
    }
}

public static class TeacherRuleFactory
{
    public static TeacherRule[] CreateAll(IRandomSource random)
    {
        TeacherRule[] rules = new TeacherRule[Subjects.Count];
        for (int i = 0; i < Subjects.Count; i++)
            rules[i] = Create(random);
        return rules;
    }

    public static TeacherRule Create(IRandomSource random)
    {
        RuleKind kind = (RuleKind)random.Next(3);

        Subject a = (Subject)random.Next(Subjects.Count);
        Subject b = (Subject)random.Next(Subjects.Count);
        while (b == a)
            b = (Subject)random.Next(Subjects.Count);

        return new TeacherRule(kind, a, b);
    }
}

public interface IFaculty
{
    IReadOnlyList<TeacherRule> Rules { get; }

    void StartNewSemester();

    void UseRules(IReadOnlyList<TeacherRule> rules);

    DayJournal AskToday(DayJournal yesterday);

    string Describe(Subject subject);
}

public class Faculty : IFaculty
{
    private IRandomSource random;
    private TeacherRule[] rules;

    public Faculty(IRandomSource random)
    {
        this.random = random;
        rules = TeacherRuleFactory.CreateAll(random);
    }

    public IReadOnlyList<TeacherRule> Rules
    {
        get { return rules; }
    }

    public void StartNewSemester()
    {
        rules = TeacherRuleFactory.CreateAll(random);
    }

    public void UseRules(IReadOnlyList<TeacherRule> savedRules)
    {
        if (savedRules.Count != Subjects.Count)
            throw new ArgumentException("Нужно ровно " + Subjects.Count + " правил.");

        TeacherRule[] copy = new TeacherRule[Subjects.Count];
        for (int i = 0; i < Subjects.Count; i++)
            copy[i] = savedRules[i];
        rules = copy;
    }

    public DayJournal AskToday(DayJournal yesterday)
    {
        DayJournal today = DayJournal.Empty();
        foreach (Subject subject in Subjects.All)
            today.SetAsked(subject, rules[(int)subject].WillAsk(yesterday, random));
        return today;
    }

    public string Describe(Subject subject)
    {
        return rules[(int)subject].Describe();
    }
}
