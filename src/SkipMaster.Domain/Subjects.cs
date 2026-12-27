namespace SkipMaster.Domain;

public enum Subject
{
    Calculus,
    LinearAlgebra,
    DiscreteMath,
    Programming,
    Physics,
    English
}

public enum RuleKind
{
    Coin,
    Echo,
    Xor
}

public enum LessonResult
{
    Skipped,
    AttendedNotAsked,
    AttendedAsked
}

public static class Subjects
{
    public const int Count = 6;

    public static readonly Subject[] All =
    [
        Subject.Calculus,
        Subject.LinearAlgebra,
        Subject.DiscreteMath,
        Subject.Programming,
        Subject.Physics,
        Subject.English
    ];

    public static string Name(Subject subject)
    {
        switch (subject)
        {
            case Subject.Calculus:
                return "Матанализ";
            case Subject.LinearAlgebra:
                return "Линейная алгебра";
            case Subject.DiscreteMath:
                return "Дискретная математика";
            case Subject.Programming:
                return "Программирование";
            case Subject.Physics:
                return "Физика";
            default:
                return "Английский язык";
        }
    }
}

public static class SemesterCalendar
{
    public const int Length = 100;
}
