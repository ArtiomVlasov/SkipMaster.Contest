using System;
using System.Collections.Generic;
using System.Numerics;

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

    private readonly record struct Bounds(BigInteger Lower, BigInteger Upper);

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

        int skips = Choose(state, day, bank, seen);
        for (int subject = 0; subject < Subjects; subject++)
            attend[subject] = (skips & (1 << subject)) == 0;
        return attend;
    }

    private static int Choose(State state, int day, int bank, int seen)
    {
        int eligible = Eligible(state);
        if (day >= FixedPolicyDay || eligible == 0)
            return eligible;
        if (seen == 0)
            return day >= 8 ? eligible : 0;

        int certain = 0;
        int uncertain = 0;
        int remaining = LastDay - day;
        int unit = 1 << (day - 2);
        Span<int> rows = stackalloc int[Subjects];
        for (int subject = 0; subject < Subjects; subject++)
        {
            int bit = 1 << subject;
            if ((eligible & bit) == 0)
                continue;
            int weight = Weight(state.Rules(subject));
            int odds = 15 + 2 * weight * unit;
            if (odds <= 15 * bank)
                continue;

            Int128 reliable = 1;
            Int128 total = 1;
            int peers = 0;
            int active = 0;
            for (int other = 0; other < Subjects; other++)
            {
                int otherWeight = Weight(state.Rules(other));
                if (other == subject || otherWeight == 0)
                    continue;
                reliable *= otherWeight * unit;
                total *= otherWeight * unit + 15;
                peers++;
                if ((seen & (1 << other)) != 0)
                    active++;
            }

            Int128 gain = 2 * (odds - 15) * reliable;
            Int128 loss = 2 * odds * total;
            int upper = 2 * (bank + peers * (remaining + 1)) - active * (remaining - peers);
            int lower = 2 * bank + peers * (remaining + 1 - 3 * Subjects);
            if (loss <= 15 * reliable * lower)
                continue;
            if (gain > 15 * total * upper)
            {
                certain |= bit;
                continue;
            }

            Int128 expected = (Int128)WeightedSilences(state, bit, remaining, rows) << ((day - 2) * peers);
            int missed = peers * (Subjects + FixedPolicyDay - 1 - day);
            if (loss <= 15 * (2 * reliable * (bank - missed) + expected))
                continue;
            Int128 maximum = 2 * total * (bank + peers) + expected + 2 * (total - reliable) * peers * remaining;
            if (gain > 15 * maximum)
                certain |= bit;
            else
                uncertain |= bit;
        }
        if (uncertain == 0)
            return certain;

        return Resolve(state, day, bank, certain, uncertain);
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

    private static int ActiveMask(State state)
    {
        int mask = 0;
        for (int subject = 0; subject < Subjects; subject++)
        {
            if (state.Rules(subject) != 0)
                mask |= 1 << subject;
        }
        return mask;
    }

    private static bool PredictAll(State state, int prediction, out int answers)
    {
        answers = 0;
        for (int subject = 0; subject < Subjects; subject++)
        {
            int rules = state.Rules(subject);
            if ((prediction & rules) == 0)
                continue;
            if ((prediction & rules) != rules)
                return false;
            answers |= 1 << subject;
        }
        return true;
    }

    private static bool TryForecast(State state, int remaining, int active, out int twiceSilences)
    {
        twiceSilences = 0;
        int influenced = 0;
        Span<int> impulses = stackalloc int[Subjects];
        int count = 0;
        for (int subject = 0; subject < Subjects; subject++)
        {
            if ((active & (1 << subject)) == 0)
                impulses[count++] = 1 << subject;
        }
        int prediction = state.Prediction;
        int total = int.PopCount(active);
        for (int step = 0; step < Subjects; step++)
        {
            if (!PredictAll(state, prediction, out int answers))
                return false;
            prediction = Predictions[answers];
            if (step < remaining)
                twiceSilences += 2 * (total - int.PopCount(answers & ~influenced)) - int.PopCount(influenced);
            for (int index = 0; index < count; index++)
            {
                if (!PredictAll(state, Predictions[impulses[index]], out int response))
                    return false;
                impulses[index] = response;
                influenced |= response;
            }
        }
        if (remaining > Subjects)
            twiceSilences += (remaining - Subjects) * (2 * total - int.PopCount(influenced));
        return true;
    }

    private static BigInteger Mass(State state, int day, int horizon, bool onlyDeterministic = false)
    {
        BigInteger mass = BigInteger.One << (1 + Subjects * (horizon - day));
        for (int subject = 0; subject < Subjects; subject++)
        {
            int weight = Weight(state.Rules(subject));
            BigInteger deterministic = (BigInteger)weight << (day - 2);
            mass *= onlyDeterministic && weight > 0 ? deterministic : deterministic + 15;
        }
        return mass;
    }

    private readonly record struct Tail(BigInteger MinChance, BigInteger MaxChance,
        BigInteger MinSkips, BigInteger MaxSkips)
    {
        public Bounds Score(int bank) => new Bounds(bank * MinChance + MinSkips, bank * MaxChance + MaxSkips);
    }

    private static Tail EvaluateTail(State state, int day, int horizon, int minActive,
        Dictionary<(State, int), Tail> tails)
    {
        if (tails.TryGetValue((state, day), out Tail result))
            return result;

        int active = ActiveMask(state);
        if (day >= horizon || int.PopCount(active) < minActive || active == 0)
        {
            BigInteger total = Mass(state, day, horizon);
            if (active == 0 || day > LastDay)
                result = new Tail(total, total, 0, 0);
            else
            {
                BigInteger reliable = Mass(state, day, horizon, true);
                int remaining = LastDay + 1 - day;
                int maximum = remaining * int.PopCount(active);
                if (TryForecast(state, remaining, active, out int twiceExpected))
                {
                    BigInteger expected = (reliable * twiceExpected) >> 1;
                    result = new Tail(reliable, total, expected, expected + (total - reliable) * maximum);
                }
                else
                    result = new Tail(reliable, total, 0, total * maximum);
            }
        }
        else
        {
            int skips = Eligible(state);
            int extra = int.PopCount(skips);
            BigInteger minChance = 0, maxChance = 0, minSkips = 0, maxSkips = 0;
            for (int answers = 0; answers < Outcomes; answers++)
            {
                if ((answers & skips) != 0)
                    continue;
                Tail child = EvaluateTail(state.Next(answers), day + 1, horizon, minActive, tails);
                minChance += child.MinChance;
                maxChance += child.MaxChance;
                minSkips += child.MinSkips;
                maxSkips += child.MaxSkips;
            }
            result = new Tail(minChance, maxChance, minSkips + extra * minChance, maxSkips + extra * maxChance);
        }

        tails[(state, day)] = result;
        return result;
    }

    private static int Resolve(State state, int day, int bank, int certain, int uncertain)
    {
        int initial = int.PopCount(ActiveMask(state));
        foreach (int horizon in new[] { 13, 15, 18, 22, 30, 48, 101 })
        {
            var tails = new Dictionary<(State, int), Tail>();
            var memo = new Dictionary<(State, int, int), Bounds>();
            int minActive = horizon switch
            {
                13 => initial - 1,
                15 => initial - 2,
                18 => initial - 3,
                _ => 0
            };
            Search(state, day, bank, certain, uncertain, horizon, minActive, memo, tails, out int best, comparePlans: true);
            if (best >= 0)
                return best;
        }
        throw new InvalidOperationException("The full horizon must resolve every decision.");
    }

    private static Bounds Value(State state, int day, int bank, int horizon, int minActive,
        Dictionary<(State, int, int), Bounds> memo, Dictionary<(State, int), Tail> tails)
    {
        if (day >= FixedPolicyDay)
            return EvaluateTail(state, day, horizon, minActive, tails).Score(bank);
        var key = (state, day, bank);
        if (memo.TryGetValue(key, out Bounds value))
            return value;
        int active = ActiveMask(state);
        int count = int.PopCount(active);
        int remaining = LastDay + 1 - day;
        if (count < minActive || count == 0)
        {
            BigInteger total = Mass(state, day, horizon);
            int maximum = remaining * count;
            value = new Bounds(bank * total, (bank + maximum) * total);
        }
        else
        {
            int eligible = Eligible(state);
            int certain = 0;
            for (int bits = eligible; bits != 0; bits &= bits - 1)
            {
                int subject = int.TrailingZeroCount(bits);
                int odds = 15 + (Weight(state.Rules(subject)) << (day - 1));
                if (odds <= 15 * bank)
                    eligible &= ~(1 << subject);
                else if (odds * Mass(state, day, horizon, true) >
                    15 * (bank + remaining * (count - 1)) * Mass(state, day, horizon))
                    certain |= 1 << subject;
            }
            value = Search(state, day, bank, certain, eligible & ~certain, horizon, minActive, memo, tails, out _);
        }
        memo[key] = value;
        return value;
    }

    private static bool Equivalent(State state, int left, int right)
    {
        if (int.PopCount(left) != int.PopCount(right))
            return false;
        for (int bits = left; bits != 0; bits &= bits - 1)
        {
            int rules = state.Rules(int.TrailingZeroCount(bits));
            int matches = right;
            while (matches != 0 && state.Rules(int.TrailingZeroCount(matches)) != rules)
                matches &= matches - 1;
            if (matches == 0)
                return false;
            right ^= matches & -matches;
        }
        return true;
    }

    private static Bounds Search(State state, int day, int bank, int certain, int uncertain,
        int horizon, int minActive, Dictionary<(State, int, int), Bounds> memo, Dictionary<(State, int), Tail> tails, out int best,
        bool comparePlans = false)
    {
        Bounds[] values = new Bounds[Outcomes];
        Bounds[] gains = comparePlans ? new Bounds[Outcomes] : Array.Empty<Bounds>();
        Bounds[] results = new Bounds[Subjects + 1];
        int baseBank = bank + int.PopCount(certain);
        for (int answers = 0; answers < Outcomes; answers++)
        {
            if ((answers & certain) != 0)
                continue;
            State next = state.Next(answers);
            int maxExtra = int.PopCount(uncertain & ~answers);
            for (int extra = 0; extra <= maxExtra; extra++)
                results[extra] = Value(next, day + 1, baseBank + extra, horizon, minActive, memo, tails);
            BigInteger survival = !comparePlans || maxExtra == 0 ? 0 : Mass(next, day + 1, horizon, true);
            BigInteger total = !comparePlans || maxExtra == 0 ? 0 : Mass(next, day + 1, horizon);
            for (int plan = uncertain; ; plan = (plan - 1) & uncertain)
            {
                if ((plan & answers) == 0)
                {
                    int extra = int.PopCount(plan);
                    Bounds child = results[extra];
                    values[plan] = new Bounds(values[plan].Lower + child.Lower, values[plan].Upper + child.Upper);
                    if (comparePlans && extra > 0)
                    {
                        BigInteger lower = BigInteger.Max(extra * survival, child.Lower - results[0].Upper);
                        BigInteger upper = BigInteger.Min(extra * total, child.Upper - results[0].Lower);
                        gains[plan] = new Bounds(gains[plan].Lower + lower, gains[plan].Upper + upper);
                    }
                }
                else if (comparePlans)
                    gains[plan] = new Bounds(gains[plan].Lower - results[0].Upper, gains[plan].Upper - results[0].Lower);
                if (plan == 0)
                    break;
            }
        }

        best = 0;
        BigInteger lowerValue = values[0].Lower;
        BigInteger upperValue = values[0].Upper;
        for (int plan = uncertain; plan != 0; plan = (plan - 1) & uncertain)
        {
            lowerValue = BigInteger.Max(lowerValue, values[plan].Lower);
            upperValue = BigInteger.Max(upperValue, values[plan].Upper);
            if (comparePlans && gains[plan].Lower > gains[best].Lower)
                best = plan;
        }

        if (!comparePlans)
            return new Bounds(lowerValue, upperValue);

        for (int plan = uncertain; ; plan = (plan - 1) & uncertain)
        {
            if (plan != best && !Equivalent(state, plan, best) && gains[plan].Upper > gains[best].Lower)
            {
                best = -1;
                return new Bounds(lowerValue, upperValue);
            }
            if (plan == 0)
                break;
        }
        best |= certain;
        return new Bounds(lowerValue, upperValue);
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

    /// <summary>
    /// Решение на день: для каждого предмета — идти на пару (true) или прогулять (false).
    /// Вызывается один раз в начале каждого дня, до того как станут известны сегодняшние исходы.
    /// </summary>
    bool[] DecideDay(int day, IReadOnlyStudentHistory history);
}

public interface IReadOnlyStudentHistory
{
    /// <summary>Был ли студент на паре по предмету в указанный день.</summary>
    bool Attended(int day, Subject subject);

    /// <summary>
    /// Спросили ли по предмету в указанный день — известно только если Attended(day, subject) == true.
    /// Если информации еще нет то null
    /// </summary>
    bool? WasAsked(int day, Subject subject);
}
#endif
