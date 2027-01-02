using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Translate4Me.Core;

public sealed record Course(string Id, string Name, string SourceLanguage, string TargetLanguage,
    string SpeechCulture, string Description, List<Lesson> Lessons);
public sealed record Lesson(string Id, string Title, string Goal, string Explanation, List<Phrase> Phrases,
    List<GrammarPoint>? Grammar = null, List<Phrase>? Vocabulary = null);
public sealed record GrammarPoint(string Title, string Explanation, List<GrammarExample> Examples);
public sealed record GrammarExample(string Text, string Meaning);
public sealed record Phrase(string Id, string Text, string Meaning, string Note, List<string>? AcceptedAnswers = null, List<string>? AcceptedMeanings = null);

public static class CourseCatalog
{
    public static IReadOnlyList<Course> Load(string directory)
    {
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"Course directory not found: {directory}");
        var courses = new List<Course>();
        foreach (var path in Directory.EnumerateFiles(directory, "*.json").Order())
        {
            try
            {
                var course = JsonSerializer.Deserialize<Course>(File.ReadAllText(path),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? throw new InvalidDataException("Course is empty.");
                Validate(course);
                if (courses.Any(c => c.Id == course.Id))
                    throw new InvalidDataException($"Duplicate course ID: {course.Id}");
                courses.Add(course);
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or CultureNotFoundException)
            {
                throw new InvalidDataException($"Invalid course file {Path.GetFileName(path)}: {ex.Message}", ex);
            }
        }
        if (courses.Count == 0) throw new InvalidDataException("No courses were found.");
        return courses;
    }

    public static void Validate(Course course)
    {
        Require(course.Id, course.Name, course.SourceLanguage, course.TargetLanguage, course.SpeechCulture,
            course.Description);
        _ = CultureInfo.GetCultureInfo(course.SpeechCulture);
        if (course.Lessons is not { Count: > 0 }) throw new InvalidDataException("Course needs at least one lesson.");
        Unique(course.Lessons.Select(x => x.Id), "lesson");
        foreach (var lesson in course.Lessons)
        {
            Require(lesson.Id, lesson.Title, lesson.Goal, lesson.Explanation);
            if (lesson.Phrases is not { Count: > 0 }) throw new InvalidDataException("Lesson needs phrases.");
            Unique(lesson.Phrases.Select(x => x.Id), "phrase");
            foreach (var phrase in lesson.Phrases) ValidatePhrase(phrase);
            if (lesson.Vocabulary is not null)
            {
                Unique(lesson.Vocabulary.Select(v => v.Id), "vocabulary");
                foreach (var word in lesson.Vocabulary) ValidatePhrase(word);
            }
            foreach (var point in lesson.Grammar ?? [])
            {
                Require(point.Title, point.Explanation);
                if (point.Examples is not { Count: > 0 }) throw new InvalidDataException("Grammar point needs examples.");
                foreach (var example in point.Examples) Require(example.Text, example.Meaning);
            }
        }
    }

    private static void ValidatePhrase(Phrase phrase)
    {
        Require(phrase.Id, phrase.Text, phrase.Meaning, phrase.Note);
        foreach (var answer in phrase.AcceptedAnswers ?? []) Require(answer);
        foreach (var meaning in phrase.AcceptedMeanings ?? []) Require(meaning);
    }

    private static void Require(params string?[] values)
    {
        if (values.Any(string.IsNullOrWhiteSpace)) throw new InvalidDataException("Required text is missing.");
    }

    private static void Unique(IEnumerable<string> ids, string type)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
            if (!seen.Add(id)) throw new InvalidDataException($"Duplicate {type} ID: {id}");
    }
}

public static class AnswerChecker
{
    // Ignore casing, whitespace and punctuation, but preserve meaningful accents.
    public static string Normalize(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        var builder = new StringBuilder();
        foreach (var rune in normalized.EnumerateRunes())
            if (!Rune.IsPunctuation(rune))
                builder.Append(Rune.IsWhiteSpace(rune) ? " " : rune.ToString());
        return string.Join(" ", builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public static bool IsCorrect(string answer, Phrase phrase) =>
        !string.IsNullOrWhiteSpace(answer) &&
        new[] { phrase.Text }.Concat(phrase.AcceptedAnswers ?? []).Any(x => Normalize(x) == Normalize(answer));

    // Parenthetical notes in English glosses indicate register or speaker gender,
    // not words the learner needs to type. Slash-separated glosses are alternatives.
    public static IReadOnlyList<string> EnglishAnswers(Phrase phrase)
    {
        static string RemoveNotes(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\s*\([^)]*\)", "").Trim();
        return new[] { phrase.Meaning }.Concat(phrase.AcceptedMeanings ?? [])
            .SelectMany(value => new[] { value, RemoveNotes(value) }.Concat(RemoveNotes(value).Split(" / ")))
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static bool IsEnglishCorrect(string answer, Phrase phrase) =>
        !string.IsNullOrWhiteSpace(answer) && EnglishAnswers(phrase).Any(x => Normalize(x) == Normalize(answer));
}

public static class GoogleTranslate
{
    public static Uri BuildUrl(string source, string target, string text)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
            throw new ArgumentException("Select source and target languages.");
        return new Uri("https://translate.google.com/?sl=" + Uri.EscapeDataString(source)
            + "&tl=" + Uri.EscapeDataString(target) + "&text=" + Uri.EscapeDataString(text) + "&op=translate");
    }
}
