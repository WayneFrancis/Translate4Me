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
    var store = new ProgressStore(Path.Combine(directory, "progress.json"));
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
Console.WriteLine($"PASS: {courses.Count} courses, {courses.Sum(c => c.Lessons.Count)} lessons, {courses.Sum(c => c.Lessons.Sum(l => l.Phrases.Count))} phrases; answer checking, URL generation, progress persistence.");

static void Require(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
