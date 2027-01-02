using System.Text;
using System.Diagnostics;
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
    private readonly IWhisperRecognition _whisperRecognition;
    private readonly ComboBox _pronEngine = new() { Name = "PronunciationEngine", DropDownStyle = ComboBoxStyle.DropDownList, Width = 165 };
    private readonly ComboBox _pronModel = new() { Name = "WhisperModel", DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly CheckBox _pronGpu = new() { Name = "WhisperGpu", Text = "GPU (Vulkan)", AutoSize = true, Margin = new Padding(3, 10, 3, 0) };
    private readonly ComboBox _pronGpuDevice = new() { Name = "WhisperGpuDevice", DropDownStyle = ComboBoxStyle.DropDownList, Width = 245, DropDownWidth = 400 };
    private readonly Button _pronDetectGpus = ButtonOf("Detect GPUs");
    private readonly CheckBox _pronKeepModel = new() { Name = "WhisperKeepLoaded", Text = "Keep loaded outside practice", AutoSize = true, Margin = new Padding(3, 10, 3, 0) };
    private readonly Button _pronRelease = ButtonOf("Release model");
    private bool _updatingGpuList;
    private readonly Button _pronDownload = ButtonOf("Download / repair");
    private readonly Button _pronModelFolder = ButtonOf("Model folder");
    private sealed record RecognitionRun(string Engine, SpeechTranscript? Transcript, string? Error, TimeSpan Elapsed);

    private RecordedSpeech? _pronRecording;
    private CancellationTokenSource? _pronOperation;
    private PronunciationOperation _pronOperationKind;
    private bool _pronStopping;
    private bool _pronShown;
    private bool _pronRecognitionAvailable;
    private int _pronContextVersion;
    private enum PronunciationOperation { Recording, Playback, Recognition, Download, GpuDetection }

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
        _pronDownload.Name = "WhisperDownload";
        _pronModelFolder.Name = "WhisperModelFolder";
        _pronDetectGpus.Name = "WhisperDetectGpus";
        _pronRelease.Name = "WhisperRelease";
        _pronEngine.Items.AddRange(["Windows Speech", "Whisper", "Compare both"]);
        _pronModel.Items.AddRange(WhisperModels.All.Cast<object>().ToArray());
        var recognition = _progress.Recognition.Validated();
        _pronEngine.SelectedIndex = (int)recognition.Engine;
        _pronModel.SelectedItem = WhisperModels.Get(recognition.Model);
        _pronGpu.Checked = recognition.UseGpu;
        PopulateGpuChoices([], recognition.GpuDevice);
        _pronKeepModel.Checked = recognition.KeepWhisperLoaded;

        var root = Grid(1, 9, Canvas);
        root.Padding = new Padding(18);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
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
        root.Controls.Add(Flow(_pronEngine, _pronModel, _pronDownload, _pronModelFolder), 0, 3);
        root.Controls.Add(Flow(_pronGpu, _pronGpuDevice, _pronDetectGpus, _pronKeepModel, _pronRelease), 0, 4);
        root.Controls.Add(Flow(_pronRecord, _pronStop, _pronReplay, _pronAnalyze, _pronDiscard), 0, 5);
        root.Controls.Add(_pronStatus, 0, 6);

        var results = Grid(1, 3, Paper);
        results.Padding = new Padding(12, 4, 12, 4);
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
        results.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        results.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        results.Controls.Add(LabelOf("Speech recognition feedback", 13, Ink, true), 0, 0);
        _pronRecognizer.TextAlign = ContentAlignment.TopLeft;
        results.Controls.Add(_pronRecognizer, 0, 1);
        results.Controls.Add(_pronResult, 0, 2);
        root.Controls.Add(results, 0, 7);
        root.Controls.Add(LabelOf("Recordings stay in memory and are discarded when you leave this tab or change phrase. " +
            "Recognition compares text only; it cannot grade your accent, individual sounds or Mandarin tones.", 10, Muted), 0, 8);
        _pronTab.Controls.Add(root);

        _pronMic.SelectedIndexChanged += (_, _) => RefreshPronunciationButtons();
        _pronEngine.SelectedIndexChanged += (_, _) => RecognitionSettingsChanged();
        _pronModel.SelectedIndexChanged += (_, _) => RecognitionSettingsChanged();
        _pronGpu.CheckedChanged += (_, _) => RecognitionSettingsChanged();
        _pronGpuDevice.SelectedIndexChanged += (_, _) => RecognitionSettingsChanged();
        _pronKeepModel.CheckedChanged += (_, _) => RecognitionSettingsChanged();
        _pronDetectGpus.Click += async (_, _) => await DetectWhisperGpus();
        _pronRelease.Click += (_, _) =>
        {
            _whisperRecognition.Release();
            _pronStatus.Text = "Whisper model released. The next check will load it again.";
            RefreshRecognizer();
            RefreshPronunciationButtons();
        };
        _pronDownload.Click += async (_, _) => await DownloadWhisperModel();
        _pronModelFolder.Click += (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(_whisperRecognition.ModelDirectory);
                Process.Start(new ProcessStartInfo(_whisperRecognition.ModelDirectory) { UseShellExecute = true });
            }
            catch (Exception ex) { _pronStatus.Text = "Could not open model folder: " + ex.Message; }
        };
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
        _pronRecord.Click += async (_, _) => await TogglePronunciationRecording();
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
        if (!InSpeechWorkspace && !CurrentRecognition.KeepWhisperLoaded) _whisperRecognition.Release();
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
        if (!_pronShown || SpeechOperationActive) return;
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

    private RecognitionPreferences CurrentRecognition => new RecognitionPreferences
    {
        Engine = (RecognitionEngine)Math.Max(0, _pronEngine.SelectedIndex),
        Model = (_pronModel.SelectedItem as WhisperModelSpec)?.Model ?? WhisperModel.Medium,
        UseGpu = _pronGpu.Checked,
        GpuDevice = (_pronGpuDevice.SelectedItem as WhisperGpuDevice)?.Index ?? 0,
        KeepWhisperLoaded = _pronKeepModel.Checked
    }.Validated();

    private void RecognitionSettingsChanged()
    {
        if (_updatingGpuList || !_pronShown || _pronOperation is not null) return;
        var before = _progress.Recognition.Validated();
        var after = CurrentRecognition;
        if (after.Engine == RecognitionEngine.Windows || before.Model != after.Model ||
            before.UseGpu != after.UseGpu || (after.UseGpu && before.GpuDevice != after.GpuDevice))
            _whisperRecognition.Release();
        _progress.Recognition = after;
        SaveProgress();
        if ((before with { KeepWhisperLoaded = after.KeepWhisperLoaded }) != after)
            _pronResult.Clear(); // Keep the same recorded clip for another engine/model.
        RefreshRecognizer();
        RefreshPronunciationButtons();
    }

    private void PopulateGpuChoices(IReadOnlyList<WhisperGpuDevice> detected, int selectedIndex)
    {
        _updatingGpuList = true;
        try
        {
            _pronGpuDevice.Items.Clear();
            var choices = detected.Count == 0
                ? Enumerable.Range(0, 16).Select(i => new WhisperGpuDevice(i, "Vulkan device (not identified)")).ToList()
                : detected.OrderBy(d => d.Index).ToList();
            if (choices.All(d => d.Index != selectedIndex))
                choices.Add(new(selectedIndex, "Previously selected (not detected)"));
            _pronGpuDevice.Items.AddRange(choices.Cast<object>().ToArray());
            _pronGpuDevice.SelectedItem = choices.Single(d => d.Index == selectedIndex);
        }
        finally { _updatingGpuList = false; }
    }

    private Task DetectWhisperGpus() =>
        RunPronunciationOperation(PronunciationOperation.GpuDetection, "Detecting Vulkan GPUs in a separate worker…",
            stop => _whisperRecognition.DetectGpusAsync(stop), (devices, _) =>
            {
                PopulateGpuChoices(devices, CurrentRecognition.GpuDevice);
                _pronStatus.Text = devices.Count == 0
                    ? "No Vulkan GPU detected. Manual indices remain available; use CPU if needed."
                    : $"Detected {devices.Count} Vulkan device(s). Select your GPU by name.";
            });

    private void RefreshRecognizer()
    {
        var settings = CurrentRecognition;
        var windows = settings.Engine != RecognitionEngine.Whisper ? _pronRecognition.Availability(_course.SpeechCulture) : null;
        var whisper = settings.Engine != RecognitionEngine.Windows ? _whisperRecognition.Availability(settings.Model) : null;
        _pronRecognitionAvailable = settings.Engine switch
        {
            RecognitionEngine.Windows => windows!.Available,
            RecognitionEngine.Whisper => whisper!.Available,
            _ => windows!.Available && whisper!.Available
        };
        _pronRecognizer.Text = string.Join(Environment.NewLine, new[] { windows?.Message, whisper?.Message }.Where(x => x is not null));
    }

    private Task DownloadWhisperModel()
    {
        if (_pronOperation is not null || _pronModel.SelectedItem is not WhisperModelSpec spec) return Task.CompletedTask;
        var version = _pronContextVersion;
        return RunPronunciationOperation(PronunciationOperation.Download, $"Downloading Whisper {spec.Name} ({spec.Bytes / 1e9:0.00} GB)…", async stop =>
        {
            await _whisperRecognition.DownloadAsync(spec.Model, (received, total) =>
                OnPronunciationUiAsync(() =>
                {
                    if (IsCurrentPronunciation(version) && !stop.IsCancellationRequested)
                        _pronStatus.Text = received == total ? "Verifying downloaded model…" :
                            $"Downloading {spec.Name}: {received / 1e6:0} / {total / 1e6:0} MB ({100.0 * received / total:0}%).";
                }), stop).ConfigureAwait(false);
            return true;
        }, (_, _) =>
        {
            RefreshRecognizer();
            _pronStatus.Text = $"Whisper {spec.Name} downloaded and verified. You can check the same recording.";
        });
    }

    private void RefreshPronunciationButtons()
    {
        bool idle = _pronShown && !SpeechOperationActive;
        bool hasRecording = _pronRecording is not null;
        bool recording = _pronShown && _pronOperation is not null && _pronOperationKind == PronunciationOperation.Recording;
        UpdateRecordingToggle(_pronRecord, recording, _pronStopping, idle && _pronMic.SelectedItem is Microphone);
        _pronStop.Visible = _pronShown && _pronOperation is not null && !recording;
        _pronStop.Enabled = _pronStop.Visible && !_pronStopping;
        _pronStop.Text = _pronOperation is null ? "Stop" : _pronOperationKind switch
        {
            PronunciationOperation.Playback => "Stop playback",
            PronunciationOperation.Download => "Cancel download",
            PronunciationOperation.GpuDetection => "Cancel detection",
            _ => "Cancel check"
        };
        _pronReplay.Enabled = idle && hasRecording;
        _pronAnalyze.Enabled = idle && hasRecording && _pronRecognitionAvailable;
        _pronDiscard.Enabled = idle && hasRecording;
        _pronListen.Enabled = _pronSlow.Enabled = idle;
        _pronStopReference.Enabled = idle;
        _pronMic.Enabled = _pronRefresh.Enabled = idle;
        _pronPrivacy.Enabled = idle;
        _pronEngine.Enabled = idle;
        var whisperSelected = CurrentRecognition.Engine != RecognitionEngine.Windows;
        _pronModel.Enabled = _pronGpu.Enabled = _pronDownload.Enabled = idle && whisperSelected;
        _pronGpuDevice.Enabled = _pronDetectGpus.Enabled = idle && whisperSelected && _pronGpu.Checked;
        _pronKeepModel.Enabled = idle && whisperSelected;
        _pronRelease.Enabled = idle && _whisperRecognition.WorkerRunning;
        _pronModelFolder.Enabled = idle;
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
        if (!_pronShown || SpeechOperationActive) return;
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
                if (_pronShown && kind is PronunciationOperation.Download or PronunciationOperation.Recognition or PronunciationOperation.GpuDetection) RefreshRecognizer();
                RefreshSpeechWorkspaces();
            }
        }).ConfigureAwait(false);
    }

    private Task TogglePronunciationRecording()
    {
        if (!_pronRecord.Enabled) return Task.CompletedTask;
        if (_pronOperation is not null && _pronOperationKind == PronunciationOperation.Recording)
        {
            StopPronunciationOperation();
            return Task.CompletedTask;
        }
        return RecordPronunciation();
    }

    private Task RecordPronunciation()
    {
        if (_pronMic.SelectedItem is not Microphone microphone || _pronOperation is not null) return Task.CompletedTask;
        ClearPronunciationAttempt();
        return RunPronunciationOperation(PronunciationOperation.Recording, "Recording… speak now, then press Stop or Ctrl+R (20-second limit).",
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
        var settings = CurrentRecognition;
        _pronResult.Clear();
        return RunPronunciationOperation(PronunciationOperation.Recognition,
            settings.Engine == RecognitionEngine.Compare ? "Checking the same recording with both local recognizers…" :
            $"Checking recording with {settings.Engine}… (First Whisper check loads the model.)",
            async stop =>
            {
                var jobs = new List<Task<RecognitionRun>>();
                if (settings.Engine != RecognitionEngine.Whisper)
                    jobs.Add(CheckEngineAsync("Windows Speech", () => _pronRecognition.TranscribeAsync(sample, culture, stop), stop));
                if (settings.Engine != RecognitionEngine.Windows)
                    jobs.Add(CheckEngineAsync($"Whisper {WhisperModels.Get(settings.Model).Name}",
                        () => _whisperRecognition.TranscribeAsync(sample, culture, settings, stop), stop));
                return await Task.WhenAll(jobs).ConfigureAwait(false);
            }, (runs, stop) =>
            {
                if (stop.IsCancellationRequested)
                {
                    _pronStatus.Text = "Recognition cancelled.";
                    return;
                }
                _pronResult.Text = string.Join(Environment.NewLine + Environment.NewLine,
                    runs.Select(run => DescribeRun(expected, run, culture)));
                _pronStatus.Text = runs.All(run => run.Error is not null)
                    ? "Recognition failed. See engine details; your recording is retained."
                    : "Recognition check complete. This is not a pronunciation score.";
            });
    }

    private static async Task<RecognitionRun> CheckEngineAsync(string name, Func<Task<SpeechTranscript>> recognize, CancellationToken stop)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            var transcript = await recognize().ConfigureAwait(false);
            stop.ThrowIfCancellationRequested();
            return new(name, transcript, null, timer.Elapsed);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(name, null, ex.Message, timer.Elapsed); }
    }

    private static string DescribeRun(Phrase expected, RecognitionRun run, string culture)
    {
        var heading = $"=== {run.Engine} · {run.Elapsed.TotalSeconds:0.0}s ===" + Environment.NewLine;
        if (run.Error is not null) return heading + "Recognition unavailable: " + run.Error;
        var transcript = run.Transcript!;
        return heading + (string.IsNullOrWhiteSpace(transcript.Detail) ? "" : transcript.Detail + Environment.NewLine) +
            DescribeTranscript(expected, transcript, culture);
    }

    internal static string DescribeTranscript(Phrase expected, SpeechTranscript transcript, string culture)
    {
        if (string.IsNullOrWhiteSpace(transcript.Text))
            return $"Expected: {expected.Text}\r\nRecognized: (no words recognized)\r\n\r\n" +
                "Listen to your recording. Check microphone level, reduce background noise and try the phrase again. " +
                "Either recognizer can miss or hallucinate words, especially on very short or quiet clips.";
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
            text.AppendLine("Replay your recording and compare the reference. Check whether the difference is repeatable before changing your pronunciation. " +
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
