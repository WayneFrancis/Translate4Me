using Translate4Me.Core;

var courses = CourseCatalog.Load(Path.Combine(AppContext.BaseDirectory, "Courses"));
Require(courses.Any(c => c.TargetLanguage == "fr"), "French course missing");
Require(courses.Any(c => c.TargetLanguage == "zh-CN"), "Mandarin course missing");
foreach (var course in courses)
{
    Require(course.Lessons.Count >= 6, $"{course.Id}: course too short");
    Require(course.Lessons.All(l => l.Phrases.Count >= 8), $"{course.Id}: lesson too short");
    foreach (var phrase in course.Lessons.SelectMany(l => l.Phrases))
        Require(AnswerChecker.IsCorrect(phrase.Text, phrase), $"Exact match failed for {phrase.Id}");
}
var french = courses.Single(c => c.TargetLanguage == "fr");
var firstLesson = french.Lessons[0];
var firstPhrase = firstLesson.Phrases[0];
Require(AnswerChecker.IsCorrect(" bonjour! ", firstPhrase), "Case or punctuation normalization failed");
Require(!AnswerChecker.IsCorrect("bonsoir", firstPhrase), "Incorrect answer accepted");
Require(AnswerChecker.Normalize("École") == AnswerChecker.Normalize("E\u0301cole"), "Unicode normalization failed");
Require(AnswerChecker.Normalize("école") != AnswerChecker.Normalize("ecole"), "Accents should remain meaningful");
var url = GoogleTranslate.BuildUrl("zh-CN", "en", "你好 & café?");
Require(url.Host == "translate.google.com" && url.Scheme == "https", "Unexpected translation URL host");
Require(url.Query.Contains("sl=zh-CN") && url.Query.Contains("tl=en") && !url.Query.Contains("你好 &"), "URL encoding failed");
Require(Uri.UnescapeDataString(url.Query).Contains("你好 & café?"), "URL round-trip failed");

var directory = Path.Combine(Path.GetTempPath(), "Translate4Me-test-" + Guid.NewGuid().ToString("N"));
try
{
    var path = Path.Combine(directory, "progress.json");
    var store = new ProgressStore(path);
    Directory.CreateDirectory(directory);
    // This is the Phase 1 layout: no SpeechPreferences or Reviews keys.
    File.WriteAllText(path, """
        {"LastCourseId":"fr-beginner","Courses":{"fr-beginner":{"LastLessonId":"greetings","LastPhraseId":"p01","Completed":{"greetings":["p01"]}}}}
        """);
    var migrated = store.Load();
    var now = new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero);
    var legacy = migrated.ForCourse(french.Id);
    Require(legacy.IsComplete(firstLesson.Id, firstPhrase.Id), "Phase 1 completion was lost");
    Require(migrated.ForSpeech("fr-FR").SlowRate == -4, "Phase 1 playback default changed");
    Require(ReviewScheduler.Due(french, legacy, now).Count == 1, "Legacy learned phrase not due");
    var review = ReviewScheduler.Record(legacy, firstLesson.Id, firstPhrase.Id, true, now);
    Require(review.Streak == 1 && review.DueUtc == now.AddDays(1), "First successful review not scheduled for tomorrow");
    Require(ReviewScheduler.Due(french, legacy, now).Count == 0, "Reviewed phrase still due");
    ReviewScheduler.Record(legacy, firstLesson.Id, firstPhrase.Id, true, now.AddHours(1));
    Require(review.Streak == 1 && review.DueUtc == now.AddDays(1), "Early practice extended the interval");
    ReviewScheduler.Record(legacy, firstLesson.Id, firstPhrase.Id, true, now.AddDays(1));
    Require(review.Streak == 2 && review.DueUtc == now.AddDays(4), "Second due review did not extend to three days");
    ReviewScheduler.Record(legacy, firstLesson.Id, firstPhrase.Id, false, now.AddDays(2));
    Require(review.Streak == 0 && review.DueUtc == now.AddDays(2).AddMinutes(10), "Missed phrase not scheduled for retry");
    var nextPhrase = firstLesson.Phrases[1];
    ReviewScheduler.Record(legacy, firstLesson.Id, nextPhrase.Id, false, now);
    Require(!legacy.IsComplete(firstLesson.Id, nextPhrase.Id), "A missed phrase was marked learned");
    Require(ReviewScheduler.Due(french, legacy, now.AddMinutes(10)).Any(i => i.Phrase.Id == nextPhrase.Id),
        "Unlearned missed phrase was excluded from review");
    migrated.SpeechPreferences["fr-FR"] = new SpeechPreference { Mode = VoiceMode.Random, NormalRate = 1, SlowRate = -5 };
    store.Save(migrated);
    var migratedAgain = store.Load();
    Require(migratedAgain.ForSpeech("fr-FR").Mode == VoiceMode.Random && migratedAgain.ForSpeech("fr-FR").SlowRate == -5,
        "Voice preference did not persist");
    Require(migratedAgain.ForSpeech("zh-CN").Mode == VoiceMode.Automatic, "Voice preference leaked between languages");
    Require(migratedAgain.ForCourse(french.Id).FindReview(firstLesson.Id, firstPhrase.Id)?.Attempts == 4,
        "Review history did not persist");
    File.Delete(path);
    var progress = store.Load();
    progress.LastCourseId = french.Id;
    var current = progress.ForCourse(french.Id);
    current.LastLessonId = firstLesson.Id;
    current.LastPhraseId = firstPhrase.Id;
    current.Mark(firstLesson.Id, firstPhrase.Id);
    current.Mark(firstLesson.Id, firstPhrase.Id);
    Require(current.Count(firstLesson) == 1, "Repeated completion was counted twice");
    store.Save(progress);
    var restoredProgress = store.Load();
    Require(restoredProgress.LastCourseId == french.Id, "Selected course lost");
    var restored = restoredProgress.ForCourse(french.Id);
    Require(restored.LastLessonId == firstLesson.Id && restored.LastPhraseId == firstPhrase.Id, "Resume position lost");
    Require(restored.IsComplete(firstLesson.Id, firstPhrase.Id), "Learned state lost");
    Require(restored.Count(firstLesson) == 1, "Learned count wrong after saving");
    Require(!store.Load().ForCourse("different-course").IsComplete(firstLesson.Id, firstPhrase.Id), "Progress leaked between courses");
}
finally { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }
foreach (var kind in Enum.GetValues<PracticeKind>())
{
    var q = PracticeQuestions.Create(french, new ReviewItem(firstLesson, firstPhrase, DateTimeOffset.MinValue), kind, new Random(23));
    Require(q.Choices.Length == 4 && q.Choices.Distinct().Count() == 4, "Practice options not unique");
    Require(q.IsCorrect(q.CorrectIndex), "Correct choice wasn't recognised");
    Require(q.Choices[q.CorrectIndex] == (kind == PracticeKind.MeaningToPhrase ? firstPhrase.Text : firstPhrase.Meaning),
        "Wrong correct option");
    if (kind == PracticeKind.Listening)
        Require(!q.Prompt.Contains(firstPhrase.Text) && !q.Prompt.Contains(firstPhrase.Meaning), "Listening prompt leaked answer");
}
var voices = new VoiceDescriptor[]
{
    new("French Female", "fr-FR", SpeakerGender.Female),
    new("French Male", "fr-FR", SpeakerGender.Male),
    new("Canada French Male", "fr-CA", SpeakerGender.Male),
    new("Cantonese", "zh-HK", SpeakerGender.Male)
};
Require(VoiceSelector.Choose(voices, "fr-FR", new() { Mode = VoiceMode.Male }).Name == "French Male", "Male selection failed");
Require(VoiceSelector.Choose(voices, "fr-FR", new() { Mode = VoiceMode.Female }).Name == "French Female", "Female selection failed");
Require(VoiceSelector.Choose(voices, "fr-FR", new() { Mode = VoiceMode.Specific, VoiceName = "French Male" }).Name == "French Male",
    "Specific voice selection failed");
Require(VoiceSelector.Choose(voices, "fr-FR", new() { Mode = VoiceMode.Random }, "French Female", new Random(1)).Name == "French Male",
    "Random voice repeated the previous voice");
Require(VoiceSelector.Matching(voices, "zh-CN").Count == 0, "Mandarin voice incorrectly fell back to another Chinese dialect");
Require(VoiceSelector.Matching(voices, "fr-CH").Count == 3, "French regional fallback failed");
try
{
    VoiceSelector.Choose(voices, "fr-FR", new() { Mode = VoiceMode.Specific, VoiceName = "Unavailable" });
    throw new Exception("Missing preferred voice silently substituted another voice");
}
catch (InvalidOperationException) { }
Console.WriteLine($"PASS: {courses.Count} courses, {courses.Sum(c => c.Lessons.Count)} lessons, {courses.Sum(c => c.Lessons.Sum(l => l.Phrases.Count))} phrases; answer checking, URL generation, Phase 1 migration, spaced review, practice questions, voice selection and progress persistence.");

static void Require(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
