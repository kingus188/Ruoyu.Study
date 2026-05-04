using Microsoft.Data.Sqlite;

namespace TeacherWebApi.Database;

public class TeacherDbService
{
    private readonly string _connectionString;
    private readonly ILogger<TeacherDbService> _logger;

    public TeacherDbService(IConfiguration configuration, ILogger<TeacherDbService> logger)
    {
        var dbPath = configuration["Database:Path"] ?? "data/teacher.db";
        var dir = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        _connectionString = $"Data Source={dbPath}";
        _logger = logger;

        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS teacher_accounts (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id TEXT,
                phone TEXT NOT NULL UNIQUE,
                username TEXT,
                created_at TEXT NOT NULL DEFAULT (datetime('now')),
                updated_at TEXT NOT NULL DEFAULT (datetime('now'))
            );
            CREATE INDEX IF NOT EXISTS idx_teacher_accounts_user_id ON teacher_accounts(user_id);
            CREATE INDEX IF NOT EXISTS idx_teacher_accounts_phone ON teacher_accounts(phone);
            """;
        command.ExecuteNonQuery();

        _logger.LogInformation("Teacher database initialized at: {Path}", _connectionString);
    }

    public bool IsTeacherByPhone(string phone)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(1) FROM teacher_accounts WHERE phone = @phone";
        command.Parameters.AddWithValue("@phone", phone);

        var count = Convert.ToInt64(command.ExecuteScalar());
        return count > 0;
    }

    public bool IsTeacherByUserId(string userId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(1) FROM teacher_accounts WHERE user_id = @userId";
        command.Parameters.AddWithValue("@userId", userId);

        var count = Convert.ToInt64(command.ExecuteScalar());
        return count > 0;
    }

    public void UpdateUserId(string phone, string userId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE teacher_accounts SET user_id = @userId, updated_at = datetime('now') WHERE phone = @phone AND (user_id IS NULL OR user_id != @userId)";
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@phone", phone);

        command.ExecuteNonQuery();
    }

    public List<TeacherAccount> GetAllTeachers()
    {
        var result = new List<TeacherAccount>();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, user_id, phone, username, created_at, updated_at FROM teacher_accounts ORDER BY created_at DESC";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new TeacherAccount
            {
                Id = reader.GetInt64(0),
                UserId = reader.IsDBNull(1) ? null : reader.GetString(1),
                Phone = reader.GetString(2),
                Username = reader.IsDBNull(3) ? null : reader.GetString(3),
                CreatedAt = reader.GetDateTime(4),
                UpdatedAt = reader.GetDateTime(5)
            });
        }

        return result;
    }

    public TeacherAccount? GetByPhone(string phone)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, user_id, phone, username, created_at, updated_at FROM teacher_accounts WHERE phone = @phone";
        command.Parameters.AddWithValue("@phone", phone);

        using var reader = command.ExecuteReader();
        if (reader.Read())
        {
            return new TeacherAccount
            {
                Id = reader.GetInt64(0),
                UserId = reader.IsDBNull(1) ? null : reader.GetString(1),
                Phone = reader.GetString(2),
                Username = reader.IsDBNull(3) ? null : reader.GetString(3),
                CreatedAt = reader.GetDateTime(4),
                UpdatedAt = reader.GetDateTime(5)
            };
        }

        return null;
    }

    public TeacherAccount AddTeacher(string phone, string? username = null)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO teacher_accounts (phone, username) VALUES (@phone, @username); SELECT last_insert_rowid();";
        command.Parameters.AddWithValue("@phone", phone);
        command.Parameters.AddWithValue("@username", (object?)username ?? DBNull.Value);

        var id = Convert.ToInt64(command.ExecuteScalar());

        return new TeacherAccount
        {
            Id = id,
            Phone = phone,
            Username = username,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public bool RemoveTeacher(string phone)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM teacher_accounts WHERE phone = @phone; SELECT changes();";
        command.Parameters.AddWithValue("@phone", phone);

        var changes = Convert.ToInt64(command.ExecuteScalar());
        return changes > 0;
    }
}
