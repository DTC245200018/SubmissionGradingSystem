namespace EduSubmit.Contracts;

// Tên hàng đợi và exchange trên RabbitMQ, khai báo một chỗ để các service dùng thống nhất.
public static class MessagingNames
{
    // Hàng đợi công việc: Submission.Api gửi, Grading.Worker nhận.
    public const string GradingQueue = "edusubmit.grading.jobs";

    // Exchange sự kiện "đã chấm xong": Grading.Worker phát, Notification.Service nhận.
    public const string GradedExchange = "edusubmit.submission.graded";
}

// Các trạng thái của một bài nộp.
public static class SubmissionStatuses
{
    public const string Submitted = "Submitted"; // đã nộp, đang chờ chấm
    public const string Grading = "Grading";     // đang chấm
    public const string Graded = "Graded";       // đã chấm xong
    public const string Failed = "Failed";       // chấm lỗi
}

// Bài tập.
public sealed record AssignmentDto(int Id, string Title, string Description);

// Dữ liệu sinh viên gửi lên khi nộp bài.
public sealed record SubmitAssignmentRequest(string StudentId, string AnswerText);

// Thông tin đầy đủ của một bài nộp, dùng khi tra cứu.
public sealed record SubmissionDto(
    Guid Id,
    int AssignmentId,
    string StudentId,
    string AnswerText,
    string Status,
    int? Score,                 // null khi chưa chấm
    string? Feedback,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? GradedAt);

// Thông điệp công việc đưa vào hàng đợi chấm bài.
public sealed record GradingJobMessage(Guid SubmissionId);

// Sự kiện phát ra khi chấm xong.
public sealed record SubmissionGradedEvent(
    Guid SubmissionId,
    string StudentId,
    string Status,
    int? Score,
    string? Feedback,
    DateTimeOffset GradedAt);

// Định dạng lỗi trả về cho client.
public sealed record ApiError(string Code, string Message);