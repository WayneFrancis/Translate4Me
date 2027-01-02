namespace Translate4Me.Core;

public sealed class ReviewEntry
{
    public DateTimeOffset DueUtc { get; set; } = DateTimeOffset.MinValue;
    public int Streak { get; set; }
    public int Attempts { get; set; }
    public int Correct { get; set; }
}

public sealed record ReviewItem(Lesson Lesson, Phrase Phrase, DateTimeOffset DueUtc, bool IsVocabulary = false);
public enum PracticeKind { Listening, Reading, MeaningToPhrase, WriteEnglish, WriteTarget, FlashcardToEnglish, FlashcardToTarget }

public static class ReviewScheduler
{
    private static readonly int[] IntervalsDays = [1, 3, 7, 14, 30, 60];
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(10);

    // A completed Phase 1 phrase has no review entry and is immediately eligible.
    // Mistakes from practice are eligible even if the phrase has not been marked learned.
    public static IReadOnlyList<ReviewItem> Eligible(Course course, CourseProgress progress, bool vocabulary = false)
    {
        var result = new List<ReviewItem>();
        foreach (var lesson in course.Lessons)
        foreach (var phrase in vocabulary ? lesson.Vocabulary ?? [] : lesson.Phrases)
        {
            var entry = progress.FindReview(lesson.Id, phrase.Id, vocabulary);
            if (entry is not null || (!vocabulary && progress.IsComplete(lesson.Id, phrase.Id)))
                result.Add(new(lesson, phrase, entry?.DueUtc ?? DateTimeOffset.MinValue, vocabulary));
        }
        return result.OrderBy(v => v.DueUtc).ToArray();
    }

    public static IReadOnlyList<ReviewItem> Due(Course course, CourseProgress progress, DateTimeOffset now, bool vocabulary = false) =>
        Eligible(course, progress, vocabulary).Where(item => item.DueUtc <= now).ToArray();

    public static ReviewEntry Record(CourseProgress progress, string lessonId, string phraseId, bool correct, DateTimeOffset now, bool vocabulary = false)
    {
        var entry = progress.GetOrCreateReview(lessonId, phraseId, vocabulary);
        Apply(entry, correct, now);
        return entry;
    }

    internal static void Apply(ReviewEntry entry, bool correct, DateTimeOffset now)
    {
        now = now.ToUniversalTime();
        entry.Attempts++;
        if (!correct)
        {
            entry.Streak = 0;
            entry.DueUtc = now.Add(RetryDelay);
        }
        else
        {
            entry.Correct++;
            // Repeated early practice counts as an attempt, but does not artificially extend an interval.
            if (entry.DueUtc <= now)
            {
                var interval = IntervalsDays[Math.Min(entry.Streak, IntervalsDays.Length - 1)];
                entry.Streak = Math.Min(entry.Streak + 1, IntervalsDays.Length);
                entry.DueUtc = now.AddDays(interval);
            }
        }
    }
}

public sealed record PracticeQuestion(ReviewItem Item, PracticeKind Kind, string Prompt, string[] Choices, int CorrectIndex)
{
    public bool IsWritten => Kind is PracticeKind.WriteEnglish or PracticeKind.WriteTarget;
    public bool IsFlashcard => Kind is PracticeKind.FlashcardToEnglish or PracticeKind.FlashcardToTarget;
    public bool IsCorrect(int index) => index >= 0 && index < Choices.Length && index == CorrectIndex;
    public bool IsCorrect(string answer) => Kind switch
    {
        PracticeKind.WriteEnglish => AnswerChecker.IsEnglishCorrect(answer, Item.Phrase),
        PracticeKind.WriteTarget => AnswerChecker.IsCorrect(answer, Item.Phrase),
        _ => false
    };
}

public static class PracticeQuestions
{
    public static PracticeQuestion Create(Course course, ReviewItem item, PracticeKind kind, Random? random = null)
    {
        random ??= Random.Shared;
        if (kind is PracticeKind.WriteEnglish or PracticeKind.WriteTarget or PracticeKind.FlashcardToEnglish or PracticeKind.FlashcardToTarget)
        {
            var showTarget = kind is PracticeKind.WriteEnglish or PracticeKind.FlashcardToEnglish;
            return new(item, kind, showTarget ? item.Phrase.Text : item.Phrase.Meaning, [], -1);
        }

        string Answer(Phrase p) => kind == PracticeKind.MeaningToPhrase ? p.Text : p.Meaning;
        var correct = Answer(item.Phrase);
        var choices = new List<string> { correct };
        var seen = new HashSet<string>(StringComparer.Ordinal) { AnswerChecker.Normalize(correct) };
        var acceptedEnglish = AnswerChecker.EnglishAnswers(item.Phrase).Select(AnswerChecker.Normalize).ToHashSet(StringComparer.Ordinal);
        var promptKey = AnswerChecker.Normalize(kind == PracticeKind.MeaningToPhrase ? item.Phrase.Meaning : item.Phrase.Text);
        bool SamePrompt(Phrase p) => AnswerChecker.Normalize(kind == PracticeKind.MeaningToPhrase ? p.Meaning : p.Text) == promptKey;

        // Prefer distractors from the same lesson; exclude other phrases with the same prompt.
        void AddFrom(IEnumerable<Phrase> phrases)
        {
            foreach (var phrase in phrases.OrderBy(_ => random.Next()))
            {
                if (choices.Count == 4) return;
                if (SamePrompt(phrase)) continue;
                // Do not offer a distractor whose English answers overlap with the
                // expected meaning of a listening or reading question.
                if (kind != PracticeKind.MeaningToPhrase &&
                    AnswerChecker.EnglishAnswers(phrase).Select(AnswerChecker.Normalize).Any(acceptedEnglish.Contains)) continue;
                var answer = Answer(phrase);
                if (seen.Add(AnswerChecker.Normalize(answer))) choices.Add(answer);
            }
        }
        IEnumerable<Phrase> Items(Lesson lesson) => item.IsVocabulary ? lesson.Vocabulary ?? [] : lesson.Phrases;
        AddFrom(Items(item.Lesson));
        AddFrom(course.Lessons.Where(l => l.Id != item.Lesson.Id).SelectMany(Items));
        if (choices.Count < 2)
            throw new InvalidOperationException("This course needs at least two distinct answer choices.");
        // Fisher–Yates shuffle.
        for (var i = choices.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (choices[i], choices[j]) = (choices[j], choices[i]);
        }

        var prompt = kind switch
        {
            PracticeKind.Listening => "Listen to the phrase and choose its English meaning.",
            PracticeKind.Reading => item.Phrase.Text,
            _ => item.Phrase.Meaning
        };
        return new(item, kind, prompt, choices.ToArray(), choices.IndexOf(correct));
    }
}
