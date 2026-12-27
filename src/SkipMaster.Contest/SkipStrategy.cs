using System;

public sealed class BayesianSkipStrategy : ISkipStrategy
{
    private const int Subjects = 6;
    private const int LastDay = 100;
    private const int FixedPolicyDay = 13;
    private const int Outcomes = 1 << Subjects;
    private const int AllRules = (1 << 21) - 1;
    private const int Copies = Outcomes - 1;
    private static readonly int[] Dependencies = BuildDependencies();
    private static readonly int[] Predictions = BuildPredictions();

    public string Name => "BayesianSkipStrategy";

    private readonly record struct State(int Calculus, int Algebra, int Discrete, int Programming,
        int Physics, int English, int Prediction)
    {
        public int Rules(int subject) => subject switch
        {
            0 => Calculus,
            1 => Algebra,
            2 => Discrete,
            3 => Programming,
            4 => Physics,
            _ => English
        };

        public State Next(int answers)
        {
            int Compatible(int rules, int bit, int prediction) =>
                rules & ((answers & bit) == 0 ? ~prediction : prediction);

            int calculus = Compatible(Calculus, 1, Prediction);
            int algebra = Compatible(Algebra, 2, Prediction);
            int discrete = Compatible(Discrete, 4, Prediction);
            int programming = Compatible(Programming, 8, Prediction);
            int physics = Compatible(Physics, 16, Prediction);
            int english = Compatible(English, 32, Prediction);
            int relevant = calculus | algebra | discrete | programming | physics | english;
            return new State(calculus, algebra, discrete, programming, physics, english,
                Predictions[answers] & relevant);
        }
    }

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        bool[] attend = new bool[Subjects];
        Array.Fill(attend, true);
        if (day <= 6)
            return attend;

        State state = new State(AllRules, AllRules, AllRules, AllRules, AllRules, AllRules, 0);
        int bank = LastDay;
        int seen = 0;
        for (int previous = 1; previous < day; previous++)
        {
            int answers = 0;
            for (int subject = 0; subject < Subjects; subject++)
            {
                if (!history.Attended(previous, (Subject)subject))
                {
                    bank++;
                    continue;
                }

                bool? asked = history.WasAsked(previous, (Subject)subject);
                if (!asked.HasValue)
                    return attend;
                if (asked.Value)
                    answers |= 1 << subject;
            }
            seen |= answers;
            state = state.Next(answers);
        }

        int skips = ChooseWithMargin(state, day, bank, seen);
        for (int subject = 0; subject < Subjects; subject++)
            attend[subject] = (skips & (1 << subject)) == 0;
        return attend;
    }

    private static int ChooseWithMargin(State state, int day, int bank, int seen)
    {
        int eligible = Eligible(state);
        if (eligible == 0 || day > FixedPolicyDay)
            return eligible;
        if (seen == 0)
            return day >= 8 ? eligible : 0;

        int unit = 1 << (day - 2);
        int remaining = LastDay - day;
        int count = 0;
        long totalWeight = 1;
        double predictable = 0;
        Span<int> weights = stackalloc int[Subjects];
        Span<double> trust = stackalloc double[Subjects];
        Span<int> order = stackalloc int[Subjects];
        int length = 0;

        for (int subject = 0; subject < Subjects; subject++)
        {
            int weight = Weight(state.Rules(subject));
            if (weight == 0)
                continue;

            weights[subject] = weight;
            totalWeight *= weight;
            count++;

            int evidence = weight * unit;
            trust[subject] = (double)evidence / (evidence + 15);
            predictable += trust[subject];

            if ((eligible & (1 << subject)) == 0)
                continue;

            int pos = length++;
            while (pos > 0 && weights[order[pos - 1]] < weight)
            {
                order[pos] = order[pos - 1];
                pos--;
            }
            order[pos] = subject;
        }

        int skips = 0;
        Span<int> rows = stackalloc int[Subjects];
        for (int pos = 0; pos < length; pos++)
        {
            int subject = order[pos];
            int bit = 1 << subject;
            double odds = 1 + 2.0 * weights[subject] * unit / 15;
            int earned = bank + int.PopCount(skips);
            if (odds <= 0.85 * earned)
                break;
            if (odds > earned + (count - 1) * remaining && odds > 0.85 * (bank + 2.5 * remaining) + int.PopCount(skips))
            {
                skips |= bit;
                continue;
            }

            double future = 0;
            if (count > 1)
            {
                long silences = WeightedSilences(state, bit, remaining, rows);
                double potential = silences / (2.0 * (totalWeight / weights[subject]));
                future = potential * (predictable - trust[subject]) / (count - 1);
            }

            double loss = earned + future;
            double reference = 0.85 * (bank + 2.5 * remaining) + int.PopCount(skips);
            double threshold = Math.Clamp(reference, 0.85 * loss, 2 * loss);
            if (odds > threshold)
                skips |= bit;
        }
        return skips;
    }

    private static int Eligible(State state)
    {
        int eligible = 0;
        for (int subject = 0; subject < Subjects; subject++)
        {
            int rules = state.Rules(subject);
            if (rules != 0 && (rules & state.Prediction) == 0)
                eligible |= 1 << subject;
        }
        return eligible;
    }

    private static int Weight(int rules) => 2 * int.PopCount(rules) + 3 * int.PopCount(rules & Copies);

    private static int[] BuildPredictions()
    {
        int[] predictions = new int[Outcomes];
        for (int answers = 0; answers < Outcomes; answers++)
        {
            for (int rule = 0; rule < Dependencies.Length; rule++)
            {
                if (int.IsOddInteger(int.PopCount(answers & Dependencies[rule])))
                    predictions[answers] |= 1 << rule;
            }
        }
        return predictions;
    }

    private static int[] BuildDependencies()
    {
        int[] dependencies = new int[Subjects + Subjects * (Subjects - 1) / 2];
        int rule = Subjects;
        for (int first = 0; first < Subjects; first++)
        {
            dependencies[first] = 1 << first;
            for (int second = first + 1; second < Subjects; second++)
                dependencies[rule++] = (1 << first) | (1 << second);
        }
        return dependencies;
    }

    private static long WeightedSilences(State state, int caught, int remaining,
        Span<int> rows, int subject = 0, int coins = 0, int answers = 0)
    {
        if (subject == Subjects)
        {
            int twiceSilences = 0;
            for (int target = 0; target < Subjects; target++)
            {
                if (rows[target] == 0)
                    continue;
                int sources = rows[target];
                for (int delay = 1; delay <= remaining; delay++)
                {
                    if ((sources & coins) != 0)
                    {
                        twiceSilences += remaining - delay;
                        if ((sources & coins & ~caught) != 0)
                            twiceSilences++;
                        else if (int.IsEvenInteger(int.PopCount(sources & answers)))
                            twiceSilences += 2;
                        break;
                    }
                    if (delay >= Subjects)
                    {
                        twiceSilences += 2 * (remaining - delay + 1);
                        break;
                    }
                    if (int.IsEvenInteger(int.PopCount(sources & answers)))
                        twiceSilences += 2;
                    int next = 0;
                    for (int bits = sources; bits != 0; bits &= bits - 1)
                        next ^= rows[int.TrailingZeroCount(bits)];
                    sources = next;
                }
            }
            return twiceSilences;
        }

        int bit = 1 << subject;
        int rules = state.Rules(subject);
        if (rules == 0 || bit == caught)
        {
            rows[subject] = 0;
            return WeightedSilences(state, caught, remaining, rows, subject + 1, coins | bit, answers | caught);
        }
        long total = 0;
        for (int pending = rules; pending != 0; pending &= pending - 1)
        {
            int rule = int.TrailingZeroCount(pending);
            rows[subject] = Dependencies[rule];
            int next = (state.Prediction & (1 << rule)) != 0 ? answers | bit : answers;
            total += (rule < Subjects ? 5 : 2) *
                WeightedSilences(state, caught, remaining, rows, subject + 1, coins, next);
        }
        return total;
    }
}

#if !SKIPMASTER_EXTERNAL_CONTRACT
public enum Subject
{
    Calculus,
    LinearAlgebra,
    DiscreteMath,
    Programming,
    Physics,
    English
}

public interface ISkipStrategy
{
    string Name { get; }
    bool[] DecideDay(int day, IReadOnlyStudentHistory history);
}

public interface IReadOnlyStudentHistory
{
    bool Attended(int day, Subject subject);
    bool? WasAsked(int day, Subject subject);
}
#endif
