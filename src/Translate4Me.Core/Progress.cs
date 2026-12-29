using System.Text.Json;

namespace Translate4Me.Core;

public sealed class LearningProgress
{
    public string? LastCourseId { get; set; }
    public Dictionary<string, CourseProgress> Courses { get; set; } = new(StringComparer.Ordinal);
    public CourseProgress ForCourse(string id)
    {
        if (!Courses.TryGetValue(id, out var progress)) Courses[id] = progress = new();
        return progress;
    }
}
public sealed class CourseProgress
{
    public string? LastLessonId { get; set; }
    public string? LastPhraseId { get; set; }
    public Dictionary<string, HashSet<string>> Completed { get; set; } = new(StringComparer.Ordinal);
    public bool IsComplete(string lessonId, string phraseId) => Completed.TryGetValue(lessonId, out var ids) && ids.Contains(phraseId);
    public void Mark(string lessonId, string phraseId)
    {
        if (!Completed.TryGetValue(lessonId, out var ids)) Completed[lessonId] = ids = new(StringComparer.Ordinal);
        ids.Add(phraseId);
    }
    public int Count(Lesson lesson) => lesson.Phrases.Count(p => IsComplete(lesson.Id, p.Id));
}

public sealed class ProgressStore(string path)
{
    public LearningProgress Load()
    {
        if (!File.Exists(path)) return new();
        var progress = JsonSerializer.Deserialize<LearningProgress>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Progress file is empty.");
        if (progress.Courses is null || progress.Courses.Values.Any(c => c is null || c.Completed is null ||
            c.Completed.Values.Any(v => v is null)))
            throw new InvalidDataException("Invalid progress data.");
        return progress;
    }

    public void Save(LearningProgress progress)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(progress, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, overwrite: true);
    }
}
