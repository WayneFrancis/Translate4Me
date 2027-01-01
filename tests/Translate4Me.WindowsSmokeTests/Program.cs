using Translate4Me.App;
using Translate4Me.Core;

namespace Translate4Me.WindowsSmokeTests;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var dataDirectory = Path.Combine(Path.GetTempPath(), "Translate4Me-WindowsSmoke-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var form = new MainForm(dataDirectory))
            {
                form.Show();
                Application.DoEvents();

                var courses = Find<ComboBox>(form, "CoursePicker");
                var lessons = Find<ListBox>(form, "LessonList");
                var source = Find<ComboBox>(form, "SourceLanguage");
                var target = Find<ComboBox>(form, "TargetLanguage");
                var phrase = Find<Label>(form, "PhraseText");
                var tabs = Find<TabControl>(form, "WorkspaceTabs");

                Require(courses.Items.Count >= 2, "Course selector was not populated.");
                Require(courses.SelectedItem is Course { Id: "fr-beginner" }, "French was not selected on fresh startup.");
                Require(lessons.SelectedIndex >= 0 && phrase.Text == "Bonjour", "First French lesson was not displayed.");
                Require(source.Items.Count > 1 && source.SelectedItem?.ToString() == "English", "Source language was not initialized.");
                Require(target.Items.Count > 1 && target.SelectedItem?.ToString() == "French", "Target language was not initialized.");
                Require(!target.Items.Cast<object>().Any(item => item.ToString() == "Detect language"), "Target offered automatic detection.");

                tabs.SelectedIndex = 1;
                Application.DoEvents();
                Require(source.SelectedItem?.ToString() == "English" && target.SelectedItem?.ToString() == "French", "Defaults changed after translation tab became visible.");
                tabs.SelectedIndex = 0;
                Application.DoEvents();

                courses.SelectedIndex = courses.Items.Cast<Course>().ToList().FindIndex(c => c.Id == "zh-mandarin-beginner");
                Application.DoEvents();
                Require(phrase.Text == "你好", "Changing to Mandarin did not load its first phrase.");
                Find<Button>(form, "MarkLearned").PerformClick();
                Application.DoEvents();
                Require(phrase.Text == "您好", "Mark learned did not advance to the second phrase.");
                var mark = Find<Button>(form, "MarkLearned");
                var previous = Find<Button>(form, "PreviousPhrase");
                var bar = Find<ProgressBar>(form, "LessonProgress");
                var overview = Find<Label>(form, "CourseOverview");
                previous.PerformClick();
                Application.DoEvents();
                Require(phrase.Text == "你好" && mark.Text == "Mark incomplete" && bar.Value == 1 &&
                    overview.Text.Contains("1/48 phrases learned") && lessons.Items[0]?.ToString()?.Contains("1/8") == true,
                    "Learned phrase did not display its undo action or updated counts.");
                mark.PerformClick();
                Application.DoEvents();
                Require(phrase.Text == "你好" && mark.Text == "Mark learned & next" && bar.Value == 0 &&
                    overview.Text.Contains("0/48 phrases learned") && lessons.Items[0]?.ToString()?.Contains("0/8") == true &&
                    Find<Label>(form, "LearnFeedback").Text.StartsWith("Marked incomplete"),
                    "Unmark did not stay on the phrase and reset the learned count.");
                mark.PerformClick();
                Application.DoEvents();
                Require(phrase.Text == "您好" && bar.Value == 1, "Marking again did not restore progress and advance.");
                // Existing learned Mandarin phrase should be immediately due.
                tabs.SelectedIndex = 2;
                Application.DoEvents();
                Require(tabs.SelectedTab?.Text == "Practice", "Practice tab missing.");
                Find<ComboBox>(form, "PracticeScope").SelectedIndex = 1;
                Find<Button>(form, "StartPractice").PerformClick();
                Application.DoEvents();
                var prompt = Find<Label>(form, "PracticePrompt");
                var choices = Find<ListBox>(form, "PracticeChoices");
                Require(choices.Items.Count == 4 && !prompt.Text.Contains("你好") && !prompt.Text.Contains("Hello"),
                    "Listening question was missing or revealed its answer.");
                var correctIndex = choices.Items.IndexOf("Hello");
                Require(correctIndex >= 0, "Correct listening option was absent.");
                choices.SelectedIndex = correctIndex;
                Find<Button>(form, "PracticeSubmit").PerformClick();
                Application.DoEvents();
                Require(prompt.Text.Contains("你好") && Find<Label>(form, "PracticeFeedback").Text.StartsWith("Correct"),
                    "Correct listening answer did not reveal feedback.");
                Find<Button>(form, "PracticeNext").PerformClick();
                Application.DoEvents();
                Require(prompt.Text == "Session complete", "Due review did not complete.");
                Find<Button>(form, "StartPractice").PerformClick();
                Application.DoEvents();
                Require(prompt.Text == "You're up to date!", "Reviewed phrase remained due.");

                // Extra practice does not alter the Learn workspace's resume location.
                Find<ComboBox>(form, "PracticeScope").SelectedIndex = 0;
                Find<ComboBox>(form, "PracticeKind").SelectedIndex = 1;
                Find<Button>(form, "StartPractice").PerformClick();
                Application.DoEvents();
                Require(choices.Items.Count == 4, "Reading practice was not created.");
                Find<Button>(form, "PracticeReveal").PerformClick();
                Application.DoEvents();
                Require(Find<Label>(form, "PracticeFeedback").Text.StartsWith("Answer revealed"), "Reveal was not recorded.");
                var mandarin = (Course)courses.SelectedItem!;
                var greeting = mandarin.Lessons[0];
                // Written questions in both directions, with correct answers supplied from the course.
                var written = Find<TextBox>(form, "WrittenAnswer");
                Find<ComboBox>(form, "PracticeKind").SelectedIndex = 3;
                Find<Button>(form, "StartPractice").PerformClick();
                Application.DoEvents();
                Require(written.Visible && !choices.Visible, "Written English exercise presented choices.");
                var englishQuestion = greeting.Phrases.Single(p => p.Text == prompt.Text);
                written.Text = englishQuestion.Meaning;
                Find<Button>(form, "PracticeSubmit").PerformClick();
                Application.DoEvents();
                Require(Find<Label>(form, "PracticeFeedback").Text.StartsWith("Correct"), "Written English answer not recognised.");
                Find<ComboBox>(form, "PracticeKind").SelectedIndex = 4;
                Find<Button>(form, "StartPractice").PerformClick();
                Application.DoEvents();
                var targetQuestion = greeting.Phrases.Single(p => p.Meaning == prompt.Text);
                written.Text = targetQuestion.Text;
                Find<Button>(form, "PracticeSubmit").PerformClick();
                Application.DoEvents();
                Require(Find<Label>(form, "PracticeFeedback").Text.StartsWith("Correct"), "Written Chinese answer not recognised.");

                // Grammar and vocabulary guide launches a vocabulary flashcard session.
                tabs.SelectedIndex = 4;
                Application.DoEvents();
                Require(tabs.SelectedTab?.Text == "Lesson guide" && Find<RichTextBox>(form, "GrammarText").Text.Contains("Tones"),
                    "Current lesson grammar was not shown.");
                Require(Find<ListBox>(form, "VocabularyList").Items.Count == 6, "Lesson guide vocabulary missing.");
                Find<Button>(form, "GuideFlashcards").PerformClick();
                Application.DoEvents();
                var word = greeting.Vocabulary!.Single(v => v.Text == prompt.Text);
                Require(!written.Visible && !choices.Visible, "Flashcard exposed answers.");
                Find<Button>(form, "PracticeReveal").PerformClick();
                Application.DoEvents();
                Require(prompt.Text.Contains(word.Meaning) && Find<Button>(form, "FlashcardKnew").Enabled,
                    "Flashcard could not be revealed and rated.");
                var store = new ProgressStore(Path.Combine(dataDirectory, "progress.json"));
                Require(store.Load().ForCourse(mandarin.Id).FindReview(greeting.Id, word.Id, true) is null,
                    "Turning a card over prematurely scheduled it.");
                Find<Button>(form, "FlashcardKnew").PerformClick();
                Application.DoEvents();
                Require(store.Load().ForCourse(mandarin.Id).FindReview(greeting.Id, word.Id, true) is { Correct: 1 },
                    "Self-rating vocabulary did not persist separately.");

                // Full mixed written assessment: no reveal, no writes to phrase review schedule.
                var reviewAttemptsBefore = store.Load().ForCourse(mandarin.Id).Reviews.Values.SelectMany(v => v.Values).Sum(v => v.Attempts);
                tabs.SelectedIndex = 4;
                Application.DoEvents();
                Find<Button>(form, "GuideAssessment").PerformClick();
                Application.DoEvents();
                Require(!Find<Button>(form, "PracticeReveal").Enabled, "Assessment allowed reveal.");
                for (int i = 0; i < greeting.Phrases.Count; i++)
                {
                    var item = greeting.Phrases.Single(p => p.Text == prompt.Text || p.Meaning == prompt.Text);
                    var expected = item.Text == prompt.Text ? item.Meaning : item.Text;
                    if (written.Visible) written.Text = expected;
                    else
                    {
                        choices.SelectedIndex = choices.Items.IndexOf(expected);
                        Require(choices.SelectedIndex >= 0, "Assessment expected answer missing.");
                    }
                    Find<Button>(form, "PracticeSubmit").PerformClick();
                    Application.DoEvents();
                    Require(Find<Label>(form, "PracticeFeedback").Text.StartsWith("Correct"), "Assessment answer not scored.");
                    Find<Button>(form, "PracticeNext").PerformClick();
                    Application.DoEvents();
                }
                Require(prompt.Text == "Assessment passed!", "Assessment did not finish as passed.");
                var assessed = store.Load().ForCourse(mandarin.Id);
                Require(assessed.Assessments[greeting.Id] is { Passed: true, LastCorrect: 8, Attempts: 1 }, "Assessment result not saved.");
                Require(assessed.Reviews.Values.SelectMany(v => v.Values).Sum(v => v.Attempts) == reviewAttemptsBefore,
                    "Assessment modified the review schedule.");
                // Open voice settings and change preferences without invoking a physical audio device.
                tabs.SelectedIndex = 3;
                Application.DoEvents();
                Require(Find<ComboBox>(form, "VoiceMode").Items.Count == 5, "Voice settings modes missing.");
                Find<ComboBox>(form, "VoiceMode").SelectedIndex = 4;
                Find<NumericUpDown>(form, "NormalRate").Value = 2;
                Find<NumericUpDown>(form, "SlowRate").Value = -5;
                Application.DoEvents();
                var data = new ProgressStore(Path.Combine(dataDirectory, "progress.json")).Load();
                Require(data.ForSpeech("zh-CN").Mode == VoiceMode.Random &&
                    data.ForSpeech("zh-CN").NormalRate == 2 && data.ForSpeech("zh-CN").SlowRate == -5,
                    "Voice settings did not save by language.");
                Require(data.ForSpeech("fr-FR").Mode == VoiceMode.Automatic, "Mandarin settings leaked to French.");
                Require(data.ForCourse("zh-mandarin-beginner").FindReview("greetings", "p01") is { Correct: >= 1 },
                    "Review result did not persist.");
                // Undo after recorded practice and an assessment: keep those independent results.
                tabs.SelectedIndex = 0;
                Application.DoEvents();
                previous.PerformClick();
                Application.DoEvents();
                Require(phrase.Text == "你好" && mark.Text == "Mark incomplete", "Revisited phrase was not learned.");
                mark.PerformClick();
                Application.DoEvents();
                var afterUndo = store.Load().ForCourse(mandarin.Id);
                Require(!afterUndo.IsComplete(greeting.Id, greeting.Phrases[0].Id) &&
                    afterUndo.FindReview(greeting.Id, greeting.Phrases[0].Id) is { Correct: >= 1 } &&
                    afterUndo.Assessments[greeting.Id].Passed && afterUndo.VocabularyReviews[greeting.Id].Count == 1,
                    "Unmark failed to save or discarded independent learning history.");
                Find<Button>(form, "NextPhrase").PerformClick();
                form.Close();
            }

            // Verify the actual recording format without a microphone.
            var pcm = new byte[32000];
            pcm[1] = 0x40; // One 16-bit sample with half-scale amplitude.
            var realClip = WindowsPronunciationAudio.CreateRecording(pcm);
            using (var wave = new NAudio.Wave.WaveFileReader(new MemoryStream(realClip.Wave)))
            {
                Require(wave.WaveFormat.SampleRate == 16000 && wave.WaveFormat.BitsPerSample == 16 &&
                    wave.WaveFormat.Channels == 1 && wave.Length == pcm.Length &&
                    realClip.Duration == TimeSpan.FromSeconds(1) && realClip.Peak == 0.5,
                    "Recorded WAV did not have the expected duration, format, data, or peak.");
            }
            Require(MainForm.DescribeTranscript(new("p", "Bonjour", "Hello", ""), new("", 1), "fr-FR").Contains("no words recognized"),
                "No transcript was not handled.");
            Require(MainForm.DescribeTranscript(new("p", "Bonjour", "Hello", ""), new("Bonsoir", 1), "fr-FR")
                .Contains("not detected pronunciation errors"), "Mismatched transcript claimed pronunciation errors.");

            var fakeAudio = new FakeAudio();
            var fakeRecognizer = new FakeRecognizer();
            using (var restored = new MainForm(dataDirectory, fakeAudio, fakeRecognizer))
            {
                restored.Show();
                Application.DoEvents();
                Require(Find<ComboBox>(restored, "CoursePicker").SelectedItem is Course { Id: "zh-mandarin-beginner" },
                    "Last selected course did not restore.");
                Require(Find<Label>(restored, "PhraseText").Text == "您好", "Last selected phrase did not restore.");
                Find<TabControl>(restored, "WorkspaceTabs").SelectedIndex = 3;
                Application.DoEvents();
                Require(Find<ComboBox>(restored, "VoiceMode").SelectedIndex == 4 &&
                    Find<NumericUpDown>(restored, "SlowRate").Value == -5, "Voice preferences did not restore.");
                var saved = new ProgressStore(Path.Combine(dataDirectory, "progress.json")).Load().ForCourse("zh-mandarin-beginner");
                Require(saved.Assessments["greetings"].Passed && saved.VocabularyReviews["greetings"].Count == 1,
                    "Assessment or vocabulary progress did not restore.");
                Require(!saved.IsComplete("greetings", "p01") && saved.FindReview("greetings", "p01") is { Correct: >= 1 },
                    "Unmarked state or retained review history did not restore.");
                Find<TabControl>(restored, "WorkspaceTabs").SelectedIndex = 0;
                Find<Button>(restored, "PreviousPhrase").PerformClick();
                Application.DoEvents();
                Require(Find<Label>(restored, "PhraseText").Text == "你好" &&
                    Find<Button>(restored, "MarkLearned").Text == "Mark learned & next" &&
                    Find<ProgressBar>(restored, "LessonProgress").Value == 0,
                    "Learn tab did not reflect unmarked state after restart.");
                // This harness pumps DoEvents rather than running Application.Run.
                // Explicitly install the UI synchronization context for asynchronous test continuations.
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                Control.CheckForIllegalCrossThreadCalls = true;
                // Exercise the real tab's UI state transitions without requiring an actual microphone/recognizer on CI.
                var restoredTabs = Find<TabControl>(restored, "WorkspaceTabs");
                restoredTabs.SelectedIndex = 5;
                Application.DoEvents();
                Require(restoredTabs.SelectedTab?.Text == "Pronunciation" &&
                    Find<Label>(restored, "PronunciationPhrase").Text == "你好", "Pronunciation target did not follow Learn.");
                var record = Find<Button>(restored, "PronunciationRecord");
                var stop = Find<Button>(restored, "PronunciationStop");
                var replay = Find<Button>(restored, "PronunciationReplay");
                var analyze = Find<Button>(restored, "PronunciationAnalyze");
                var status = Find<Label>(restored, "PronunciationStatus");
                var resultText = Find<TextBox>(restored, "PronunciationResult");
                var discard = Find<Button>(restored, "PronunciationDiscard");
                Require(record.Enabled && !replay.Enabled && !analyze.Enabled && fakeAudio.RecordCalls == 0,
                    "Pronunciation opened an input device automatically or offered actions without a clip.");
                record.PerformClick();
                Application.DoEvents();
                Require(fakeAudio.RecordCalls == 1 && stop.Enabled && !replay.Enabled && !record.Enabled,
                    "Recording state incorrect.");
                stop.PerformClick();
                PumpUntil(() => replay.Enabled && analyze.Enabled, "Recording did not finalize.");
                Require(status.Text.Contains("Recorded"), "Recording status not shown.");
                replay.PerformClick();
                PumpUntil(() => replay.Enabled, "Replay did not complete.");
                Require(fakeAudio.PlayCalls == 1, "Recording did not replay.");
                analyze.PerformClick();
                PumpUntil(() => resultText.Text.Contains("Recognized text matches"), "Recognized text was not displayed.");
                Require(fakeRecognizer.LastCulture == "zh-CN" && resultText.Text.Contains("does not establish correct pronunciation"),
                    "Recognition used the wrong culture or claimed pronunciation accuracy.");
                // Navigation drops the clip, retains Learn state, and does not auto-record.
                Find<Button>(restored, "PronunciationNext").PerformClick();
                Application.DoEvents();
                Require(Find<Label>(restored, "PronunciationPhrase").Text == "您好" && !replay.Enabled && !analyze.Enabled &&
                    resultText.Text.Length == 0 && fakeAudio.RecordCalls == 1, "Prior clip leaked to a different phrase.");
                record.PerformClick();
                PumpUntil(() => stop.Enabled && fakeAudio.RecordCalls == 2, "Second recording did not start.");
                stop.PerformClick();
                PumpUntil(() => replay.Enabled && analyze.Enabled, "Second recording did not finalize.");
                Application.DoEvents();
                fakeRecognizer.Defer = true;
                analyze.PerformClick();
                try
                {
                    PumpUntil(() => fakeRecognizer.Pending is not null && !record.Enabled, "Recognition did not enter its busy state.");
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"Second recognition transition: calls={fakeRecognizer.TranscribeCalls}, " +
                        $"pending={fakeRecognizer.Pending is not null}, record={record.Enabled}, analyze={analyze.Enabled}, " +
                        $"visible={analyze.Visible}, stop={stop.Enabled}, status={status.Text}, result={resultText.Text}", ex);
                }
                restoredTabs.SelectedIndex = 0; // Cancels recognition; a result that arrives late must not be displayed.
                fakeRecognizer.Pending!.TrySetResult(new SpeechTranscript("您好", 0));
                restoredTabs.SelectedIndex = 5;
                PumpUntil(() => record.Enabled, "Leaving during recognition did not release operation.");
                Require(resultText.Text.Length == 0 && !replay.Enabled && !analyze.Enabled,
                    "Stale recognition or audio leaked after leaving the tab.");
                record.PerformClick();
                restoredTabs.SelectedIndex = 0;
                restoredTabs.SelectedIndex = 5;
                PumpUntil(() => record.Enabled, "Leaving while recording did not stop capture.");
                Require(!replay.Enabled && !analyze.Enabled, "Abandoned recording survived navigation.");
                fakeRecognizer.Available = false;
                restoredTabs.SelectedIndex = 0;
                restoredTabs.SelectedIndex = 5;
                record.PerformClick();
                PumpUntil(() => stop.Enabled, "Recording without a recognizer did not start.");
                stop.PerformClick();
                PumpUntil(() => replay.Enabled && discard.Enabled, "Record/replay failed without a recognizer.");
                Application.DoEvents();
                Require(!analyze.Enabled && Find<Label>(restored, "PronunciationRecognizer").Text.Contains("No recognizer"),
                    "Missing recognizer did not leave recording and playback available.");
                discard.PerformClick();
                PumpUntil(() => !replay.Enabled && !analyze.Enabled && !discard.Enabled, "Discard retained recording.");
                Require(status.Text == "Recording discarded.", "Discard did not display its final status.");
                var afterSpeech = new ProgressStore(Path.Combine(dataDirectory, "progress.json")).Load().ForCourse("zh-mandarin-beginner");
                Require(!afterSpeech.IsComplete("greetings", "p01") &&
                    afterSpeech.FindReview("greetings", "p01")!.Attempts == saved.FindReview("greetings", "p01")!.Attempts &&
                    afterSpeech.Assessments["greetings"].Attempts == saved.Assessments["greetings"].Attempts,
                    "Pronunciation practice modified learned state or review/assessment records.");
                restored.Close();
            }

            Console.WriteLine("PASS: WinForms startup, language choices, course navigation, completion undo, pronunciation capture/recognition workflow, listening, writing, flashcards, grammar guide, scored assessment, due review, voice preference persistence, and resume.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            if (Directory.Exists(dataDirectory)) Directory.Delete(dataDirectory, recursive: true);
        }
    }

    private static void PumpUntil(Func<bool> predicate, string error)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!predicate() && DateTime.UtcNow < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
        Require(predicate(), error);
    }

    private sealed class FakeAudio : IPronunciationAudio
    {
        public int RecordCalls { get; private set; }
        public int PlayCalls { get; private set; }
        public IReadOnlyList<Microphone> Microphones() => [new(0, "Test microphone")];
        public async Task<RecordedSpeech> RecordAsync(int deviceNumber, CancellationToken stop)
        {
            RecordCalls++;
            try { await Task.Delay(Timeout.InfiniteTimeSpan, stop); }
            catch (OperationCanceledException) { }
            return new(new byte[64], TimeSpan.FromSeconds(1.2), 0.5);
        }
        public Task PlayAsync(RecordedSpeech recording, CancellationToken stop)
        {
            PlayCalls++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRecognizer : IPronunciationRecognizer
    {
        public bool Available { get; set; } = true;
        public bool Defer { get; set; }
        public int TranscribeCalls { get; private set; }
        public string? LastCulture { get; private set; }
        public TaskCompletionSource<SpeechTranscript>? Pending { get; private set; }
        public RecognitionAvailability Availability(string culture) => new(Available,
            Available ? "Test recognizer" : "No recognizer for " + culture);
        public Task<SpeechTranscript> TranscribeAsync(RecordedSpeech recording, string culture, CancellationToken cancellation)
        {
            TranscribeCalls++;
            LastCulture = culture;
            if (!Defer) return Task.FromResult(new SpeechTranscript("你好", 0));
            Pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return Pending.Task; // Deliberately ignores cancellation to test stale-result rejection.
        }
    }

    private static T Find<T>(Form form, string name) where T : Control =>
        form.Controls.Find(name, true).Single() as T
        ?? throw new InvalidOperationException($"Control '{name}' was not found or had the wrong type.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
