using System.Text.Json.Serialization;

namespace Translate4Me.Core;

public sealed class AssessmentHistory
{
    public int Attempts { get; set; }
    public int LastCorrect { get; set; }
    public int LastTotal { get; set; }
    public int BestCorrect { get; set; }
    public int BestTotal { get; set; }
    public DateTimeOffset LastCompletedUtc { get; set; }

    [JsonIgnore]
    public bool Passed => BestTotal > 0 && (long)BestCorrect * 100 >= (long)BestTotal * LessonAssessment.PassPercent;

    public bool IsValid() =>
        Attempts >= 0 && LastTotal >= 0 && BestTotal >= 0 &&
        LastCorrect >= 0 && LastCorrect <= LastTotal &&
        BestCorrect >= 0 && BestCorrect <= BestTotal &&
        (Attempts == 0 ? LastTotal == 0 && BestTotal == 0 : LastTotal > 0 && BestTotal > 0);
}

public sealed record AssessmentQuestion(ReviewItem Item, PracticeKind Kind);

public static class LessonAssessment
{
    public const int PassPercent = 80;

    public static IReadOnlyList<AssessmentQuestion> Build(Lesson lesson, Random? random = null)
    {
        random ??= Random.Shared;
        PracticeKind[] kinds = [PracticeKind.Reading, PracticeKind.MeaningToPhrase, PracticeKind.WriteEnglish, PracticeKind.WriteTarget];
        var shuffled = lesson.Phrases.OrderBy(_ => random.Next()).ToArray();
        return shuffled.Select((phrase, i) => new AssessmentQuestion(
            new ReviewItem(lesson, phrase, DateTimeOffset.MinValue), kinds[i % kinds.Length])).ToArray();
    }

    public static AssessmentHistory Record(CourseProgress course, string lessonId, int correct, int total, DateTimeOffset now)
    {
        if (total <= 0 || correct < 0 || correct > total)
            throw new ArgumentOutOfRangeException(nameof(correct), "Invalid assessment score.");
        if (!course.Assessments.TryGetValue(lessonId, out var history)) course.Assessments[lessonId] = history = new();
        history.Attempts++;
        history.LastCorrect = correct;
        history.LastTotal = total;
        history.LastCompletedUtc = now.ToUniversalTime();
        if (history.BestTotal == 0 || (long)correct * history.BestTotal > (long)history.BestCorrect * total)
        {
            history.BestCorrect = correct;
            history.BestTotal = total;
        }
        return history;
    }
}
