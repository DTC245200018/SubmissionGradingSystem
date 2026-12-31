using EduSubmit.Contracts;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Chuỗi kết nối lấy từ cấu hình bên ngoài, không viết cứng trong mã nguồn.
var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:Postgres.");

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<SubmissionRepository>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

await app.Services.GetRequiredService<SubmissionRepository>().InitializeAsync();

// Xem danh sách bài tập.
app.MapGet("/assignments", async (SubmissionRepository repository) =>
    Results.Ok(await repository.GetAssignmentsAsync()));

// Nộp bài.
app.MapPost("/assignments/{id:int}/submissions", async (
    int id,
    SubmitAssignmentRequest request,
    SubmissionRepository repository,
    RabbitMqPublisher publisher,
    ILogger<Program> logger) =>
{
    if (string.IsNullOrWhiteSpace(request.StudentId) || string.IsNullOrWhiteSpace(request.AnswerText))
        return Results.BadRequest(new ApiError("INVALID_SUBMISSION", "Thiếu mã sinh viên hoặc nội dung bài làm."));

    if (!await repository.AssignmentExistsAsync(id))
        return Results.NotFound(new ApiError("ASSIGNMENT_NOT_FOUND", "Không tìm thấy bài tập."));

    var submission = new SubmissionDto(
        Guid.NewGuid(), id, request.StudentId.Trim(), request.AnswerText.Trim(),
        SubmissionStatuses.Submitted, null, null, DateTimeOffset.UtcNow, null);

    // Lưu vào database trước, sau đó mới gửi vào hàng đợi.
    await repository.AddAsync(submission);

    try
    {
        await publisher.PublishAsync(new GradingJobMessage(submission.Id));
    }
    catch (Exception ex)
    {
        // Bài đã lưu trong database nên không mất; phần gửi lại sẽ bổ sung sau.
        logger.LogError(ex, "Chưa đưa được bài {SubmissionId} vào hàng đợi", submission.Id);
    }

    logger.LogInformation("Đã nhận bài nộp {SubmissionId} của {StudentId}", submission.Id, submission.StudentId);

    return Results.Created($"/submissions/{submission.Id}", submission);
});

// Xem một bài nộp.
app.MapGet("/submissions/{id:guid}", async (Guid id, SubmissionRepository repository) =>
    await repository.GetByIdAsync(id) is { } submission
        ? Results.Ok(submission)
        : Results.NotFound(new ApiError("SUBMISSION_NOT_FOUND", "Không tìm thấy bài nộp.")));

// Xem các bài nộp của một sinh viên.
app.MapGet("/students/{studentId}/submissions", async (string studentId, SubmissionRepository repository) =>
    Results.Ok(await repository.GetByStudentAsync(studentId)));

app.Run();