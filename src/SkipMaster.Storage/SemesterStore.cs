using Npgsql;
using SkipMaster.Domain;

namespace SkipMaster.Storage;

public class SavedDay
{
    public int Day { get; set; }
    public bool[] Attended { get; set; }
    public bool[] Asked { get; set; }
    public int TotalPleasure { get; set; }
    public int Skips { get; set; }
    public bool Expelled { get; set; }
}

public class SavedSemester
{
    public long Id { get; set; }
    public int Seed { get; set; }
    public bool Finished { get; set; }
    public bool Expelled { get; set; }
    public List<TeacherRule> Rules { get; set; } = new List<TeacherRule>();
    public List<SavedDay> Days { get; set; } = new List<SavedDay>();
}

public interface ISemesterStore
{
    Task InitializeAsync();

    Task<long> StartSemesterAsync(int seed, IReadOnlyList<TeacherRule> rules);

    Task SaveDayAsync(long semesterId, DayOutcome outcome);

    Task FinishSemesterAsync(long semesterId, bool expelled);

    Task<SavedSemester> FindUnfinishedAsync();

    Task<SavedSemester> LoadAsync(long semesterId);

    Task ClearAsync();
}

public class PostgresSemesterStore : ISemesterStore
{
    private string connectionString;

    public PostgresSemesterStore(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public static string DefaultConnectionString()
    {
        string fromEnvironment = Environment.GetEnvironmentVariable("SKIPMASTER_CONNECTION");
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
            return fromEnvironment;

        return "Host=localhost;Port=5432;Database=skipmaster;Username=" + Environment.UserName;
    }

    public async Task InitializeAsync()
    {
        string sql = @"
            create table if not exists semesters (
                id bigserial primary key,
                seed integer not null,
                started_at timestamptz not null default now(),
                finished boolean not null default false,
                expelled boolean not null default false
            );

            create table if not exists teacher_rules (
                semester_id bigint not null references semesters(id) on delete cascade,
                subject integer not null,
                kind integer not null,
                subject_a integer not null,
                subject_b integer not null,
                primary key (semester_id, subject)
            );

            create table if not exists days (
                semester_id bigint not null references semesters(id) on delete cascade,
                day integer not null,
                attended boolean[] not null,
                asked boolean[] not null,
                total_pleasure integer not null,
                skips integer not null,
                expelled boolean not null,
                primary key (semester_id, day)
            );";

        await using NpgsqlConnection connection = await OpenAsync();
        await using NpgsqlCommand command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<long> StartSemesterAsync(int seed, IReadOnlyList<TeacherRule> rules)
    {
        await using NpgsqlConnection connection = await OpenAsync();
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync();

        long semesterId;

        await using (NpgsqlCommand insertSemester = new NpgsqlCommand(
            "insert into semesters (seed) values ($1) returning id", connection, transaction))
        {
            insertSemester.Parameters.AddWithValue(seed);
            semesterId = (long)await insertSemester.ExecuteScalarAsync();
        }

        for (int subject = 0; subject < rules.Count; subject++)
        {
            TeacherRule rule = rules[subject];

            await using NpgsqlCommand insertRule = new NpgsqlCommand(
                "insert into teacher_rules (semester_id, subject, kind, subject_a, subject_b) "
                + "values ($1, $2, $3, $4, $5)", connection, transaction);

            insertRule.Parameters.AddWithValue(semesterId);
            insertRule.Parameters.AddWithValue(subject);
            insertRule.Parameters.AddWithValue((int)rule.Kind);
            insertRule.Parameters.AddWithValue((int)rule.A);
            insertRule.Parameters.AddWithValue((int)rule.B);
            await insertRule.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        return semesterId;
    }

    public async Task SaveDayAsync(long semesterId, DayOutcome outcome)
    {
        bool[] attended = new bool[Subjects.Count];
        bool[] asked = new bool[Subjects.Count];

        foreach (Subject subject in Subjects.All)
        {
            attended[(int)subject] = outcome.Decision.GoesTo(subject);
            asked[(int)subject] = outcome.Asked.WasAsked(subject);
        }

        string sql = "insert into days (semester_id, day, attended, asked, total_pleasure, skips, expelled) "
            + "values ($1, $2, $3, $4, $5, $6, $7) "
            + "on conflict (semester_id, day) do update set " //TODO entity framework, dapper 
            + "attended = excluded.attended, asked = excluded.asked, "
            + "total_pleasure = excluded.total_pleasure, skips = excluded.skips, "
            + "expelled = excluded.expelled";

        await using NpgsqlConnection connection = await OpenAsync();
        await using NpgsqlCommand command = new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue(semesterId);
        command.Parameters.AddWithValue(outcome.Day);
        command.Parameters.AddWithValue(attended);
        command.Parameters.AddWithValue(asked);
        command.Parameters.AddWithValue(outcome.TotalPleasure);
        command.Parameters.AddWithValue(outcome.Skips);
        command.Parameters.AddWithValue(outcome.Expelled);

        await command.ExecuteNonQueryAsync();
    }

    public async Task FinishSemesterAsync(long semesterId, bool expelled)
    {
        await using NpgsqlConnection connection = await OpenAsync();
        await using NpgsqlCommand command = new NpgsqlCommand(
            "update semesters set finished = true, expelled = $2 where id = $1", connection);

        command.Parameters.AddWithValue(semesterId);
        command.Parameters.AddWithValue(expelled);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<SavedSemester> FindUnfinishedAsync()
    {
        long semesterId = -1;

        await using (NpgsqlConnection connection = await OpenAsync())
        await using (NpgsqlCommand command = new NpgsqlCommand(
            "select id from semesters where finished = false and expelled = false "
            + "order by id desc limit 1", connection))
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
                semesterId = reader.GetInt64(0);
        }

        if (semesterId < 0)
            return null;

        return await LoadAsync(semesterId);
    }

    public async Task<SavedSemester> LoadAsync(long semesterId)
    {
        SavedSemester saved = new SavedSemester();
        saved.Id = semesterId;

        await using NpgsqlConnection connection = await OpenAsync();

        await using (NpgsqlCommand command = new NpgsqlCommand(
            "select seed, finished, expelled from semesters where id = $1", connection))
        {
            command.Parameters.AddWithValue(semesterId);
            await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                return null;

            saved.Seed = reader.GetInt32(0);
            saved.Finished = reader.GetBoolean(1);
            saved.Expelled = reader.GetBoolean(2);
        }

        await using (NpgsqlCommand command = new NpgsqlCommand(
            "select kind, subject_a, subject_b from teacher_rules where semester_id = $1 "
            + "order by subject", connection))
        {
            command.Parameters.AddWithValue(semesterId);
            await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                saved.Rules.Add(new TeacherRule(
                    (RuleKind)reader.GetInt32(0),
                    (Subject)reader.GetInt32(1),
                    (Subject)reader.GetInt32(2)));
            }
        }

        await using (NpgsqlCommand command = new NpgsqlCommand(
            "select day, attended, asked, total_pleasure, skips, expelled from days "
            + "where semester_id = $1 order by day", connection))
        {
            command.Parameters.AddWithValue(semesterId);
            await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                SavedDay day = new SavedDay();
                day.Day = reader.GetInt32(0);
                day.Attended = reader.GetFieldValue<bool[]>(1);
                day.Asked = reader.GetFieldValue<bool[]>(2);
                day.TotalPleasure = reader.GetInt32(3);
                day.Skips = reader.GetInt32(4);
                day.Expelled = reader.GetBoolean(5);
                saved.Days.Add(day);
            }
        }

        return saved;
    }

    public async Task ClearAsync()
    {
        await using NpgsqlConnection connection = await OpenAsync();
        await using NpgsqlCommand command = new NpgsqlCommand(
            "truncate days, teacher_rules, semesters restart identity cascade", connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        NpgsqlConnection connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        return connection;
    }
}

public static class SemesterRestore
{
    public static void Apply(SavedSemester saved, IFaculty faculty, IStudent student, ISemester semester)
    {
        faculty.UseRules(saved.Rules);
        student.StartNewSemester();

        DayJournal yesterday = DayJournal.Empty();
        int lastDay = 0;

        foreach (SavedDay day in saved.Days)
        {
            if (day.Expelled)
                continue;

            student.SurviveDay(ToLessons(day));
            yesterday = ToJournal(day);
            lastDay = day.Day;
        }

        semester.RestoreDay(lastDay, yesterday);
    }

    public static DayLessons ToLessons(SavedDay day)
    {
        DayLessons lessons = new DayLessons();

        foreach (Subject subject in Subjects.All)
        {
            int index = (int)subject;

            if (!day.Attended[index])
                lessons.Set(subject, LessonResult.Skipped);
            else if (day.Asked[index])
                lessons.Set(subject, LessonResult.AttendedAsked);
            else
                lessons.Set(subject, LessonResult.AttendedNotAsked);
        }

        return lessons;
    }

    public static DayJournal ToJournal(SavedDay day)
    {
        DayJournal journal = DayJournal.Empty();
        foreach (Subject subject in Subjects.All)
            journal.SetAsked(subject, day.Asked[(int)subject]);
        return journal;
    }
}
