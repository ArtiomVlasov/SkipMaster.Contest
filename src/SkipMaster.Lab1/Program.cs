using SkipMaster.Domain;

namespace SkipMaster.Lab1;

public static class Program
{
    public static void Main(string[] args)
    {
        int seed = Environment.TickCount;
        if (args.Length > 0)
        {
            int parsed;
            if (int.TryParse(args[0], out parsed))
                seed = parsed;
        }

        SeededRandomSource random = new SeededRandomSource(seed);
        IFaculty faculty = new Faculty(random);
        IStudent student = new BayesianStudent();
        IDean dean = new Dean();
        ISemester semester = new Semester(faculty, student, dean, random);

        semester.StartNewSemester();

        while (!semester.IsFinished)
            semester.SimulateDay();

        Console.WriteLine("Seed: " + seed);
        Console.WriteLine();
        Console.WriteLine("Правила преподавателей:");
        foreach (Subject subject in Subjects.All)
            Console.WriteLine("  " + Subjects.Name(subject) + " — " + faculty.Describe(subject));

        Console.WriteLine();

        if (semester.Expelled)
            Console.WriteLine("Студент вылетел на " + semester.Day + "-й день, удовольствие обнулено.");
        else
            Console.WriteLine("Семестр пройден: " + semester.Day + " дней, прогулов: " + semester.Skips + ".");

        Console.WriteLine("Общее удовольствие за семестр: " + semester.TotalPleasure);
        Console.WriteLine("Среднее удовольствие в день: " + semester.AveragePerDay.ToString("F2"));
    }
}
