namespace SkipMaster.Domain;

public interface IStudent
{
    int TotalPleasure { get; }

    int Skips { get; }

    int DaysLived { get; }

    bool Expelled { get; }

    double AveragePerDay { get; }

    void StartNewSemester();

    DayDecision Decide();

    void SurviveDay(DayLessons lessons);

    void Expel();
}

public class PleasureLedger
{
    public int TotalPleasure { get; private set; }
    public int Skips { get; private set; }
    public int Days { get; private set; }
    public bool Expelled { get; private set; }

    public double AveragePerDay
    {
        get { return Days == 0 ? 0 : (double)TotalPleasure / Days; }
    }

    public void Reset()
    {
        TotalPleasure = 0;
        Skips = 0;
        Days = 0;
        Expelled = false;
    }

    public void AddDay(int skippedToday)
    {
        Days++;
        Skips += skippedToday;
        TotalPleasure += 1 + skippedToday;
    }

    public void Expel()
    {
        Days++;
        Expelled = true;
        TotalPleasure = 0;
    }
}

public class BayesianStudent : IStudent
{
    private List<DayJournal> journals = new List<DayJournal>();
    private List<int> hypothesisA = new List<int>();
    private List<int> hypothesisB = new List<int>();
    private List<double> hypothesisPrior = new List<double>();
    private PleasureLedger ledger = new PleasureLedger();

    public BayesianStudent()
    {
        journals.Add(DayJournal.Empty());

        for (int a = 0; a < Subjects.Count; a++)
        {
            hypothesisA.Add(a);
            hypothesisB.Add(-1);
            hypothesisPrior.Add(1.0 / 3 / 6);
        }

        for (int a = 0; a < Subjects.Count; a++)
        {
            for (int b = a + 1; b < Subjects.Count; b++)
            {
                hypothesisA.Add(a);
                hypothesisB.Add(b);
                hypothesisPrior.Add(1.0 / 3 / 15);
            }
        }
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
        get { return journals.Count - 1; }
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
        journals.Clear();
        journals.Add(DayJournal.Empty());
        ledger.Reset();
    }

    public void SurviveDay(DayLessons lessons)
    {
        journals.Add(lessons.ToJournal());
        ledger.AddDay(lessons.SkippedCount);
    }

    public void Expel()
    {
        ledger.Expel();
    }

    public DayDecision Decide()
    {
        int daysLived = DaysLived;

        double[] risk = new double[Subjects.Count];
        for (int subject = 0; subject < Subjects.Count; subject++)
            risk[subject] = ChanceOfBeingAsked(subject);

        int safeSubjects = 0;
        for (int i = 0; i < Subjects.Count; i++)
        {
            if (risk[i] < 0.000000001)
                safeSubjects++;
        }
        if (safeSubjects < 3)
            safeSubjects = 3;

        int daysLeft = SemesterCalendar.Length - daysLived - 1;
        if (daysLeft < 0)
            daysLeft = 0;

        double alreadyEarned = daysLived + ledger.Skips;
        double futureEarnings = daysLeft * (1 + safeSubjects);

        bool[] goToClass = new bool[Subjects.Count];
        for (int i = 0; i < Subjects.Count; i++)
            goToClass[i] = true;

        double chanceToSurvive = 1;
        int skippedToday = 0;

        for (int step = 0; step < Subjects.Count; step++)
        {
            int safest = -1;
            for (int i = 0; i < Subjects.Count; i++)
            {
                if (goToClass[i] && (safest == -1 || risk[i] < risk[safest]))
                    safest = i;
            }

            double valueIfGo = chanceToSurvive
                * (alreadyEarned + 1 + skippedToday + futureEarnings);
            double valueIfSkip = chanceToSurvive * (1 - risk[safest])
                * (alreadyEarned + 1 + skippedToday + 1 + futureEarnings);

            if (valueIfSkip <= valueIfGo)
                break;

            goToClass[safest] = false;
            chanceToSurvive = chanceToSurvive * (1 - risk[safest]);
            skippedToday++;
        }

        DayDecision decision = DayDecision.AttendAll();
        for (int i = 0; i < Subjects.Count; i++)
        {
            if (!goToClass[i])
                decision.Skip((Subject)i);
        }
        return decision;
    }

    private double ChanceOfBeingAsked(int subject)
    {
        int daysLived = DaysLived;
        DayJournal yesterday = journals[daysLived];

        double randomWeight = 1.0 / 3 * Math.Pow(0.5, daysLived);
        double totalWeight = randomWeight;
        double askedWeight = 0.5 * randomWeight;

        for (int h = 0; h < hypothesisA.Count; h++)
        {
            bool fits = true;
            for (int day = 1; day <= daysLived; day++)
            {
                if (journals[day].WasAsked((Subject)subject) != Predict(h, journals[day - 1]))
                {
                    fits = false;
                    break;
                }
            }

            if (!fits)
                continue;

            totalWeight += hypothesisPrior[h];
            if (Predict(h, yesterday))
                askedWeight += hypothesisPrior[h];
        }

        return askedWeight / totalWeight;
    }

    private bool Predict(int hypothesis, DayJournal yesterday)
    {
        int a = hypothesisA[hypothesis];
        int b = hypothesisB[hypothesis];

        if (b == -1)
            return yesterday.WasAsked((Subject)a);
        return yesterday.WasAsked((Subject)a) != yesterday.WasAsked((Subject)b);
    }
}
