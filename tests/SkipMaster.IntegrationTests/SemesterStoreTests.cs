using Npgsql;
using NUnit.Framework;
using SkipMaster.Domain;
using SkipMaster.Storage;

namespace SkipMaster.IntegrationTests;

public class Simulation
{
    public Simulation(int seed)
    {
        Random = new SeededRandomSource(seed);
        Faculty = new Faculty(Random);
        Student = new BayesianStudent();
        Semester = new Semester(Faculty, Student, new Dean(), Random);
    }

    public SeededRandomSource Random { get; }
    public IFaculty Faculty { get; }
    public IStudent Student { get; }
    public ISemester Semester { get; }
}

public class SemesterStoreTests
{
    private PostgresSemesterStore store;

    [SetUp]
    public async Task PrepareDatabase()
    {
        string connectionString = TestConnectionString();

        try
        {
            await using NpgsqlConnection probe = new NpgsqlConnection(connectionString);
            await probe.OpenAsync();
        }
        catch (Exception error)
        {
            Assert.Ignore("Тестовая база недоступна (" + error.Message
                + "). Создайте её командой: createdb skipmaster_test");
        }

        store = new PostgresSemesterStore(connectionString);
        await store.InitializeAsync();
        await store.ClearAsync();
    }

    private static string TestConnectionString()
    {
        string fromEnvironment = Environment.GetEnvironmentVariable("SKIPMASTER_TEST_CONNECTION");
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
            return fromEnvironment;

        return "Host=localhost;Port=5432;Database=skipmaster_test;Username=" + Environment.UserName;
    }

    [Test]
    public async Task SavedRules_ComeBackUnchanged()
    {
        Simulation simulation = new Simulation(777);
        simulation.Semester.StartNewSemester();

        long id = await store.StartSemesterAsync(777, simulation.Faculty.Rules);
        SavedSemester saved = await store.LoadAsync(id);

        Assert.That(saved.Seed, Is.EqualTo(777));
        Assert.That(saved.Rules.Count, Is.EqualTo(Subjects.Count));

        for (int i = 0; i < Subjects.Count; i++)
        {
            Assert.That(saved.Rules[i].Kind, Is.EqualTo(simulation.Faculty.Rules[i].Kind));
            Assert.That(saved.Rules[i].A, Is.EqualTo(simulation.Faculty.Rules[i].A));
            Assert.That(saved.Rules[i].B, Is.EqualTo(simulation.Faculty.Rules[i].B));
        }
    }

    [Test]
    public async Task EveryDayIsSavedWithItsNumbers()
    {
        Simulation simulation = new Simulation(31);
        simulation.Semester.StartNewSemester();
        long id = await store.StartSemesterAsync(31, simulation.Faculty.Rules);

        List<DayOutcome> outcomes = new List<DayOutcome>();
        for (int day = 0; day < 25; day++)
        {
            DayOutcome outcome = simulation.Semester.SimulateDay();
            outcomes.Add(outcome);
            await store.SaveDayAsync(id, outcome);
        }

        SavedSemester saved = await store.LoadAsync(id);

        Assert.That(saved.Days.Count, Is.EqualTo(25));

        for (int i = 0; i < outcomes.Count; i++)
        {
            Assert.That(saved.Days[i].Day, Is.EqualTo(outcomes[i].Day));
            Assert.That(saved.Days[i].TotalPleasure, Is.EqualTo(outcomes[i].TotalPleasure));
            Assert.That(saved.Days[i].Skips, Is.EqualTo(outcomes[i].Skips));

            foreach (Subject subject in Subjects.All)
            {
                Assert.That(saved.Days[i].Attended[(int)subject],
                    Is.EqualTo(outcomes[i].Decision.GoesTo(subject)));
                Assert.That(saved.Days[i].Asked[(int)subject],
                    Is.EqualTo(outcomes[i].Asked.WasAsked(subject)));
            }
        }
    }

    [Test]
    public async Task RestoredSemester_HasTheSameStateAsTheSavedOne()
    {
        Simulation original = new Simulation(2024);
        original.Semester.StartNewSemester();
        long id = await store.StartSemesterAsync(2024, original.Faculty.Rules);

        for (int day = 0; day < 30; day++)
            await store.SaveDayAsync(id, original.Semester.SimulateDay());

        SavedSemester saved = await store.FindUnfinishedAsync();
        Simulation restored = new Simulation(saved.Seed);
        SemesterRestore.Apply(saved, restored.Faculty, restored.Student, restored.Semester);

        Assert.That(restored.Semester.Day, Is.EqualTo(original.Semester.Day));
        Assert.That(restored.Semester.TotalPleasure, Is.EqualTo(original.Semester.TotalPleasure));
        Assert.That(restored.Semester.Skips, Is.EqualTo(original.Semester.Skips));
        Assert.That(restored.Student.DaysLived, Is.EqualTo(original.Student.DaysLived));

        DayDecision originalDecision = original.Student.Decide();
        DayDecision restoredDecision = restored.Student.Decide();
        foreach (Subject subject in Subjects.All)
            Assert.That(restoredDecision.GoesTo(subject), Is.EqualTo(originalDecision.GoesTo(subject)),
                Subjects.Name(subject));
    }

    [Test]
    public async Task ContinuedRun_GivesTheSameResultAsAnUninterruptedOne()
    {
        int seed = 9091;

        Simulation continuous = new Simulation(seed);
        continuous.Semester.StartNewSemester();
        while (!continuous.Semester.IsFinished)
            continuous.Semester.SimulateDay();

        Simulation interrupted = new Simulation(seed);
        interrupted.Semester.StartNewSemester();
        long id = await store.StartSemesterAsync(seed, interrupted.Faculty.Rules);
        for (int day = 0; day < 40 && !interrupted.Semester.IsFinished; day++)
            await store.SaveDayAsync(id, interrupted.Semester.SimulateDay());

        SavedSemester saved = await store.FindUnfinishedAsync();
        Simulation resumed = new Simulation(saved.Seed);
        SemesterRestore.Apply(saved, resumed.Faculty, resumed.Student, resumed.Semester);
        while (!resumed.Semester.IsFinished)
            await store.SaveDayAsync(id, resumed.Semester.SimulateDay());

        Assert.That(resumed.Semester.Day, Is.EqualTo(continuous.Semester.Day));
        Assert.That(resumed.Semester.Expelled, Is.EqualTo(continuous.Semester.Expelled));
        Assert.That(resumed.Semester.TotalPleasure, Is.EqualTo(continuous.Semester.TotalPleasure));
        Assert.That(resumed.Semester.Skips, Is.EqualTo(continuous.Semester.Skips));
    }

    [Test]
    public async Task FinishedSemester_IsNotOfferedForContinuation()
    {
        Simulation simulation = new Simulation(5);
        simulation.Semester.StartNewSemester();
        long id = await store.StartSemesterAsync(5, simulation.Faculty.Rules);
        await store.SaveDayAsync(id, simulation.Semester.SimulateDay());
        await store.FinishSemesterAsync(id, false);

        SavedSemester saved = await store.FindUnfinishedAsync();

        Assert.That(saved, Is.Null);
    }

    [Test]
    public async Task UnfinishedSemester_IsFoundAfterRestart()
    {
        Simulation simulation = new Simulation(11);
        simulation.Semester.StartNewSemester();
        long id = await store.StartSemesterAsync(11, simulation.Faculty.Rules);
        await store.SaveDayAsync(id, simulation.Semester.SimulateDay());

        SavedSemester saved = await store.FindUnfinishedAsync();

        Assert.That(saved, Is.Not.Null);
        Assert.That(saved.Id, Is.EqualTo(id));
        Assert.That(saved.Days.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task SavingTheSameDayTwice_DoesNotDuplicateIt()
    {
        Simulation simulation = new Simulation(13);
        simulation.Semester.StartNewSemester();
        long id = await store.StartSemesterAsync(13, simulation.Faculty.Rules);

        DayOutcome outcome = simulation.Semester.SimulateDay();
        await store.SaveDayAsync(id, outcome);
        await store.SaveDayAsync(id, outcome);

        SavedSemester saved = await store.LoadAsync(id);

        Assert.That(saved.Days.Count, Is.EqualTo(1));
    }
}
