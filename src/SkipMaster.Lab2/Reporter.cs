using SkipMaster.Domain;

namespace SkipMaster.Lab2;

public interface IProgressReporter
{
    void ReportRules(IFaculty faculty);

    void ReportDay(DayOutcome outcome);

    void ReportStopByKey();

    void ReportBatchProgress(int finishedSemesters, int totalSemesters);

    void ReportBatchResult(BatchResult result);
}

public class BatchResult
{
    public int Semesters { get; set; }
    public double AveragePleasure { get; set; }
    public double AveragePerDay { get; set; }
    public int Expelled { get; set; }
    public int Best { get; set; }
    public int Worst { get; set; }
    public double Seconds { get; set; }
}

public class ConsoleProgressReporter : IProgressReporter
{
    public void ReportRules(IFaculty faculty)
    {
        Console.WriteLine("Правила преподавателей на этот семестр:");
        foreach (Subject subject in Subjects.All)
            Console.WriteLine("  " + Subjects.Name(subject) + " — " + faculty.Describe(subject));
        Console.WriteLine();
        Console.WriteLine("Новый день каждые 5 секунд. Нажмите любую клавишу, чтобы остановить.");
        Console.WriteLine();
    }

    public void ReportDay(DayOutcome outcome)
    {
        if (outcome.Expelled)
        {
            Console.WriteLine("Семестр " + outcome.SemesterNumber + ", день " + outcome.Day
                + ": студента спросили на прогуле. Вылет, всё удовольствие обнулено.");
            Console.WriteLine("Останавливаю программу.");
            return;
        }

        Console.WriteLine("Семестр " + outcome.SemesterNumber + ", день " + outcome.Day
            + ": прогулов " + outcome.SkippedToday
            + ", за день +" + outcome.GainedToday
            + ", всего " + outcome.TotalPleasure
            + ", среднее " + outcome.AveragePerDay.ToString("F2"));
    }

    public void ReportStopByKey()
    {
        Console.WriteLine("Остановка по нажатию клавиши.");
    }

    public void ReportBatchProgress(int finishedSemesters, int totalSemesters)
    {
        Console.WriteLine("Прогнано семестров: " + finishedSemesters + " из " + totalSemesters);
    }

    public void ReportBatchResult(BatchResult result)
    {
        Console.WriteLine();
        Console.WriteLine("Прогонов: " + result.Semesters);
        Console.WriteLine("Среднее удовольствие за семестр: " + result.AveragePleasure.ToString("F2"));
        Console.WriteLine("Среднее удовольствие в день: " + result.AveragePerDay.ToString("F2"));
        Console.WriteLine("Лучший семестр: " + result.Best + ", худший: " + result.Worst);
        Console.WriteLine("Вылетов: " + result.Expelled
            + " (" + (100.0 * result.Expelled / result.Semesters).ToString("F1") + "%)");
        Console.WriteLine("Время: " + result.Seconds.ToString("F1") + " с");
    }
}
