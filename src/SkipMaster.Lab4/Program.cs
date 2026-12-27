using Microsoft.Extensions.DependencyInjection;
using SkipMaster.Domain;
using SkipMaster.Storage;

namespace SkipMaster.Lab4;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        StartupArguments startup = StartupArguments.Parse(args);
        if (startup.Error != null)
        {
            Console.WriteLine(startup.Error);
            Console.WriteLine();
            Console.WriteLine(StartupArguments.Usage());
            return 1;
        }

        ISemesterStore store = new PostgresSemesterStore(PostgresSemesterStore.DefaultConnectionString());
        await store.InitializeAsync();

        SavedSemester saved = null;
        int seed = startup.Seed;

        if (startup.ContinueSaved)
        {
            saved = await store.FindUnfinishedAsync();
            if (saved == null)
            {
                Console.WriteLine("Незавершённых семестров в базе нет. Запустите режим new.");
                return 1;
            }
            seed = saved.Seed;
        }

        ServiceProvider services = BuildServices(seed);

        IFaculty faculty = services.GetRequiredService<IFaculty>();
        IStudent student = services.GetRequiredService<IStudent>();
        ISemester semester = services.GetRequiredService<ISemester>();

        long semesterId;

        if (saved == null)
        {
            semester.StartNewSemester();
            semesterId = await store.StartSemesterAsync(seed, faculty.Rules);
            Console.WriteLine("Новый семестр #" + semesterId + ", seed " + seed + ".");
        }
        else
        {
            SemesterRestore.Apply(saved, faculty, student, semester);
            semesterId = saved.Id;
            Console.WriteLine("Продолжаю семестр #" + semesterId + ", seed " + seed
                + ", восстановлено дней: " + semester.Day + ".");
        }

        Console.WriteLine();
        Console.WriteLine("Правила преподавателей:");
        foreach (Subject subject in Subjects.All)
            Console.WriteLine("  " + Subjects.Name(subject) + " — " + faculty.Describe(subject));
        Console.WriteLine();

        int daysThisRun = 0;

        while (!semester.IsFinished && daysThisRun < startup.MaxDays)
        {
            DayOutcome outcome = semester.SimulateDay();
            await store.SaveDayAsync(semesterId, outcome);
            daysThisRun++;

            if (outcome.Expelled)
                Console.WriteLine("День " + outcome.Day + ": спросили на прогуле. Вылет, удовольствие обнулено.");
            else
                Console.WriteLine("День " + outcome.Day
                    + ": прогулов " + outcome.SkippedToday
                    + ", всего " + outcome.TotalPleasure
                    + ", среднее " + outcome.AveragePerDay.ToString("F2"));
        }

        if (semester.IsFinished)
        {
            await store.FinishSemesterAsync(semesterId, semester.Expelled);
            Console.WriteLine();
            Console.WriteLine(semester.Expelled
                ? "Семестр закрыт: студент вылетел."
                : "Семестр закрыт: пройдены все " + SemesterCalendar.Length + " дней.");
        }
        else
        {
            Console.WriteLine();
            Console.WriteLine("Пауза на дне " + semester.Day
                + ". Продолжить: dotnet run --project src/SkipMaster.Lab4 -- continue");
        }

        Console.WriteLine("Общее удовольствие: " + semester.TotalPleasure
            + ", среднее в день: " + semester.AveragePerDay.ToString("F2"));

        return 0;
    }

    private static ServiceProvider BuildServices(int seed)
    {
        ServiceCollection services = new ServiceCollection();

        services.AddSingleton<IRandomSource>(new SeededRandomSource(seed));
        services.AddSingleton<IFaculty, Faculty>();
        services.AddSingleton<IStudent, BayesianStudent>();
        services.AddSingleton<IDean, Dean>();
        services.AddSingleton<ISemester, Semester>();

        return services.BuildServiceProvider();
    }
}

public class StartupArguments
{
    public bool ContinueSaved { get; private set; }
    public int Seed { get; private set; } = Environment.TickCount;
    public int MaxDays { get; private set; } = int.MaxValue;
    public string Error { get; private set; }

    public static StartupArguments Parse(string[] args)
    {
        StartupArguments parsed = new StartupArguments();

        if (args.Length == 0)
        {
            parsed.Error = "Укажите режим: new или continue.";
            return parsed;
        }

        if (args[0] == "new")
            parsed.ContinueSaved = false;
        else if (args[0] == "continue")
            parsed.ContinueSaved = true;
        else
        {
            parsed.Error = "Неизвестный режим: " + args[0];
            return parsed;
        }

        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "--seed" && i + 1 < args.Length)
            {
                int seed;
                if (!int.TryParse(args[i + 1], out seed))
                {
                    parsed.Error = "Seed должен быть числом.";
                    return parsed;
                }
                parsed.Seed = seed;
                i++;
            }
            else if (args[i] == "--days" && i + 1 < args.Length)
            {
                int days;
                if (!int.TryParse(args[i + 1], out days) || days <= 0)
                {
                    parsed.Error = "Количество дней должно быть положительным числом.";
                    return parsed;
                }
                parsed.MaxDays = days;
                i++;
            }
            else
            {
                parsed.Error = "Непонятный аргумент: " + args[i];
                return parsed;
            }
        }

        return parsed;
    }

    public static string Usage()
    {
        return "Запуск:\n"
            + "  new [--seed N] [--days N]   начать новый семестр\n"
            + "  continue [--days N]         продолжить сохранённый незавершённый семестр";
    }
}
