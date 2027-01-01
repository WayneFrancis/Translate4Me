using System.Text;
using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed partial class MainForm
{
    private readonly TabPage _pronTab = new("Pronunciation") { BackColor = Canvas };
    private readonly Label _pronHeading = LabelOf("", 16, Ink, true);
    private readonly Label _pronPhrase = LabelOf("", 25, Ink, true);
    private readonly Label _pronMeaning = LabelOf("", 15, Muted);
    private readonly Label _pronNote = LabelOf("", 11, Ink);
    private readonly ComboBox _pronMic = new() { Name = "PronunciationMicrophone", DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly Button _pronRefresh = ButtonOf("Refresh devices");
    private readonly Button _pronPrivacy = ButtonOf("Microphone settings");
    private readonly Button _pronListen = ButtonOf("▶ Listen", true);
    private readonly Button _pronSlow = ButtonOf("▶ Slow");
    private readonly Button _pronStopReference = ButtonOf("Stop reference");
    private readonly Button _pronPrevious = ButtonOf("Previous phrase");
    private readonly Button _pronNext = ButtonOf("Next phrase");
    private readonly Button _pronRecord = ButtonOf("● Record", true);
    private readonly Button _pronStop = ButtonOf("Stop");
    private readonly Button _pronReplay = ButtonOf("▶ Play recording");
    private readonly Button _pronAnalyze = ButtonOf("Check what I said", true);
    private readonly Button _pronDiscard = ButtonOf("Discard");
    private readonly Label _pronStatus = LabelOf("", 11, Accent);
    private readonly Label _pronRecognizer = LabelOf("", 10, Muted);
    private readonly TextBox _pronResult = new() { Name = "PronunciationResult", Dock = DockStyle.Fill, Multiline = true,
        ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Paper, ForeColor = Ink, Font = new Font("Segoe UI", 11) };
    private readonly IPronunciationAudio _pronAudio;
    private readonly IPronunciationRecognizer _pronRecognition;

    private RecordedSpeech? _pronRecording;
    private CancellationTokenSource? _pronOperation;
    private PronunciationOperation _pronOperationKind;
    private bool _pronStopping;
    private bool _pronShown;
    private bool _pronRecognitionAvailable;
    private int _pronContextVersion;
    private enum PronunciationOperation { Recording, Playback, Recognition }

    private void BuildPronunciation()
    {
        _pronHeading.Name = "PronunciationHeading";
        _pronPhrase.Name = "PronunciationPhrase";
        _pronStatus.Name = "PronunciationStatus";
        _pronRecognizer.Name = "PronunciationRecognizer";
        _pronRecord.Name = "PronunciationRecord";
        _pronStop.Name = "PronunciationStop";
        _pronReplay.Name = "PronunciationReplay";
        _pronAnalyze.Name = "PronunciationAnalyze";
        _pronDiscard.Name = "PronunciationDiscard";
        _pronPrevious.Name = "PronunciationPrevious";
        _pronNext.Name = "PronunciationNext";

        var root = Grid(1, 7, Canvas);
        root.Padding = new Padding(18);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 176));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.Controls.Add(_pronHeading, 0, 0);

        var reference = Grid(1, 4, Paper);
        reference.Padding = new Padding(12, 4, 12, 4);
        reference.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        reference.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        reference.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        reference.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        _pronPhrase.TextAlign = _pronMeaning.TextAlign = _pronNote.TextAlign = ContentAlignment.MiddleCenter;
        reference.Controls.Add(_pronPhrase, 0, 0);
        reference.Controls.Add(_pronMeaning, 0, 1);
        reference.Controls.Add(_pronNote, 0, 2);
        reference.Controls.Add(Flow(_pronListen, _pronSlow, _pronStopReference, _pronPrevious, _pronNext), 0, 3);
        root.Controls.Add(reference, 0, 1);

        root.Controls.Add(Flow(LabelOf("Microphone", 10, Muted), _pronMic, _pronRefresh, _pronPrivacy), 0, 2);
        root.Controls.Add(Flow(_pronRecord, _pronStop, _pronReplay, _pronAnalyze, _pronDiscard), 0, 3);
        root.Controls.Add(_pronStatus, 0, 4);

        var results = Grid(1, 3, Paper);
        results.Padding = new Padding(12, 4, 12, 4);
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        results.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        results.Controls.Add(LabelOf("Speech recognition feedback", 13, Ink, true), 0, 0);
        _pronRecognizer.TextAlign = ContentAlignment.TopLeft;
        results.Controls.Add(_pronRecognizer, 0, 1);
        results.Controls.Add(_pronResult, 0, 2);
        root.Controls.Add(results, 0, 5);
        root.Controls.Add(LabelOf("Recordings stay in memory and are discarded when you leave this tab or change phrase. " +
            "Recognition compares text only; it cannot grade your accent, individual sounds or Mandarin tones.", 10, Muted), 0, 6);
        _pronTab.Controls.Add(root);

        _pronMic.SelectedIndexChanged += (_, _) => RefreshPronunciationButtons();
        _pronRefresh.Click += (_, _) => RefreshPronunciationDevices();
        _pronPrivacy.Click += (_, _) =>
        {
            try { ProcessStartSettings("ms-settings:privacy-microphone"); }
            catch (Exception ex) { _pronStatus.Text = "Could not open microphone settings: " + ex.Message; }
        };
        _pronListen.Click += (_, _) => PlayPronunciationReference(false);
        _pronSlow.Click += (_, _) => PlayPronunciationReference(true);
        _pronStopReference.Click += (_, _) => { StopSpeech(); _pronStatus.Text = "Reference stopped."; };
        _pronPrevious.Click += (_, _) => { MovePhrase(-1); LoadPronunciationPhrase(); };
        _pronNext.Click += (_, _) => { MovePhrase(1); LoadPronunciationPhrase(); };
        _pronRecord.Click += async (_, _) => await RecordPronunciation();
        _pronStop.Click += (_, _) => StopPronunciationOperation();
        _pronReplay.Click += async (_, _) => await ReplayPronunciation();
        _pronAnalyze.Click += async (_, _) => await AnalyzePronunciation();
        _pronDiscard.Click += (_, _) =>
        {
            ClearPronunciationAttempt();
            _pronStatus.Text = "Recording discarded.";
        };
        RefreshPronunciationButtons();
    }

    private static void ProcessStartSettings(string uri) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true });

    private void EnterPronunciation()
    {
        if (_course is null || _lesson is null) return;
        _pronShown = true;
        LoadPronunciationPhrase();
        RefreshPronunciationDevices();
    }

    private void LeavePronunciation()
    {
        if (!_pronShown) return;
        _pronShown = false;
        ClearPronunciationAttempt();
    }

    private void LoadPronunciationPhrase()
    {
        ClearPronunciationAttempt();
        _pronHeading.Text = $"{_course.Name} · {_lesson.Title} · {_index + 1}/{_lesson.Phrases.Count}";
        _pronPhrase.Text = Phrase.Text;
        _pronMeaning.Text = Phrase.Meaning;
        _pronNote.Text = Phrase.Note;
        _pronStatus.Text = "Listen to the reference, then record yourself repeating the phrase.";
        RefreshRecognizer();
        RefreshPronunciationButtons();
    }

    private void RefreshPronunciationDevices()
    {
        if (!_pronShown || _pronOperation is not null) return;
        var prior = _pronMic.SelectedItem as Microphone;
        _pronMic.Items.Clear();
        try
        {
            foreach (var device in _pronAudio.Microphones()) _pronMic.Items.Add(device);
            if (_pronMic.Items.Count > 0)
            {
                var index = _pronMic.Items.Cast<Microphone>().ToList()
                    .FindIndex(m => m.Number == prior?.Number && m.Name == prior?.Name);
                _pronMic.SelectedIndex = Math.Max(index, 0);
            }
            else _pronStatus.Text = "No input device detected. Connect a microphone and select Refresh devices.";
        }
        catch (Exception ex) { _pronStatus.Text = "Could not enumerate microphones: " + ex.Message; }
        RefreshRecognizer();
        RefreshPronunciationButtons();
    }

    private void RefreshRecognizer()
    {
        var availability = _pronRecognition.Availability(_course.SpeechCulture);
        _pronRecognitionAvailable = availability.Available;
        _pronRecognizer.Text = availability.Message;
    }

    private void RefreshPronunciationButtons()
    {
        bool idle = _pronShown && _pronOperation is null;
        bool hasRecording = _pronRecording is not null;
        _pronRecord.Enabled = idle && _pronMic.SelectedItem is Microphone;
        _pronStop.Enabled = _pronShown && _pronOperation is not null && !_pronStopping;
        _pronStop.Text = _pronOperation is null ? "Stop" : _pronOperationKind switch
        {
            PronunciationOperation.Recording => "Stop recording",
            PronunciationOperation.Playback => "Stop playback",
            _ => "Cancel check"
        };
        _pronReplay.Enabled = idle && hasRecording;
        _pronAnalyze.Enabled = idle && hasRecording && _pronRecognitionAvailable;
        _pronDiscard.Enabled = idle && hasRecording;
        _pronListen.Enabled = _pronSlow.Enabled = idle;
        _pronStopReference.Enabled = idle;
        _pronMic.Enabled = _pronRefresh.Enabled = idle;
        _pronPrivacy.Enabled = idle;
        _pronPrevious.Enabled = idle && _index > 0;
        _pronNext.Enabled = idle && _lesson is not null &&
            (_index < _lesson.Phrases.Count - 1 || _lessonList.SelectedIndex < _course.Lessons.Count - 1);
    }

    private void PlayPronunciationReference(bool slow)
    {
        if (_pronOperation is not null) return;
        PlaySpeech(Phrase.Text, _course.SpeechCulture, slow);
        _pronStatus.Text = _status.Text;
    }

    private void ClearPronunciationAttempt()
    {
        ++_pronContextVersion;
        _pronRecording = null;
        _pronResult.Clear();
        StopPronunciationOperation();
        RefreshPronunciationButtons();
    }

    private void StopPronunciationOperation()
    {
        if (_pronOperation is null || _pronStopping) return;
        var operation = _pronOperation;
        _pronStopping = true;
        if (_pronShown) _pronStatus.Text = _pronOperationKind == PronunciationOperation.Recording ? "Finishing recording…" : "Stopping…";
        RefreshPronunciationButtons();
        // A cancellation can complete a task synchronously. Update the UI first so
        // a completed operation cannot have its final status overwritten by "Stopping".
        operation.Cancel();
    }

    private bool IsCurrentPronunciation(int version) =>
        _pronShown && version == _pronContextVersion && !IsDisposed && !Disposing;

    private async Task OnPronunciationUiAsync(Action update)
    {
        if (IsDisposed || Disposing || !IsHandleCreated) return;
        try
        {
            if (InvokeRequired)
                await InvokeAsync(() =>
                {
                    if (!IsDisposed && !Disposing) update();
                }).ConfigureAwait(false);
            else update();
        }
        catch (InvalidOperationException) when (IsDisposed || Disposing || !IsHandleCreated)
        {
            // The form may close while the audio/recognizer operation is finishing.
        }
    }

    private async Task RunPronunciationOperation<T>(PronunciationOperation kind, string status,
        Func<CancellationToken, Task<T>> work, Action<T, CancellationToken> apply)
    {
        if (!_pronShown || _pronOperation is not null) return;
        StopSpeech();
        var version = _pronContextVersion;
        using var cancellation = new CancellationTokenSource();
        _pronOperation = cancellation;
        _pronOperationKind = kind;
        _pronStopping = false;
        _pronStatus.Text = status;
        RefreshPronunciationButtons();
        T? result = default;
        Exception? failure = null;
        bool cancelled = false;
        try { result = await work(cancellation.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { cancelled = true; }
        catch (Exception ex) { failure = ex; }

        // Device/recognizer tasks deliberately run off the UI thread. Apply the
        // result, discard stale attempts, and release the buttons as one UI update,
        // even when there is no captured WinForms synchronization context.
        await OnPronunciationUiAsync(() =>
        {
            try
            {
                if (IsCurrentPronunciation(version))
                {
                    if (cancelled) _pronStatus.Text = "Operation cancelled.";
                    else if (failure is not null) _pronStatus.Text = $"{kind} unavailable: {failure.Message}";
                    else apply(result!, cancellation.Token);
                }
            }
            catch (Exception ex) { _pronStatus.Text = $"{kind} unavailable: {ex.Message}"; }
            finally
            {
                _pronOperation = null;
                _pronStopping = false;
                RefreshPronunciationButtons();
            }
        }).ConfigureAwait(false);
    }

    private Task RecordPronunciation()
    {
        if (_pronMic.SelectedItem is not Microphone microphone || _pronOperation is not null) return Task.CompletedTask;
        ClearPronunciationAttempt();
        return RunPronunciationOperation(PronunciationOperation.Recording, "Recording… speak now, then Stop recording (20-second limit).",
            stop => _pronAudio.RecordAsync(microphone.Number, stop), (sample, _) =>
            {
                _pronRecording = sample;
                var quality = sample.Peak < 0.015 ? " Very quiet; check the microphone and try again." :
                    sample.Peak >= 0.99 ? " Signal reached maximum level; move away from the mic and retry if distorted." : "";
                _pronStatus.Text = $"Recorded {sample.Duration.TotalSeconds:0.0} seconds. Play your recording or check what you said.{quality}";
            });
    }

    private Task ReplayPronunciation()
    {
        var sample = _pronRecording;
        if (sample is null) return Task.CompletedTask;
        return RunPronunciationOperation(PronunciationOperation.Playback, "Playing your recording…", async stop =>
        {
            await _pronAudio.PlayAsync(sample, stop).ConfigureAwait(false);
            return true;
        }, (_, stop) => _pronStatus.Text = stop.IsCancellationRequested ? "Playback stopped." : "Playback finished.");
    }

    private Task AnalyzePronunciation()
    {
        var sample = _pronRecording;
        if (sample is null || !_pronRecognitionAvailable || _pronOperation is not null) return Task.CompletedTask;
        var expected = Phrase;
        var culture = _course.SpeechCulture;
        _pronResult.Clear();
        return RunPronunciationOperation(PronunciationOperation.Recognition, "Checking recording with local Windows speech recognition…",
            stop => _pronRecognition.TranscribeAsync(sample, culture, stop), (transcript, stop) =>
            {
                if (stop.IsCancellationRequested)
                {
                    _pronStatus.Text = "Recognition cancelled.";
                    return;
                }
                _pronResult.Text = DescribeTranscript(expected, transcript, culture);
                _pronStatus.Text = "Recognition check complete. This is not a pronunciation score.";
            });
    }

    internal static string DescribeTranscript(Phrase expected, SpeechTranscript transcript, string culture)
    {
        if (string.IsNullOrWhiteSpace(transcript.Text))
            return $"Expected: {expected.Text}\r\nRecognized: (no words recognized)\r\n\r\n" +
                "Listen to your recording. Check microphone level, reduce background noise and try the phrase again. " +
                "The Windows recognizer can also fail on clearly spoken short phrases.";
        var comparison = TranscriptComparer.Compare(expected, transcript.Text, culture);
        var text = new StringBuilder();
        text.AppendLine("Expected: " + comparison.ExpectedText);
        text.AppendLine("Recognized: " + transcript.Text);
        text.AppendLine();
        if (comparison.IsMatch)
            text.AppendLine("Recognized text matches an accepted phrase. This does not establish correct pronunciation.");
        else
        {
            text.AppendLine("Transcript differences (not detected pronunciation errors):");
            foreach (var difference in comparison.Tokens.Where(t => t.Difference != TranscriptDifference.Match))
                text.AppendLine(difference.Difference switch
                {
                    TranscriptDifference.Substitution => $"• Expected “{difference.Expected}”; recognized “{difference.Recognized}”.",
                    TranscriptDifference.Missing => $"• Not recognized: “{difference.Expected}”.",
                    _ => $"• Extra recognized text: “{difference.Recognized}”."
                });
            text.AppendLine("Listen to the slow reference, repeat the highlighted words or characters, then record again. " +
                "Recognition can confuse homophones and spellings even when the speech is clear.");
        }
        if (transcript.RejectedSegments > 0)
            text.AppendLine("Some audio was not recognized; the transcript may be incomplete.");
        text.AppendLine();
        text.AppendLine(culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? "Compare the reference's pitch changes and the tone notes by ear. This check does not measure tones."
            : "Compare vowel sounds, syllable rhythm and any liaison with the reference. This check does not measure individual sounds.");
        return text.ToString();
    }
}
