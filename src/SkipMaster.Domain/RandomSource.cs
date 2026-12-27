namespace SkipMaster.Domain;

public interface IRandomSource
{
    void UseSeed(int seed);

    void StartDay(int day);

    int Next(int maxExclusive);

    bool NextBool();
}

public class SeededRandomSource : IRandomSource
{
    private int seed;
    private Random random;

    public SeededRandomSource(int seed)
    {
        UseSeed(seed);
    }

    public int Seed
    {
        get { return seed; }
    }

    public void UseSeed(int newSeed)
    {
        seed = newSeed;
        StartDay(0);
    }

    public void StartDay(int day)
    {
        random = new Random(unchecked(seed * 1000003 + day));
    }

    public int Next(int maxExclusive)
    {
        return random.Next(maxExclusive);
    }

    public bool NextBool()
    {
        return random.Next(2) == 1;
    }
}
