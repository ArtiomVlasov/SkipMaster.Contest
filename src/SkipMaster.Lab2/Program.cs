using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SkipMaster.Domain;

namespace SkipMaster.Lab2;

public static class Program
{
    public static void Main(string[] args)
    {
        SimulationOptions options = ParseOptions(args);

        HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

        builder.Logging.ClearProviders();

        builder.Services.AddSingleton<SimulationOptions>(options);
        builder.Services.AddSingleton<IRandomSource, SeededRandomSource>(CreateRandomSource);
        builder.Services.AddSingleton<IFaculty, Faculty>();
        builder.Services.AddSingleton<IStudent, BayesianStudent>();
        builder.Services.AddSingleton<IDean, Dean>();
        builder.Services.AddSingleton<ISemester, Semester>();
        builder.Services.AddSingleton<IProgressReporter, ConsoleProgressReporter>();
        builder.Services.AddSingleton<BatchRunner>();

        if (!options.BatchMode)
        {
            builder.Services.AddHostedService<SemesterWorker>();
            builder.Services.AddHostedService<KeyboardWorker>();
        }

        IHost host = builder.Build();

        if (options.BatchMode)
        {
            BatchRunner runner = host.Services.GetRequiredService<BatchRunner>();
            IProgressReporter reporter = host.Services.GetRequiredService<IProgressReporter>();
            reporter.ReportBatchResult(runner.Run(options.BatchSemesters, options.Seed));
            return;
        }

        host.Run();
    }

    private static SimulationOptions ParseOptions(string[] args)
    {
        int seed = Environment.TickCount;
        bool batchMode = false;
        int batchSemesters = 1000;

        if (args.Length > 0 && args[0] == "batch")
        {
            batchMode = true;

            if (args.Length > 1)
            {
                int parsedCount;
                if (int.TryParse(args[1], out parsedCount) && parsedCount > 0)
                    batchSemesters = parsedCount;
            }

            if (args.Length > 2)
            {
                int parsedSeed;
                if (int.TryParse(args[2], out parsedSeed))
                    seed = parsedSeed;
            }
        }
        else if (args.Length > 0)
        {
            int parsedSeed;
            if (int.TryParse(args[0], out parsedSeed))
                seed = parsedSeed;
        }

        return new SimulationOptions(seed, batchMode, batchSemesters);
    }

    private static SeededRandomSource CreateRandomSource(IServiceProvider services)
    {
        SimulationOptions options = services.GetRequiredService<SimulationOptions>();
        return new SeededRandomSource(options.Seed);
    }
}
