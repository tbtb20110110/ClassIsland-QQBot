using System.Text.Json;

namespace ClassIsland.QQBot.Services;

public sealed record QQAssignment(
    string Id,
    string Subject,
    string Description,
    DateTime DueDate,
    string CreatedBy,
    DateTimeOffset CreatedAt);

public sealed record QQAssignmentSubmission(
    string AssignmentId,
    string UserOpenId,
    string Content,
    DateTimeOffset SubmittedAt);

/// <summary>Local assignment and submission store. Data remains on the ClassIsland host.</summary>
public sealed class QQAssignmentService
{
    private sealed class StoreData
    {
        public List<QQAssignment> Assignments { get; set; } = [];
        public List<QQAssignmentSubmission> Submissions { get; set; } = [];
    }

    private readonly string _path;
    private readonly object _sync = new();
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public QQAssignmentService(string configFolder)
    {
        var folder = Path.Combine(configFolder, "Assignments");
        Directory.CreateDirectory(folder);
        _path = Path.Combine(folder, "assignments.json");
    }

    public QQAssignment Create(string subject, string description, DateTime dueDate, string creatorOpenId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentException.ThrowIfNullOrWhiteSpace(creatorOpenId);
        subject = subject.Trim();
        description = description.Trim();
        if (subject.Length > 40) throw new ArgumentException("科目名称不能超过 40 个字符。");
        if (description.Length > 2000) throw new ArgumentException("作业内容不能超过 2000 个字符。");
        if (dueDate.Date < DateTime.Today) throw new ArgumentException("截止日期不能早于今天。");

        lock (_sync)
        {
            var data = LoadCore();
            var assignment = new QQAssignment(
                Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
                subject, description, dueDate.Date, creatorOpenId, DateTimeOffset.Now);
            data.Assignments.Add(assignment);
            SaveCore(data);
            return assignment;
        }
    }

    public IReadOnlyList<QQAssignment> List()
    {
        lock (_sync)
            return LoadCore().Assignments.OrderBy(a => a.DueDate).ThenByDescending(a => a.CreatedAt).ToArray();
    }

    public QQAssignment? Find(string id)
    {
        lock (_sync)
            return LoadCore().Assignments.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }

    public void Submit(string assignmentId, string userOpenId, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userOpenId);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        content = content.Trim();
        if (content.Length > 4000) throw new ArgumentException("提交内容不能超过 4000 个字符。");

        lock (_sync)
        {
            var data = LoadCore();
            if (!data.Assignments.Any(a => a.Id.Equals(assignmentId, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("未找到该作业编号。");
            data.Submissions.RemoveAll(s =>
                s.AssignmentId.Equals(assignmentId, StringComparison.OrdinalIgnoreCase) &&
                s.UserOpenId.Equals(userOpenId, StringComparison.Ordinal));
            data.Submissions.Add(new QQAssignmentSubmission(
                assignmentId.ToUpperInvariant(), userOpenId, content, DateTimeOffset.Now));
            SaveCore(data);
        }
    }

    public IReadOnlyList<QQAssignmentSubmission> GetSubmissions(string assignmentId)
    {
        lock (_sync)
            return LoadCore().Submissions
                .Where(s => s.AssignmentId.Equals(assignmentId, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(s => s.SubmittedAt)
                .ToArray();
    }

    private StoreData LoadCore()
    {
        try
        {
            if (!File.Exists(_path)) return new StoreData();
            return JsonSerializer.Deserialize<StoreData>(File.ReadAllText(_path)) ?? new StoreData();
        }
        catch
        {
            return new StoreData();
        }
    }

    private void SaveCore(StoreData data)
    {
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(data, Options));
        File.Move(temporary, _path, true);
    }
}
