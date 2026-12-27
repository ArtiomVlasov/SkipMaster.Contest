using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using SkipMaster.Domain;

namespace SkipMaster.Lab2;

public class SimulationOptions
{
    public SimulationOptions(int seed, bool batchMode, int batchSemesters)
    {
        Seed = seed;
        BatchMode = batchMode;
        BatchSemesters = batchSemesters;
    }

    public int Seed { get; }
    public bool BatchMode { get; }
    public int BatchSemesters { get; }
}

public class BatchRunner
{
    private ISemester semester;
    private IRandomSource random;
    private IProgressReporter reporter;

    public BatchRunner(ISemester semester, IRandomSource random, IProgressReporter reporter)
    {
        this.semester = semester;
        this.random = random;
        this.reporter = reporter;
    }

    public BatchResult Run(int semesters, int firstSeed)
    {
        Stopwatch clock = Stopwatch.StartNew();

        long sum = 0;
        int expelled = 0;
        int best = int.MinValue;
        int worst = int.MaxValue;

        for (int i = 0; i < semesters; i++)
        {
            random.UseSeed(firstSeed + i);
            semester.StartNewSemester();

            while (!semester.IsFinished)
                semester.SimulateDay();

            int total = semester.TotalPleasure;
            sum += total;

            if (semester.Expelled)
                expelled++;
            if (total > best)
                best = total;
            if (total < worst)
                worst = total;

            if ((i + 1) % 100 == 0)
                reporter.ReportBatchProgress(i + 1, semesters);
        }

        BatchResult result = new BatchResult();
        result.Semesters = semesters;
        result.AveragePleasure = (double)sum / semesters;
        result.AveragePerDay = result.AveragePleasure / SemesterCalendar.Length;
        result.Expelled = expelled;
        result.Best = best;
        result.Worst = worst;
        result.Seconds = clock.Elapsed.TotalSeconds;
        return result;
    }
}

public class SemesterWorker : BackgroundService
{
    private static readonly TimeSpan DayLength = TimeSpan.FromSeconds(5);

    private ISemester semester;
    private IProgressReporter reporter;
    private IHostApplicationLifetime lifetime;

    public SemesterWorker(ISemester semester, IProgressReporter reporter,
        IHostApplicationLifetime lifetime)
    {
        this.semester = semester;
        this.reporter = reporter;
        this.lifetime = lifetime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        semester.StartNewSemester();
        reporter.ReportRules(semester.Faculty);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                DayOutcome outcome = semester.SimulateDay();
                reporter.ReportDay(outcome);

                if (outcome.Expelled)
                {
                    lifetime.StopApplication();
                    return;
                }

                if (semester.IsFinished)
                {
                    semester.StartNewSemester();
                    reporter.ReportRules(semester.Faculty);
                }

                await Task.Delay(DayLength, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}

public class KeyboardWorker : BackgroundService
{
    private IProgressReporter reporter;
    private IHostApplicationLifetime lifetime;

    public KeyboardWorker(IProgressReporter reporter, IHostApplicationLifetime lifetime)
    {
        this.reporter = reporter;
        this.lifetime = lifetime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (Console.KeyAvailable)
                {
                    Console.ReadKey(true);
                    reporter.ReportStopByKey();
                    lifetime.StopApplication();
                    return;
                }

                await Task.Delay(200, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }
}
