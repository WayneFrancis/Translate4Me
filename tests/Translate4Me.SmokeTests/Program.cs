using Translate4Me.Core;

var courses = CourseCatalog.Load(Path.Combine(AppContext.BaseDirectory, "Courses"));
Require(courses.Any(c => c.TargetLanguage == "fr"), "French course missing");
Require(courses.Any(c => c.TargetLanguage == "zh-CN"), "Mandarin course missing");
foreach (var course in courses)
{
    Require(course.Lessons.Count >= 10, $"{course.Id}: course too short");
    Require(course.Lessons.Take(6).Select(l => l.Id).SequenceEqual(new[] { "greetings", "introductions", "numbers", "cafe", "directions", "conversation" }), $"{course.Id}: existing lesson IDs moved");
    Require(new[] { "transport", "shopping", "daily-routine", "clarification" }.All(id => course.Lessons.Any(l => l.Id == id)), $"{course.Id}: expanded curriculum missing");
    Require(course.Lessons.All(l => l.Phrases.Count >= 8), $"{course.Id}: lesson too short");
    Require(course.Lessons.All(l => l.Grammar is { Count: >= 2 } && l.Vocabulary is { Count: >= 6 }),
        $"{course.Id}: grammar or vocabulary missing");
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
    var vocab = firstLesson.Vocabulary![0];
    Require(ReviewScheduler.Eligible(french, legacy, vocabulary: true).Count == 0, "Unstudied vocabulary was due");
    ReviewScheduler.Record(legacy, firstLesson.Id, vocab.Id, false, now, vocabulary: true);
    Require(legacy.FindReview(firstLesson.Id, vocab.Id, true)?.DueUtc == now.AddMinutes(10), "Vocabulary retry not scheduled");
    Require(legacy.FindReview(firstLesson.Id, vocab.Id) is null, "Vocabulary entered phrase progress");
    Require(ReviewScheduler.Due(french, legacy, now.AddMinutes(10), true).Single().IsVocabulary, "Vocabulary due queue incorrect");
    var plan = LessonAssessment.Build(firstLesson, new Random(17));
    Require(plan.Count == firstLesson.Phrases.Count && plan.Select(q => q.Item.Phrase.Id).Distinct().Count() == plan.Count,
        "Assessment omitted or repeated phrases");
    Require(plan.Select(q => q.Kind).Distinct().Count() == 4, "Assessment did not mix all four modes");
    var attemptsBefore = review.Attempts;
    var result = LessonAssessment.Record(legacy, firstLesson.Id, 6, 8, now);
    Require(!result.Passed, "75% assessment incorrectly passed");
    LessonAssessment.Record(legacy, firstLesson.Id, 7, 8, now.AddMinutes(1));
    LessonAssessment.Record(legacy, firstLesson.Id, 5, 8, now.AddMinutes(2));
    Require(result.Passed && result.BestCorrect == 7 && result.LastCorrect == 5 && result.Attempts == 3, "Assessment history incorrect");
    Require(review.Attempts == attemptsBefore, "Assessment modified review schedule");

    migrated.Recognition = new RecognitionPreferences { Engine = RecognitionEngine.Compare, Model = WhisperModel.Small, GpuDevice = 1, KeepWhisperLoaded = true };
    migrated.SpeechPreferences["fr-FR"] = new SpeechPreference { Mode = VoiceMode.Random, NormalRate = 1, SlowRate = -5 };
    // Scripted conversation scores only first-try confirmed replies; reveals and
    // retries can advance but never alter the learned/review state.
    foreach (var course in courses)
    {
        var scenarios = DialogueCatalog.ForCulture(course.SpeechCulture);
        Require(scenarios.Count == 3 && scenarios.Select(d => d.Id).Distinct().Count() == scenarios.Count,
            "Dialogue catalog missing or duplicate scenario IDs.");
        foreach (var scenario in scenarios)
        {
            Require(scenario.Turns.Count == 4 && scenario.Turns.All(t => !string.IsNullOrWhiteSpace(t.Partner) &&
                !string.IsNullOrWhiteSpace(t.PartnerMeaning) && !string.IsNullOrWhiteSpace(t.Reply.Note) &&
                !string.IsNullOrWhiteSpace(t.Reply.Meaning)), "Incomplete dialogue.");
            var session = new DialogueSession(scenario, course.SpeechCulture);
            Require(!session.Advance() && !session.Submit(" "), "Empty reply resolved a dialogue turn.");
            Require(session.Submit(session.Current!.Reply.AcceptedAnswers?.FirstOrDefault() ?? session.Current.Reply.Text),
                "Authored dialogue reply not accepted.");
            Require(!session.Submit(session.Current!.Reply.Text) && session.FirstTryCorrect == 1 && session.Advance(),
                "Double submit changed score or first advance failed.");
            session.Reveal();
            Require(session.Advance(), "Reveal did not enable advance.");
            Require(!session.Submit("invalid answer") && session.Submit(session.Current!.Reply.Text) && session.Advance(),
                "Retry did not resolve turn.");
            Require(session.Submit(session.Current!.Reply.Text) && session.Advance() && session.Completed &&
                session.FirstTryCorrect == 2 && !session.Advance(), "Dialogue completion/score incorrect.");
            var history = new ConversationHistory();
            history.Record(session, now);
            Require(history.IsValid() && history.Sessions == 1 && history.LastCorrect == 2 && history.BestTotal == 4,
                "Dialogue history incorrect.");
            migrated.ForCourse(course.Id).Conversations[scenario.Id] = history;
        }
    }
    Require(legacy.IsComplete(firstLesson.Id, firstPhrase.Id) && legacy.FindReview(firstLesson.Id, firstPhrase.Id) is not null,
        "Dialogue changed existing study state.");
    store.Save(migrated);
    var migratedAgain = store.Load();
    Require(migratedAgain.ForCourse(french.Id).Conversations["meeting"].LastCorrect == 2 &&
        migratedAgain.ForCourse("zh-mandarin-beginner").Conversations["coffee"].Sessions == 1,
        "Dialogue history failed persistence.");

    Require(migratedAgain.Recognition is { Engine: RecognitionEngine.Compare, Model: WhisperModel.Small, GpuDevice: 1, KeepWhisperLoaded: true },
        "Recognition preferences were not persisted");
    Require(migratedAgain.ForSpeech("fr-FR").Mode == VoiceMode.Random && migratedAgain.ForSpeech("fr-FR").SlowRate == -5,
        "Voice preference did not persist");
    Require(migratedAgain.ForSpeech("zh-CN").Mode == VoiceMode.Automatic, "Voice preference leaked between languages");
    Require(migratedAgain.ForCourse(french.Id).FindReview(firstLesson.Id, firstPhrase.Id)?.Attempts == 4,
        "Review history did not persist");
    Require(migratedAgain.ForCourse(french.Id).FindReview(firstLesson.Id, vocab.Id, true) is { Attempts: 1 }, "Vocabulary history lost");
    Require(migratedAgain.ForCourse(french.Id).Assessments[firstLesson.Id] is { Passed: true, BestCorrect: 7, Attempts: 3 },
        "Assessment history lost");
    var migratedCourse = migratedAgain.ForCourse(french.Id);
    var originalReview = migratedCourse.FindReview(firstLesson.Id, firstPhrase.Id)!;
    migratedCourse.Mark(firstLesson.Id, nextPhrase.Id);
    migratedCourse.Unmark(firstLesson.Id, firstPhrase.Id);
    migratedCourse.Unmark(firstLesson.Id, firstPhrase.Id); // Idempotent.
    migratedCourse.Unmark("missing-lesson", firstPhrase.Id);
    Require(!migratedCourse.IsComplete(firstLesson.Id, firstPhrase.Id) &&
        migratedCourse.IsComplete(firstLesson.Id, nextPhrase.Id) && migratedCourse.Count(firstLesson) == 1,
        "Unmark affected the wrong phrase or count");
    Require(ReferenceEquals(migratedCourse.FindReview(firstLesson.Id, firstPhrase.Id), originalReview) &&
        ReviewScheduler.Eligible(french, migratedCourse).Any(i => i.Phrase.Id == firstPhrase.Id),
        "Unmark removed the existing review history or review eligibility");
    store.Save(migratedAgain);
    var unmarked = store.Load().ForCourse(french.Id);
    Require(!unmarked.IsComplete(firstLesson.Id, firstPhrase.Id) && unmarked.Count(firstLesson) == 1 &&
        unmarked.FindReview(firstLesson.Id, firstPhrase.Id) is { Attempts: 4 } &&
        unmarked.FindReview(firstLesson.Id, firstPhrase.Id)!.DueUtc == originalReview.DueUtc &&
        unmarked.FindReview(firstLesson.Id, vocab.Id, true) is { Attempts: 1 } &&
        unmarked.Assessments[firstLesson.Id] is { Passed: true, Attempts: 3 },
        "Unmark or retained learning history did not persist");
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
    restored.Unmark(firstLesson.Id, firstPhrase.Id);
    Require(restored.Count(firstLesson) == 0 &&
        ReviewScheduler.Eligible(french, restored).Count == 0,
        "Unmarking an unreviewed phrase left it complete or due");
    restored.Mark(firstLesson.Id, firstPhrase.Id);
    Require(restored.Count(firstLesson) == 1, "Unmarked phrase could not be marked learned again");
}
finally { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }
foreach (var kind in new[] { PracticeKind.Listening, PracticeKind.Reading, PracticeKind.MeaningToPhrase })
{
    var q = PracticeQuestions.Create(french, new ReviewItem(firstLesson, firstPhrase, DateTimeOffset.MinValue), kind, new Random(23));
    Require(q.Choices.Length == 4 && q.Choices.Distinct().Count() == 4, "Practice options not unique");
    Require(q.IsCorrect(q.CorrectIndex), "Correct choice wasn't recognised");
    Require(q.Choices[q.CorrectIndex] == (kind == PracticeKind.MeaningToPhrase ? firstPhrase.Text : firstPhrase.Meaning),
        "Wrong correct option");
    if (kind == PracticeKind.Listening)
        Require(!q.Prompt.Contains(firstPhrase.Text) && !q.Prompt.Contains(firstPhrase.Meaning), "Listening prompt leaked answer");
}
var english = PracticeQuestions.Create(french, new ReviewItem(firstLesson, firstPhrase, DateTimeOffset.MinValue), PracticeKind.WriteEnglish);
Require(english.IsWritten && english.Choices.Length == 0 && english.Prompt == firstPhrase.Text, "English writing question exposed choices");
Require(english.IsCorrect("good morning") && english.IsCorrect("hello") && english.IsCorrect("good day") &&
    !english.IsCorrect("good night"), "English alternatives were not checked accurately");
var target = PracticeQuestions.Create(french, new ReviewItem(firstLesson, firstPhrase, DateTimeOffset.MinValue), PracticeKind.WriteTarget);
Require(target.IsWritten && target.IsCorrect("bonjour!") && !target.IsCorrect("good morning"), "Target writing accepted wrong answer");
var chinese = courses.Single(c => c.TargetLanguage == "zh-CN");
Require(AnswerChecker.IsCorrect("你好", chinese.Lessons[0].Phrases[0]), "Chinese writing check failed");
Require(!AnswerChecker.IsCorrect("ni hao", chinese.Lessons[0].Phrases[0]), "Chinese character exercise accepted pinyin");
var flash = PracticeQuestions.Create(french, new ReviewItem(firstLesson, firstLesson.Vocabulary![0], DateTimeOffset.MinValue, true), PracticeKind.FlashcardToEnglish);
Require(flash.IsFlashcard && flash.Choices.Length == 0 && flash.Prompt == firstLesson.Vocabulary[0].Text && !flash.IsCorrect(-1),
    "Flashcard leaked its answer or accepted an invalid index");

var speechPhrase = new Phrase("speech", "Je ne comprends pas.", "", "", ["Je comprends pas."]);
Require(TranscriptComparer.Compare(speechPhrase, "JE COMPRENDS PAS!", "fr-FR").IsMatch,
    "Accepted alternate speech transcript was not matched");
var frenchTranscript = TranscriptComparer.Compare(new("speech", "J’aime le café.", "", ""), "J'aime le thé", "fr-FR");
Require(frenchTranscript.DifferenceCount == 1 &&
    frenchTranscript.Tokens.Last() is { Expected: "café", Recognized: "thé", Difference: TranscriptDifference.Substitution },
    "French transcript substitution was not aligned");
var missingTranscript = TranscriptComparer.Compare(new("speech", "Je parle français.", "", ""), "Je français", "fr-FR");
Require(missingTranscript.Tokens.Any(t => t.Difference == TranscriptDifference.Missing && t.Expected == "parle"),
    "Missing recognized word was not identified");
var addedTranscript = TranscriptComparer.Compare(new("speech", "Bonjour", "", ""), "Oui bonjour", "fr-FR");
Require(addedTranscript.Tokens.Any(t => t.Difference == TranscriptDifference.Added && t.Recognized == "oui"),
    "Added recognized word was not identified");
Require(!TranscriptComparer.Compare(new("speech", "Bonjour", "", ""), "", "fr-FR").IsMatch,
    "Empty transcript was scored as matching");
Require(TranscriptComparer.Compare(new("speech", "你好！", "", ""), "你 好", "zh-CN").IsMatch &&
    !TranscriptComparer.Compare(new("speech", "你好！", "", ""), "你号", "zh-CN").IsMatch,
    "Mandarin character matching failed");

var recognition = new RecognitionPreferences { Engine = RecognitionEngine.Compare, Model = WhisperModel.LargeV3, UseGpu = false, GpuDevice = 2 };
Require(recognition.Validated() == recognition &&
    new RecognitionPreferences { Engine = (RecognitionEngine)99, Model = (WhisperModel)99, GpuDevice = 99 }.Validated()
        is { Engine: RecognitionEngine.Windows, Model: WhisperModel.Medium, GpuDevice: 15 },
    "Recognition preference defaults or validation failed");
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
// Local acoustic analysis is tested on generated (non-speech) signals before
// applying it to a real microphone. The tests assert measurements, not accent grades.
static float[] Signal(double seconds, Func<double, double> frequency, double lead = 0, double trail = 0)
{
    var data = new float[(int)((lead + seconds + trail) * AcousticAnalysis.SampleRate)];
    double phase = 0;
    for (int i = 0; i < data.Length; i++)
    {
        double t = i / (double)AcousticAnalysis.SampleRate - lead;
        if (t < 0 || t >= seconds) continue;
        phase += 2 * Math.PI * frequency(t / seconds) / AcousticAnalysis.SampleRate;
        data[i] = (float)(.2 * Math.Sin(phase));
    }
    return data;
}
var levelPitch = AcousticAnalysis.Analyze(Signal(.8, _ => 150, .25, .3));
Require(levelPitch.HasActiveAudio && levelPitch.StartSeconds is > .18 and < .31 &&
    levelPitch.ActiveSeconds is > .72 and < .9 && levelPitch.MedianPitchHz is > 148 and < 152 &&
    levelPitch.VoicedFraction > .85 && levelPitch.Contour?.Shape == PitchShape.Level,
    $"Level pitch or energy boundaries incorrect: {levelPitch}");
var risingPitch = AcousticAnalysis.Analyze(Signal(.85, f => 110 + 100 * f));
var fallingPitch = AcousticAnalysis.Analyze(Signal(.85, f => 210 - 100 * f));
var dippingPitch = AcousticAnalysis.Analyze(Signal(.9, f => f < .5 ? 185 - 160 * f : 105 + 150 * (f - .5)));
Require(risingPitch.Contour?.Shape == PitchShape.Rising && risingPitch.Contour.EarlyToLateSemitones > 3,
    "Rising pitch contour not measured.");
Require(fallingPitch.Contour?.Shape == PitchShape.Falling && fallingPitch.Contour.EarlyToLateSemitones < -3,
    "Falling pitch contour not measured.");
Require(dippingPitch.Contour?.Shape == PitchShape.Dipping, "Dipping pitch contour not measured.");
var silent = AcousticAnalysis.Analyze(new float[AcousticAnalysis.SampleRate]);
Require(!silent.HasActiveAudio && silent.MedianPitchHz is null && silent.Contour is null, "Silence was assigned pitch.");
var noiseRandom = new Random(2027);
var noise = AcousticAnalysis.Analyze(Enumerable.Range(0, AcousticAnalysis.SampleRate).Select(_ => (float)(noiseRandom.NextDouble() * .12 - .06)).ToArray());
Require(noise.MedianPitchHz is null && noise.VoicedFraction < .08 && noise.Contour is null, "Noise got a fabricated pitch contour.");
var separated = Signal(.4, _ => 130).Concat(new float[AcousticAnalysis.SampleRate / 4]).Concat(Signal(.4, _ => 160)).ToArray();
var gap = AcousticAnalysis.Analyze(separated);
Require(gap.Pauses == 1 && gap.LongestPauseSeconds > .16 &&
    gap.Frames.Any(f => f.PitchHz is null && f.Seconds > .45 && f.Seconds < .6), "Quiet gap was filled or not counted.");
using (var cancelled = new CancellationTokenSource())
{
    cancelled.Cancel();
    try { AcousticAnalysis.Analyze(Signal(.5, _ => 120), cancellation: cancelled.Token); throw new Exception("Cancelled acoustic analysis ran."); }
    catch (OperationCanceledException) { }
}
// Synthetic voiced resonator with known spectral formants. This is not a
// human vowel; tolerate estimator resolution, but reject grossly wrong estimates.
static float[] ResonantSignal()
{
    const int rate = AcousticAnalysis.SampleRate;
    double[] samples = new double[rate];
    // Repeat glottal-like impulses at 125 Hz, passing through three resonators.
    for (int i = 0; i < samples.Length; i += 128) samples[i] = 1;
    foreach (var (frequency, bandwidth) in new[] { (550.0, 85.0), (1650.0, 120.0), (2700.0, 180.0) })
    {
        double r = Math.Exp(-Math.PI * bandwidth / rate), a = 2 * r * Math.Cos(2 * Math.PI * frequency / rate), b = -r * r;
        double y1 = 0, y2 = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double y = samples[i] + a * y1 + b * y2;
            samples[i] = y;
            y2 = y1; y1 = y;
        }
    }
    double max = samples.Max(v => Math.Abs(v));
    return samples.Select(v => (float)(.3 * v / max)).ToArray();
}
var resonant = AcousticAnalysis.Analyze(ResonantSignal(), estimateVowel: true);
Require(resonant.Vowel is { F1Hz: > 350 and < 800, F2Hz: > 1250 and < 1950 }, $"Synthetic resonances not recovered: {resonant.Vowel}");
Require(AcousticAnalysis.Analyze(new float[16000], estimateVowel: true).Vowel is null, "Silence assigned formants.");

var drillGroups = SoundDrills.All;
Require(drillGroups.Count >= 12 && drillGroups.Select(g => g.Id).Distinct().Count() == drillGroups.Count &&
    drillGroups.All(g => g.Targets.Count >= 2 && g.Targets.Select(t => t.Id).Distinct().Count() == g.Targets.Count &&
        g.Targets.All(t => !string.IsNullOrWhiteSpace(t.Cue) && !string.IsNullOrWhiteSpace(t.Text))),
    "Invalid sound drill catalogue.");
Require(SoundDrills.ForCulture("fr-FR").Count >= 5 && SoundDrills.ForCulture("zh-CN").Count >= 5 &&
    SoundDrills.ForCulture("en-US").Count == 0, "Sound drill culture filtering incorrect.");
var vowelDrill = SoundDrills.All.Single(g => g.Id == "fr-vowels-l");
var frontRounded = vowelDrill.Targets.Single(t => t.Role == VowelRole.FrontRounded);
var backRounded = vowelDrill.Targets.Single(t => t.Role == VowelRole.BackRounded);
var contrast = new VowelContrastSession();
contrast.Reset(vowelDrill);
contrast.Record(vowelDrill, frontRounded, 1, new(380, 1800, 8));
contrast.Record(vowelDrill, frontRounded, 1, new(380, 1800, 8));
Require(contrast.Points(vowelDrill).Single().Recordings == 1 && contrast.Suggestion(vowelDrill).Contains("two separate"),
    "Repeating a comparison was counted as a new independent vowel recording.");
contrast.Record(vowelDrill, frontRounded, 2, new(390, 1840, 8));
contrast.Record(vowelDrill, backRounded, 3, new(410, 1750, 8));
contrast.Record(vowelDrill, backRounded, 4, new(400, 1740, 8));
Require(contrast.Points(vowelDrill).Count == 2 && contrast.Suggestion(vowelDrill).Contains("similar estimated F2") &&
    contrast.Suggestion(vowelDrill).Contains("measurement uncertainty"), "Within-speaker contrast did not provide a qualified observation.");
contrast.Record(vowelDrill, backRounded, 5, new(400, 800, 8));
Require(contrast.Suggestion(vowelDrill).Contains("vary between your takes"), "Unstable vowel estimates were treated as reliable.");
contrast.Reset(vowelDrill);
Require(contrast.Points(vowelDrill).Count == 0, "Vowel session reset retained old measurements.");
var tones = SoundDrills.All.Single(g => g.Id == "zh-ma-tones");
Require(tones.Targets.Select(t => t.Tone).Distinct().Count() == 4, "Mandarin four-tone drill incomplete.");
var soundProgress = new CourseProgress();
var soundNow = DateTimeOffset.UtcNow;
var soundQuestion = SoundPractice.Next(tones, soundProgress, soundNow, true, random: new Random(11))!;
Require(soundQuestion.Choices.Count == 4 && soundQuestion.Choices.Contains(soundQuestion.Answer), "Sound question choices incomplete.");
var wrongSound = soundQuestion.Choices.First(c => !soundQuestion.IsCorrect(c));
var missedSound = SoundPractice.Record(soundProgress, soundQuestion, wrongSound, soundNow);
Require(missedSound.Correct == 0 && missedSound.DueUtc == soundNow.AddMinutes(10) && soundProgress.Reviews.Count == 0 &&
    soundProgress.VocabularyReviews.Count == 0 && soundProgress.Completed.Count == 0, "Sound review leaked into course learning history.");
var nextSound = SoundPractice.Next(tones, soundProgress, soundNow, true, soundQuestion.Answer.Id, new Random(12))!;
Require(nextSound.Answer.Id != soundQuestion.Answer.Id, "Not-yet-due sound was selected.");
var correctSound = SoundPractice.Record(soundProgress, nextSound, nextSound.Answer, soundNow);
Require(correctSound.Correct == 1 && correctSound.Streak == 1 && correctSound.DueUtc == soundNow.AddDays(1), "Sound spacing history incorrect.");
var savedSound = new LearningProgress();
savedSound.Courses["zh-mandarin-beginner"] = soundProgress;
var soundFile = Path.Combine(Path.GetTempPath(), "t4m-sound-" + Guid.NewGuid().ToString("N"), "progress.json");
try
{
    var soundStore = new ProgressStore(soundFile);
    soundStore.Save(savedSound);
    var reopened = soundStore.Load().ForCourse("zh-mandarin-beginner");
    Require(reopened.FindSoundReview(tones.Id, nextSound.Answer.Id) is { Attempts: 1, Correct: 1 } &&
        reopened.FindSoundReview(tones.Id, soundQuestion.Answer.Id) is { Attempts: 1, Correct: 0 },
        "Sound listening history failed persistence.");
}
finally { Directory.Delete(Path.GetDirectoryName(soundFile)!, true); }

Console.WriteLine($"PASS: {courses.Count} courses, {courses.Sum(c => c.Lessons.Count)} lessons, {courses.Sum(c => c.Lessons.Sum(l => l.Phrases.Count))} phrases; answer checking, URL generation, legacy migration, spaced review, written translations, flashcards, grammar content, assessment history, voice selection, completion undo, transcript alignment, recognition preferences, acoustic pitch/timing, vowel resonance and independent contrast trials, sound listening schedules, scripted dialogues and separate first-try conversation history, and progress persistence.");

static void Require(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
