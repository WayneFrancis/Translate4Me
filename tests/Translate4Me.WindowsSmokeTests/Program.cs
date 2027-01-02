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
                Require(lessons.SelectedIndex >= 0 && phrase.Text == "Bonjour" && lessons.Items.Count == 10, "First French lesson or new lessons missing.");
                lessons.SelectedIndex = 9;
                Application.DoEvents();
                Require(phrase.Text == "Je ne comprends pas ce mot.", "Appended French lesson did not load.");
                lessons.SelectedIndex = 0;
                Application.DoEvents();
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
                    overview.Text.Contains("1/80 phrases learned") && lessons.Items[0]?.ToString()?.Contains("1/8") == true,
                    "Learned phrase did not display its undo action or updated counts.");
                mark.PerformClick();
                Application.DoEvents();
                Require(phrase.Text == "你好" && mark.Text == "Mark learned & next" && bar.Value == 0 &&
                    overview.Text.Contains("0/80 phrases learned") && lessons.Items[0]?.ToString()?.Contains("0/8") == true &&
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

            // When an installed desktop voice is available, exercise real SAPI
            // synthesis to memory (no physical playback device or microphone).
            using (var voices = new WindowsSpeech())
            {
                VoiceDescriptor? availableVoice = null;
                try { availableVoice = voices.GetVoices().FirstOrDefault(v => v.Culture.StartsWith("en", StringComparison.OrdinalIgnoreCase)); }
                catch (Exception ex) { Console.WriteLine("Reference voice enumeration unavailable on runner: " + ex.Message); }
                if (availableVoice is not null)
                {
                    var spoken = new WindowsPronunciationReference().CreateAsync("Hello there", availableVoice.Culture,
                        new SpeechPreference { Mode = VoiceMode.Specific, VoiceName = availableVoice.Name },
                        CancellationToken.None).GetAwaiter().GetResult();
                    var measured = AcousticAudio.AnalyzeAsync(spoken.Audio, false, CancellationToken.None).GetAwaiter().GetResult();
                    Require(spoken.VoiceName == availableVoice.Name && measured.HasActiveAudio,
                        "Actual synthesized reference did not contain valid voiced audio.");
                    Console.WriteLine("Reference speech-to-memory OK: " + availableVoice.Name);
                }
                else Console.WriteLine("No compatible test reference voice installed on runner; using fake reference for UI tests.");
            }
            TestWhisperInfrastructure(dataDirectory);
            var fakeAudio = new FakeAudio();
            var fakeRecognizer = new FakeRecognizer();
            var fakeWhisper = new FakeWhisper(dataDirectory);
            var fakeReference = new FakeReference();
            using (var restored = new MainForm(dataDirectory, fakeAudio, fakeRecognizer, fakeWhisper, fakeReference))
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
                // Catch any worker-thread accesses; the app must marshal results explicitly
                // even in this hardware-free DoEvents test harness.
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
                Require(fakeAudio.RecordCalls == 1 && !stop.Visible && !replay.Enabled && record.Enabled && record.Text.Contains("Stop"),
                    "Recording state incorrect.");
                Require(restored.HandleRecordShortcut(true) && fakeAudio.RecordCalls == 1 && record.Text.Contains("Stop"),
                    "Held Ctrl+R stopped capture unexpectedly.");
                Require(restored.HandleRecordShortcut(false), "Recording shortcut was not handled.");
                PumpUntil(() => replay.Enabled && analyze.Enabled && record.Text.Contains("Record"), "Recording did not finalize.");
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
                Require(restored.HandleRecordShortcut(false), "Ctrl+R did not start second recording.");
                PumpUntil(() => record.Enabled && record.Text.Contains("Stop") && fakeAudio.RecordCalls == 2, "Second recording did not start.");
                record.PerformClick();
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
                Require(!restored.HandleRecordShortcut(false), "Ctrl+R recorded in Learn.");
                restoredTabs.SelectedIndex = 5;
                PumpUntil(() => record.Enabled && record.Text.Contains("Record"), "Leaving while recording did not stop capture.");
                Require(!replay.Enabled && !analyze.Enabled, "Abandoned recording survived navigation.");
                fakeRecognizer.Available = false;
                restoredTabs.SelectedIndex = 0;
                restoredTabs.SelectedIndex = 5;
                record.PerformClick();
                PumpUntil(() => record.Enabled && record.Text.Contains("Stop"), "Recording without a recognizer did not start.");
                record.PerformClick();
                PumpUntil(() => replay.Enabled && discard.Enabled, "Record/replay failed without a recognizer.");
                Application.DoEvents();
                Require(!analyze.Enabled && Find<Label>(restored, "PronunciationRecognizer").Text.Contains("No recognizer"),
                    "Missing recognizer did not leave recording and playback available.");
                // Switch engine without losing the recording. Download through an injected model service.
                var engine = Find<ComboBox>(restored, "PronunciationEngine");
                var model = Find<ComboBox>(restored, "WhisperModel");
                var download = Find<Button>(restored, "WhisperDownload");
                engine.SelectedIndex = 1;
                Application.DoEvents();
                Require(replay.Enabled && !analyze.Enabled && download.Enabled, "Missing Whisper model hid the recording or enabled recognition.");
                Require(model.SelectedItem is WhisperModelSpec { Model: WhisperModel.Medium },
                    "Expected recommended default model.");
                download.PerformClick();
                PumpUntil(() => analyze.Enabled && fakeWhisper.Downloaded, "Downloaded model was not enabled.");
                analyze.PerformClick();
                PumpUntil(() => resultText.Text.Contains("=== Whisper Medium") && resultText.Text.Contains("Recognized text matches") && record.Enabled,
                    "Whisper did not recognize independently of Windows.");
                Require(fakeWhisper.Culture == "zh-CN" && fakeWhisper.ReceivedSettings?.Model == WhisperModel.Medium,
                    "Whisper received incorrect settings or target language.");
                var detectGpus = Find<Button>(restored, "WhisperDetectGpus");
                var gpu = Find<ComboBox>(restored, "WhisperGpuDevice");
                var keepModel = Find<CheckBox>(restored, "WhisperKeepLoaded");
                var releaseModel = Find<Button>(restored, "WhisperRelease");
                Require(releaseModel.Enabled && fakeWhisper.WorkerRunning, "Loaded model could not be explicitly released.");
                detectGpus.PerformClick();
                PumpUntil(() => gpu.Items.Count == 2 && analyze.Enabled, "Named Vulkan devices not detected.");
                Require(gpu.SelectedItem is WhisperGpuDevice { Index: 0, Name: "Test GPU A" },
                    "GPU discovery changed the selected device.");
                gpu.SelectedIndex = 1;
                Require(!fakeWhisper.WorkerRunning && replay.Enabled && analyze.Enabled, "GPU change did not release worker or retain recording.");
                analyze.PerformClick();
                PumpUntil(() => releaseModel.Enabled && resultText.Text.Contains("Recognized text matches"), "Worker not restarted on selected GPU.");
                Require(fakeWhisper.ReceivedSettings?.GpuDevice == 1, "Named GPU did not preserve Vulkan index.");
                releaseModel.PerformClick();
                Require(!fakeWhisper.WorkerRunning && replay.Enabled && analyze.Enabled, "Explicit release discarded recording or kept worker.");
                analyze.PerformClick();
                PumpUntil(() => releaseModel.Enabled && resultText.Text.Contains("Recognized text matches"), "Worker did not reload after explicit release.");
                model.SelectedItem = WhisperModels.Get(WhisperModel.Small);
                Require(!fakeWhisper.WorkerRunning && replay.Enabled && analyze.Enabled, "Model change did not release worker or retain recording.");
                model.SelectedItem = WhisperModels.Get(WhisperModel.Medium);
                analyze.PerformClick();
                PumpUntil(() => releaseModel.Enabled, "Worker did not reload after model change.");
                fakeRecognizer.Available = true;
                fakeRecognizer.Defer = false;
                engine.SelectedIndex = 2;
                Application.DoEvents();
                analyze.PerformClick();
                PumpUntil(() => resultText.Text.Contains("=== Windows Speech") && resultText.Text.Contains("=== Whisper Medium") && record.Enabled,
                    "Comparison did not show both results.");
                Require(fakeWhisper.WorkerRunning && resultText.Text.Contains("Model: reused"), "Comparison unnecessarily replaced loaded worker.");
                Require(ReferenceEquals(fakeRecognizer.LastRecording, fakeWhisper.LastRecording) &&
                    resultText.Text.Contains("Recognized: 你好") && resultText.Text.Contains("Recognized: 您好"),
                    "Engines did not receive exactly the same recording or their separate transcripts were lost.");
                fakeWhisper.Fail = true;
                analyze.PerformClick();
                PumpUntil(() => record.Enabled && resultText.Text.Contains("GPU error") && resultText.Text.Contains("Recognized: 你好"),
                    "A failed engine erased the other engine's result.");
                Find<CheckBox>(restored, "WhisperGpu").Checked = false;
                var preferences = new ProgressStore(Path.Combine(dataDirectory, "progress.json")).Load().Recognition;
                Require(preferences is { Engine: RecognitionEngine.Compare, Model: WhisperModel.Medium, UseGpu: false },
                    "Recognition preference did not save.");
                fakeWhisper.Fail = false;
                analyze.PerformClick();
                PumpUntil(() => releaseModel.Enabled && resultText.Text.Contains("Recognized: 您好"), "CPU session did not restart.");
                discard.PerformClick();
                PumpUntil(() => !replay.Enabled && !analyze.Enabled && !discard.Enabled, "Discard retained recording.");
                Require(status.Text == "Recording discarded.", "Discard did not display its final status.");
                Require(fakeWhisper.WorkerRunning, "Discard alone unnecessarily unloaded the model.");
                keepModel.Checked = true;
                restoredTabs.SelectedIndex = 0;
                Require(fakeWhisper.WorkerRunning, "Keep-loaded choice did not retain worker outside tab.");
                restoredTabs.SelectedIndex = 5;
                Require(new ProgressStore(Path.Combine(dataDirectory, "progress.json")).Load().Recognition.KeepWhisperLoaded,
                    "Keep-loaded preference was not persisted.");
                keepModel.Checked = false;
                restoredTabs.SelectedIndex = 0;
                Require(!fakeWhisper.WorkerRunning, "Default tab exit did not release worker.");
                restoredTabs.SelectedIndex = 5;
                record.PerformClick();
                PumpUntil(() => record.Enabled && record.Text.Contains("Stop"), "Recording after releasing worker failed.");
                record.PerformClick();
                PumpUntil(() => analyze.Enabled, "Recording after releasing worker did not finalize.");
                analyze.PerformClick();
                PumpUntil(() => releaseModel.Enabled, "Worker did not load after returning to tab.");
                keepModel.Checked = true;
                var afterSpeech = new ProgressStore(Path.Combine(dataDirectory, "progress.json")).Load().ForCourse("zh-mandarin-beginner");
                Require(!afterSpeech.IsComplete("greetings", "p01") &&
                    afterSpeech.FindReview("greetings", "p01")!.Attempts == saved.FindReview("greetings", "p01")!.Attempts &&
                    afterSpeech.Assessments["greetings"].Attempts == saved.Assessments["greetings"].Attempts,
                    "Pronunciation practice modified learned state or review/assessment records.");
                TestSoundLab(restored, restoredTabs, fakeAudio, fakeReference, fakeWhisper, dataDirectory);
                TestConversation(restored, restoredTabs, fakeAudio, fakeRecognizer, fakeWhisper, dataDirectory);
                restored.Close();
                Require(!fakeWhisper.WorkerRunning, "Closing the app retained the worker despite keep-loaded option.");
            }

            Console.WriteLine("PASS: WinForms startup, language choices, course navigation, completion undo, pronunciation capture, persistent Whisper worker, model management, GPU selection and dual-engine recognition, Sound Lab acoustic comparison, spoken drills, ear training and separate sound review history, record toggle and Ctrl+R, conversation transcription/confirmation and session history, listening, writing, flashcards, grammar guide, scored assessment, due review, voice preference persistence, and resume.");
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
        public Func<RecordedSpeech>? RecordingFactory { get; set; }
        public IReadOnlyList<Microphone> Microphones() => [new(0, "Test microphone")];
        public async Task<RecordedSpeech> RecordAsync(int deviceNumber, CancellationToken stop)
        {
            RecordCalls++;
            try { await Task.Delay(Timeout.InfiniteTimeSpan, stop).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            return RecordingFactory?.Invoke() ?? MakeTestRecording(140);
        }
        public Task PlayAsync(RecordedSpeech recording, CancellationToken stop)
        {
            PlayCalls++;
            return Task.CompletedTask;
        }
    }

    private static RecordedSpeech MakeTestRecording(double frequency)
    {
        var pcm = new byte[AcousticAnalysis.SampleRate * 2];
        for (int i = 0; i < AcousticAnalysis.SampleRate; i++)
        {
            short value = (short)(10000 * Math.Sin(2 * Math.PI * frequency * i / AcousticAnalysis.SampleRate));
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2, 2), value);
        }
        return WindowsPronunciationAudio.CreateRecording(pcm);
    }

    private static RecordedSpeech MakeResonantRecording(double f1, double f2)
    {
        double[] samples = new double[AcousticAnalysis.SampleRate];
        for (int i = 0; i < samples.Length; i += 128) samples[i] = 1;
        foreach (var (frequency, bandwidth) in new[] { (f1, 85.0), (f2, 120.0), (2800.0, 180.0) })
        {
            double r = Math.Exp(-Math.PI * bandwidth / AcousticAnalysis.SampleRate), a = 2 * r * Math.Cos(2 * Math.PI * frequency / AcousticAnalysis.SampleRate), b = -r * r;
            double y1 = 0, y2 = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                double value = samples[i] + a * y1 + b * y2;
                samples[i] = value;
                y2 = y1; y1 = value;
            }
        }
        double max = samples.Max(v => Math.Abs(v));
        var pcm = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2, 2), (short)(10000 * samples[i] / max));
        return WindowsPronunciationAudio.CreateRecording(pcm);
    }

    private sealed class FakeReference : IPronunciationReference
    {
        public string? LastText { get; private set; }
        public string? Culture { get; private set; }
        public int Calls { get; private set; }
        public bool Fail { get; set; }
        public bool Defer { get; set; }
        public TaskCompletionSource<ReferenceSample>? Pending { get; private set; }
        public Task<ReferenceSample> CreateAsync(string text, string culture, SpeechPreference preference, CancellationToken cancellation)
        {
            LastText = text;
            Culture = culture;
            Calls++;
            if (Fail) return Task.FromException<ReferenceSample>(new InvalidOperationException("Test voice not installed"));
            if (Defer)
            {
                Pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
                return Pending.Task;
            }
            return Task.FromResult(new ReferenceSample(MakeTestRecording(190), "Test reference voice", preference.NormalRate));
        }
    }

    private static void TestSoundLab(MainForm form, TabControl tabs, FakeAudio audio, FakeReference reference,
        FakeWhisper whisper, string dataDirectory)
    {
        tabs.SelectedIndex = 6;
        Application.DoEvents();
        Require(tabs.SelectedTab?.Text == "Sound lab", "Sound lab workspace missing.");
        var modes = Find<TabControl>(form, "SoundLabModes");
        modes.SelectedIndex = 0;
        var group = Find<ComboBox>(form, "SoundLabGroup");
        var targets = Find<ListBox>(form, "SoundLabTargets");
        var target = Find<Label>(form, "SoundLabTargetText");
        var record = Find<Button>(form, "SoundLabRecord");
        var stop = Find<Button>(form, "SoundLabStop");
        var compare = Find<Button>(form, "SoundLabCompare");
        var checkWords = Find<Button>(form, "SoundLabCheckWords");
        var listen = Find<Button>(form, "SoundLabListenReference");
        var plot = Find<AcousticPlot>(form, "SoundLabAcousticPlot");
        var report = Find<TextBox>(form, "SoundLabReport");
        var transcript = Find<TextBox>(form, "SoundLabTranscript");
        Require(target.Text == Find<Label>(form, "PhraseText").Text &&
            record.Enabled && !compare.Enabled && !checkWords.Enabled && whisper.WorkerRunning,
            "Sound Lab did not follow Learn or retain the worker between speech tabs.");
        int calls = reference.Calls;
        listen.PerformClick();
        PumpUntil(() => record.Enabled && reference.Calls == calls + 1, "Reference did not synthesize/play.");
        Require(reference.LastText == target.Text && reference.Culture == "zh-CN", "Reference used wrong target or culture.");
        void Capture()
        {
            record.PerformClick();
            PumpUntil(() => record.Enabled && record.Text.Contains("Stop") && !stop.Visible, "Sound Lab recording did not start.");
            Require(form.HandleRecordShortcut(false), "Sound Lab shortcut did not stop recording.");
            PumpUntil(() => compare.Enabled, "Sound Lab recording did not finalize.");
        }
        Capture();
        compare.PerformClick();
        PumpUntil(() => compare.Enabled && plot.LearnerProfile is not null, "Sound comparison did not complete.");
        Require(plot.LearnerProfile?.MedianPitchHz is > 138 and < 142 &&
            plot.ReferenceProfile?.MedianPitchHz is > 188 and < 192 && reference.Calls == calls + 1 &&
            report.Text.Contains("not a fluency score"), "Sound measurements or cached reference are wrong.");
        checkWords.PerformClick();
        PumpUntil(() => checkWords.Enabled && transcript.Text.Contains("Whisper Medium"), "Sound Lab recognition did not finish.");
        Require(transcript.Text.Contains("Expected: " + target.Text) && transcript.Text.Contains("Windows Speech") &&
            report.Text.Contains("not a fluency score") && whisper.WorkerRunning, "Recognition lost separate acoustic feedback or settings.");

        var groupIndex = group.Items.Cast<object>().ToList().FindIndex(g => g.ToString()!.StartsWith("Mandarin four tones · ma"));
        Require(groupIndex >= 0, "Mandarin tone drill missing.");
        group.SelectedIndex = groupIndex;
        Require(target.Text == "妈" && !compare.Enabled && plot.LearnerProfile is null && transcript.Text.Length == 0,
            "Switching drill retained a stale recording or plot.");
        Capture();
        compare.PerformClick();
        PumpUntil(() => compare.Enabled && report.Text.Contains("Isolated tone 1 target"), "Isolated tone observation did not arrive.");
        Require(report.Text.Contains("Observed pitch shape") && report.Text.Contains("not a tone accuracy score") &&
            reference.LastText == "妈", "Tone coaching inferred a grade or used the wrong reference.");
        targets.SelectedIndex = 1;
        reference.Fail = true;
        Capture();
        compare.PerformClick();
        PumpUntil(() => compare.Enabled && report.Text.Contains("Reference unavailable"), "A missing reference prevented learner-only measurements.");
        Require(plot.LearnerProfile is not null && plot.ReferenceProfile is null, "Missing reference used old comparison.");
        reference.Fail = false;

        modes.SelectedIndex = 1;
        Application.DoEvents();
        Require(!form.HandleRecordShortcut(false), "Ctrl+R recorded in Ear training.");
        var earGroup = Find<ComboBox>(form, "EarTrainingGroup");
        earGroup.SelectedItem = earGroup.Items.Cast<SoundDrill>().Single(g => g.Id == "zh-ma-tones");
        var next = Find<Button>(form, "EarTrainingNext");
        var earListen = Find<Button>(form, "EarTrainingListen");
        var check = Find<Button>(form, "EarTrainingCheck");
        var practise = Find<Button>(form, "EarTrainingPractise");
        var choices = Find<ListBox>(form, "EarTrainingChoices");
        var feedback = Find<TextBox>(form, "EarTrainingFeedback");
        var history = Find<Label>(form, "EarTrainingHistory");
        var prompt = Find<Label>(form, "EarTrainingPrompt");
        next.PerformClick();
        Require(choices.Items.Count == 4 && prompt.Text == "Listen. Which sound did you hear?" && feedback.Text.Length == 0 && !check.Enabled,
            "Ear question missing choices or revealed answer.");
        choices.SelectedIndex = 0;
        Require(!check.Enabled, "Ear answer enabled before playback.");
        reference.Fail = true;
        earListen.PerformClick();
        PumpUntil(() => earListen.Enabled, "Missing ear reference did not recover.");
        Require(!check.Enabled, "Missing reference allowed a listening grade.");
        reference.Fail = false;
        earListen.PerformClick();
        PumpUntil(() => check.Enabled, "Listening did not enable the answer.");
        var correctText = reference.LastText!;
        choices.SelectedIndex = choices.Items.Cast<object>().ToList().FindIndex(c => c.ToString()!.StartsWith(correctText + " ·"));
        Require(choices.SelectedIndex >= 0, "Heard character was not among ear choices.");
        check.PerformClick();
        Require(feedback.Text.StartsWith("Correct!") && history.Text.Contains("Listening attempts: 1") && !check.Enabled,
            "Correct ear response did not save exactly once.");
        next.PerformClick();
        earListen.PerformClick();
        PumpUntil(() => earListen.Enabled && reference.LastText != correctText, "Next due/new question did not change target.");
        var missedText = reference.LastText!;
        choices.SelectedIndex = choices.Items.Cast<object>().ToList().FindIndex(c => !c.ToString()!.StartsWith(missedText + " ·"));
        PumpUntil(() => check.Enabled, "Ear question did not become answerable.");
        check.PerformClick();
        Require(feedback.Text.StartsWith("Not quite.") && history.Text.Contains("Listening attempts: 2"), "Wrong ear response not recorded.");
        var persisted = new ProgressStore(Path.Combine(dataDirectory, "progress.json")).Load().ForCourse("zh-mandarin-beginner");
        Require(persisted.SoundReviews.TryGetValue("zh-ma-tones", out var entries) &&
            entries.Values.Sum(e => e.Attempts) == 2 && entries.Values.Sum(e => e.Correct) == 1,
            "Ear review records were not persisted separately.");
        practise.PerformClick();
        Require(modes.SelectedIndex == 0 && target.Text == missedText && !compare.Enabled,
            "Practise heard sound did not open the correct drill without stale audio.");

        // Leaving a sound operation cancels or rejects stale completions.
        reference.Defer = true;
        Capture();
        compare.PerformClick();
        PumpUntil(() => reference.Pending is not null, "Deferred reference was not requested.");
        tabs.SelectedIndex = 5;
        reference.Pending!.TrySetResult(new ReferenceSample(MakeTestRecording(190), "Late voice", 0));
        tabs.SelectedIndex = 6;
        PumpUntil(() => record.Enabled, "Leaving Sound Lab while comparing blocked future recording.");
        Require(plot.LearnerProfile is null && !compare.Enabled && report.Text.Length == 0,
            "A stale acoustic result leaked into a later visit.");
        reference.Defer = false;
        // Confirm French drills are available and do not reuse Mandarin content.
        tabs.SelectedIndex = 0;
        var courses = Find<ComboBox>(form, "CoursePicker");
        courses.SelectedIndex = courses.Items.Cast<Course>().ToList().FindIndex(c => c.Id == "fr-beginner");
        tabs.SelectedIndex = 6;
        group.SelectedIndex = group.Items.Cast<object>().ToList().FindIndex(g => g.ToString()!.StartsWith("French i / u / ou · lit"));
        Require(target.Text == "lit" && targets.Items.Count == 3, "French oral-vowel drills missing after course switch.");
        var vowelMap = Find<VowelMapPlot>(form, "SoundLabVowelMap");
        audio.RecordingFactory = () => MakeResonantRecording(550, 1650);
        Capture();
        compare.PerformClick();
        PumpUntil(() => compare.Enabled && report.Text.Contains("F1/F2 estimates"), "French vowel analysis did not complete.");
        Require(reference.Culture == "fr-FR" && vowelMap.Points.Single().Recordings == 1, "French vowel map or reference culture incorrect.");
        compare.PerformClick();
        PumpUntil(() => compare.Enabled && report.Text.Contains("F1/F2 estimates"), "Rechecking same vowel failed.");
        Require(vowelMap.Points.Single().Recordings == 1, "Same recording counted twice in vowel map.");
        targets.SelectedIndex = 1;
        Require(vowelMap.Points.Count == 1 && !compare.Enabled, "Vowel map did not retain independent prior target.");
        Capture();
        compare.PerformClick();
        PumpUntil(() => compare.Enabled && vowelMap.Points.Count == 2, "Vowel map did not collect a second target.");
        Find<Button>(form, "SoundLabResetVowels").PerformClick();
        Require(vowelMap.Points.Count == 0 && compare.Enabled, "Reset vowel map lost the clip or retained measurements.");
        audio.RecordingFactory = null;

        // A valid alternate from a newly appended course phrase must be accepted
        // by Sound Lab's text check just as in Pronunciation.
        tabs.SelectedIndex = 0;
        Find<ListBox>(form, "LessonList").SelectedIndex = 6;
        tabs.SelectedIndex = 6;
        Require(target.Text == "Je voudrais un billet pour Paris.", "Sound Lab did not follow the new travel lesson.");
        whisper.RecognizedText = "Je voudrais un ticket pour Paris.";
        Capture();
        checkWords.PerformClick();
        PumpUntil(() => checkWords.Enabled && transcript.Text.Contains("Recognized: Je voudrais un ticket pour Paris."), "Alternate transcript did not arrive.");
        Require(transcript.Text.Contains("Recognized text matches an accepted phrase"), "Sound Lab rejected an authored accepted alternate.");
    }

    private static void TestConversation(MainForm form, TabControl tabs, FakeAudio audio, FakeRecognizer recognizer,
        FakeWhisper whisper, string dataDirectory)
    {
        tabs.SelectedIndex = 7;
        Application.DoEvents();
        Require(tabs.SelectedTab?.Text == "Conversation" && whisper.WorkerRunning, "Conversation tab missing or worker unnecessarily released.");
        var scenario = Find<ComboBox>(form, "ConversationScenario");
        var start = Find<Button>(form, "ConversationStart");
        var record = Find<Button>(form, "ConversationRecord");
        var cancel = Find<Button>(form, "ConversationCancel");
        var recognize = Find<Button>(form, "ConversationRecognize");
        var transcripts = Find<ComboBox>(form, "ConversationTranscripts");
        var use = Find<Button>(form, "ConversationUseTranscript");
        var partner = Find<Label>(form, "ConversationPartner");
        var meaning = Find<Label>(form, "ConversationMeaning");
        var reply = Find<TextBox>(form, "ConversationReply");
        var check = Find<Button>(form, "ConversationCheck");
        var next = Find<Button>(form, "ConversationNext");
        var reveal = Find<Button>(form, "ConversationReveal");
        var history = Find<Label>(form, "ConversationHistory");
        var feedback = Find<TextBox>(form, "ConversationFeedback");
        Require(scenario.Items.Count == 3 && !record.Enabled && !check.Enabled, "Conversation recorded without starting a scene.");
        scenario.SelectedIndex = 1;
        start.PerformClick();
        var cafe = (DialogueScenario)scenario.SelectedItem!;
        Require(partner.Text == cafe.Turns[0].Partner && meaning.Text.Length == 0 && record.Enabled && !next.Enabled,
            "Conversation did not open the first turn.");
        Find<Button>(form, "ConversationShowMeaning").PerformClick();
        Require(meaning.Text == cafe.Turns[0].PartnerMeaning, "Partner meaning not revealed.");
        int before = audio.RecordCalls;
        Require(form.HandleRecordShortcut(false), "Conversation shortcut not handled.");
        PumpUntil(() => audio.RecordCalls == before + 1 && record.Text.Contains("Stop") && !cancel.Visible, "Conversation recording did not start.");
        Require(form.HandleRecordShortcut(true) && record.Text.Contains("Stop"), "Repeated shortcut stopped conversation capture.");
        record.PerformClick();
        PumpUntil(() => recognize.Enabled && record.Text.Contains("Record"), "Conversation capture did not finalize.");
        whisper.RecognizedText = cafe.Turns[0].Reply.Text;
        recognize.PerformClick();
        PumpUntil(() => transcripts.Items.Count == 2 && use.Enabled, "Both configured engines did not expose transcripts.");
        Require(reply.Text.Length == 0 && !check.Enabled && !next.Enabled && ReferenceEquals(recognizer.LastRecording, whisper.LastRecording),
            "Transcript was automatically graded or engines got different clips.");
        transcripts.SelectedIndex = 1;
        use.PerformClick();
        Require(reply.Text == cafe.Turns[0].Reply.Text && check.Enabled && !next.Enabled, "Transcript did not enter editable reply.");
        check.PerformClick();
        Require(next.Enabled && !check.Enabled && feedback.Text.Contains("Accepted reply"), "Confirmed reply did not resolve turn.");
        next.PerformClick();
        Require(transcripts.Items.Count == 0 && !recognize.Enabled && reply.Text.Length == 0 && partner.Text == cafe.Turns[1].Partner,
            "Recording/transcript survived next turn.");
        reveal.PerformClick();
        Require(next.Enabled && feedback.Text.Contains(cafe.Turns[1].Reply.Text), "Example was not shown.");
        next.PerformClick();
        reply.Text = "wrong!";
        check.PerformClick();
        Require(!next.Enabled && feedback.Text.Contains("may still be valid"), "Unexpected reply accepted or treated as impossible natural language.");
        reply.Text = cafe.Turns[2].Reply.Text;
        check.PerformClick();
        next.PerformClick();
        reply.Text = cafe.Turns[3].Reply.Text;
        check.PerformClick();
        next.PerformClick();
        Require(partner.Text.StartsWith("2 of 4") && !record.Enabled && !next.Enabled && history.Text.Contains("Sessions: 1"),
            "Conversation score or final state incorrect.");
        var saved = new ProgressStore(Path.Combine(dataDirectory, "progress.json")).Load().ForCourse("fr-beginner");
        Require(saved.Conversations["coffee"] is { Sessions: 1, LastCorrect: 2, LastTotal: 4 }, "Conversation history did not persist.");

        // Leave during deferred recognition; completion must not be applied to a new session.
        start.PerformClick();
        record.PerformClick();
        record.PerformClick();
        PumpUntil(() => recognize.Enabled, "New recording failed.");
        int previous = recognizer.TranscribeCalls;
        recognizer.Defer = true;
        recognize.PerformClick();
        PumpUntil(() => recognizer.TranscribeCalls > previous && cancel.Enabled && !record.Enabled, "Deferred transcript did not start.");
        Require(form.HandleRecordShortcut(false) && !record.Enabled, "Ctrl+R interfered with transcription.");
        tabs.SelectedIndex = 5;
        recognizer.Pending!.TrySetResult(new SpeechTranscript("late transcript", 0));
        tabs.SelectedIndex = 7;
        PumpUntil(() => start.Enabled, "Speech workspaces did not recover after cancellation.");
        Require(reply.Text.Length == 0 && transcripts.Items.Count == 0 && !recognize.Enabled && !next.Enabled,
            "Abandoned transcript or conversation reply leaked.");
        recognizer.Defer = false;
        scenario.SelectedIndex = 1;
        Require(history.Text.Contains("Sessions: 1"), "Incomplete conversation was counted or history lost.");
        tabs.SelectedIndex = 0;
        var courses = Find<ComboBox>(form, "CoursePicker");
        courses.SelectedIndex = courses.Items.Cast<Course>().ToList().FindIndex(c => c.Id == "zh-mandarin-beginner");
        tabs.SelectedIndex = 7;
        start.PerformClick();
        Require(partner.Text == "你好！你好吗？" && history.Text.Contains("No completed sessions"), "Course switch leaked dialogue content/history.");
        reply.Text = "我很好，谢谢。你呢？";
        check.PerformClick();
        Require(next.Enabled && feedback.Text.Contains("Accepted reply"), "Mandarin reply failed.");
    }

    private sealed class FakeRecognizer : IPronunciationRecognizer
    {
        public bool Available { get; set; } = true;
        public bool Defer { get; set; }
        public int TranscribeCalls { get; private set; }
        public string? LastCulture { get; private set; }
        public RecordedSpeech? LastRecording { get; private set; }
        public TaskCompletionSource<SpeechTranscript>? Pending { get; private set; }
        public RecognitionAvailability Availability(string culture) => new(Available,
            Available ? "Test recognizer" : "No recognizer for " + culture);
        public Task<SpeechTranscript> TranscribeAsync(RecordedSpeech recording, string culture, CancellationToken cancellation)
        {
            TranscribeCalls++;
            LastCulture = culture;
            LastRecording = recording;
            if (!Defer) return Task.FromResult(new SpeechTranscript("你好", 0));
            Pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return Pending.Task; // Deliberately ignores cancellation to test stale-result rejection.
        }
    }

    private sealed class FakeWhisper(string directory) : IWhisperRecognition
    {
        public string ModelDirectory => directory;
        public bool Downloaded { get; private set; }
        public bool WorkerRunning { get; private set; }
        public void Release() => WorkerRunning = false;
        public Task<IReadOnlyList<WhisperGpuDevice>> DetectGpusAsync(CancellationToken cancellation) =>
            Task.FromResult<IReadOnlyList<WhisperGpuDevice>>([new(0, "Test GPU A"), new(1, "Test GPU B")]);
        public bool Fail { get; set; }
        public string RecognizedText { get; set; } = "您好";
        public string? Culture { get; private set; }
        public RecognitionPreferences? ReceivedSettings { get; private set; }
        public RecordedSpeech? LastRecording { get; private set; }
        public RecognitionAvailability Availability(WhisperModel model) => new(Downloaded, Downloaded ? "Test model ready" : "Test model missing");
        public async Task DownloadAsync(WhisperModel model, Func<long, long, Task> progress, CancellationToken cancellation)
        {
            Release();
            await progress(100, 100);
            Downloaded = true;
        }
        public Task<SpeechTranscript> TranscribeAsync(RecordedSpeech recording, string culture, RecognitionPreferences settings, CancellationToken cancellation)
        {
            Culture = culture;
            ReceivedSettings = settings;
            LastRecording = recording;
            var reused = WorkerRunning;
            WorkerRunning = !Fail;
            return Fail ? Task.FromException<SpeechTranscript>(new InvalidOperationException("GPU error")) :
                Task.FromResult(new SpeechTranscript(RecognizedText, 0, reused ? "test Vulkan · Model: reused" : "test Vulkan · Model: loaded"));
        }
    }

    private static void TestWhisperInfrastructure(string directory)
    {
        var payload = new byte[] { 23, 25, 83, 11 };
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload));
        var spec = new WhisperModelSpec(WhisperModel.Base, "Test", "test.bin", payload.Length, hash, "test");
        var path = Path.Combine(directory, "WhisperTest", spec.FileName);
        using var client = new HttpClient(new BytesHandler(payload));
        WhisperModels.DownloadVerifiedAsync(client, spec, path, (_, _) => Task.CompletedTask, CancellationToken.None).GetAwaiter().GetResult();
        Require(File.ReadAllBytes(path).SequenceEqual(payload), "Verified model was not published.");
        using var corrupt = new HttpClient(new BytesHandler([23, 25, 83, 10]));
        try
        {
            WhisperModels.DownloadVerifiedAsync(corrupt, spec, path, (_, _) => Task.CompletedTask, CancellationToken.None).GetAwaiter().GetResult();
            throw new Exception("Corrupt model accepted.");
        }
        catch (InvalidDataException) { }
        Require(File.ReadAllBytes(path).SequenceEqual(payload) &&
            !Directory.EnumerateFiles(Path.GetDirectoryName(path)!, "*.partial").Any(), "Corrupt download overwrote valid model or retained partial.");
        using var cancel = new CancellationTokenSource();
        try
        {
            WhisperModels.DownloadVerifiedAsync(client, spec, path, (_, _) => { cancel.Cancel(); return Task.CompletedTask; }, cancel.Token).GetAwaiter().GetResult();
            throw new Exception("Cancelled model download was published.");
        }
        catch (OperationCanceledException) { }
        Require(File.ReadAllBytes(path).SequenceEqual(payload) &&
            !Directory.EnumerateFiles(Path.GetDirectoryName(path)!, "*.partial").Any(), "Cancelled download left partial or replaced model.");
        Require(WhisperModels.All.Count == 4 && WhisperModels.Get(WhisperModel.Medium).Bytes == 1533763059 &&
            WhisperModels.All.All(m => m.Sha256.Length == 64 && m.DownloadUrl.Scheme == "https"),
            "Production model metadata missing.");
        // Verify that the built WinExe actually responds to the redirected console-pipe handshake.
        var output = new DirectoryInfo(AppContext.BaseDirectory);
        var configuration = output.Parent!.Name;
        DirectoryInfo? root = output;
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Translate4Me.slnx"))) root = root.Parent;
        Require(root is not null, "Cannot locate solution for worker probe.");
        var app = Path.Combine(root!.FullName, "src", "Translate4Me.App", "bin", configuration, "net10.0-windows", "Translate4Me.App.exe");
        Require(File.Exists(app), "Built app worker executable missing: " + app);
        var probe = WhisperWorkerProcess.ProbeAsync(app, CancellationToken.None).GetAwaiter().GetResult();
        Require(probe.Text == "ready" && probe.Error is null, "Actual Whisper worker handshake failed: " + probe.Error);
        using (var worker = WhisperWorkerProcess.Start(["--probe"], app))
        {
            var first = worker.RequestAsync("fr", [1, 2, 3], CancellationToken.None).GetAwaiter().GetResult();
            var second = worker.RequestAsync("zh", [7, 8], CancellationToken.None).GetAwaiter().GetResult();
            Require(first.Error is null && second.Error is null && first.ProcessId > 0 &&
                first.ProcessId == second.ProcessId && first.RequestNumber == 1 && second.RequestNumber == 2 &&
                !first.ModelReused && second.ModelReused && worker.IsAlive,
                "Framed requests did not reuse the same real worker process.");
            using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
            try
            {
                worker.RequestAsync("zz", [9], stop.Token).GetAwaiter().GetResult();
                throw new Exception("Cancelled worker request returned normally.");
            }
            catch (OperationCanceledException) { }
            Require(SpinWait.SpinUntil(() => !worker.IsAlive, TimeSpan.FromSeconds(5)), "Cancellation did not terminate worker.");
        }
        using (var worker = WhisperWorkerProcess.Start(["--probe"], app))
        {
            var reply = worker.RequestAsync("fr", [1], CancellationToken.None).GetAwaiter().GetResult();
            Require(reply.RequestNumber == 1 && worker.IsAlive, "Worker could not restart.");
            worker.Dispose();
            Require(!worker.IsAlive, "Explicit release left worker alive.");
        }
        using (var worker = WhisperWorkerProcess.Start([path, "Medium", "cpu", "0"], app))
        {
            var reply = worker.RequestAsync("fr", [1], CancellationToken.None).GetAwaiter().GetResult();
            Require(reply.Error?.Contains("verification") == true && !reply.CanRetryCpu, "Invalid model startup was not safely rejected.");
        }
        // Headless runners may not have a Vulkan driver or a GPU. The probe
        // must return a result or a useful isolated error without touching the model.
        using (var worker = WhisperWorkerProcess.Start(["--devices"], app))
        {
            var reply = worker.RequestAsync("en", [1], CancellationToken.None, TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
            Require(reply.Devices is not null || !string.IsNullOrWhiteSpace(reply.Error), "GPU probe returned no diagnostic.");
            Console.WriteLine("Vulkan probe: " + (reply.Error ?? string.Join(", ", reply.Devices!.Select(d => d.ToString()))));
            Console.WriteLine("Bundled Vulkan libraries: " + string.Join(", ", Directory.EnumerateFiles(
                Path.GetDirectoryName(app)!, "ggml-vulkan*.dll", SearchOption.AllDirectories).Select(Path.GetFileName)));
        }
        try
        {
            WhisperWorkerProcess.Header("fr", WhisperWorkerProcess.MaxWaveBytes + 1);
            throw new Exception("Oversized recording accepted.");
        }
        catch (ArgumentException) { }
    }

    private sealed class BytesHandler(byte[] payload) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(payload) });
    }

    private static T Find<T>(Form form, string name) where T : Control =>
        form.Controls.Find(name, true).Single() as T
        ?? throw new InvalidOperationException($"Control '{name}' was not found or had the wrong type.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
