using EduSubmit.Contracts;
using Npgsql;

// Lớp chuyên làm việc với database, giúp Program.cs chỉ lo phần API.
public sealed class SubmissionRepository(NpgsqlDataSource dataSource)
{
    private const string SelectSubmission =
        "SELECT id, assignment_id, student_id, answer_text, status, score, feedback, submitted_at, graded_at FROM submissions";

    // Tạo bảng và dữ liệu mẫu nếu chưa có.
    public async Task InitializeAsync()
    {
        await using var command = dataSource.CreateCommand("""
            CREATE TABLE IF NOT EXISTS assignments (
                id INT PRIMARY KEY,
                title TEXT NOT NULL,
                description TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS submissions (
                id UUID PRIMARY KEY,
                assignment_id INT NOT NULL REFERENCES assignments(id),
                student_id TEXT NOT NULL,
                answer_text TEXT NOT NULL,
                status TEXT NOT NULL,
                score INT,
                feedback TEXT,
                submitted_at TIMESTAMPTZ NOT NULL,
                graded_at TIMESTAMPTZ
            );
            INSERT INTO assignments (id, title, description) VALUES
                (1, 'Bài tập REST API', 'Trình bày cách xây dựng RESTful API.'),
                (2, 'Bài tập RabbitMQ', 'Giải thích vai trò của hàng đợi thông điệp.')
            ON CONFLICT (id) DO NOTHING;
            """);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<List<AssignmentDto>> GetAssignmentsAsync()
    {
        await using var command = dataSource.CreateCommand(
            "SELECT id, title, description FROM assignments ORDER BY id");
        await using var reader = await command.ExecuteReaderAsync();

        var result = new List<AssignmentDto>();
        while (await reader.ReadAsync())
            result.Add(new AssignmentDto(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        return result;
    }

    public async Task<bool> AssignmentExistsAsync(int id)
    {
        await using var command = dataSource.CreateCommand("SELECT 1 FROM assignments WHERE id = @id");
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteScalarAsync() is not null;
    }

    public async Task AddAsync(SubmissionDto submission)
    {
        await using var command = dataSource.CreateCommand("""
            INSERT INTO submissions (id, assignment_id, student_id, answer_text, status, submitted_at)
            VALUES (@id, @assignmentId, @studentId, @answerText, @status, @submittedAt)
            """);
        command.Parameters.AddWithValue("id", submission.Id);
        command.Parameters.AddWithValue("assignmentId", submission.AssignmentId);
        command.Parameters.AddWithValue("studentId", submission.StudentId);
        command.Parameters.AddWithValue("answerText", submission.AnswerText);
        command.Parameters.AddWithValue("status", submission.Status);
        command.Parameters.AddWithValue("submittedAt", submission.SubmittedAt);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<SubmissionDto?> GetByIdAsync(Guid id)
    {
        await using var command = dataSource.CreateCommand($"{SelectSubmission} WHERE id = @id");
        command.Parameters.AddWithValue("id", id);
        return (await ReadSubmissionsAsync(command)).FirstOrDefault();
    }

    public async Task<List<SubmissionDto>> GetByStudentAsync(string studentId)
    {
        await using var command = dataSource.CreateCommand(
            $"{SelectSubmission} WHERE student_id = @studentId ORDER BY submitted_at DESC");
        command.Parameters.AddWithValue("studentId", studentId);
        return await ReadSubmissionsAsync(command);
    }

    // Chuyển các dòng dữ liệu thành đối tượng C#.
    private static async Task<List<SubmissionDto>> ReadSubmissionsAsync(NpgsqlCommand command)
    {
        await using var reader = await command.ExecuteReaderAsync();
        var result = new List<SubmissionDto>();
        while (await reader.ReadAsync())
        {
            result.Add(new SubmissionDto(
                reader.GetGuid(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetFieldValue<DateTimeOffset>(7),
                reader.IsDBNull(8) ? null : reader.GetFieldValue<DateTimeOffset>(8)));
        }
        return result;
    }
}