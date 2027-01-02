using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed partial class MainForm
{
    private readonly TabPage _labTab = new("Sound lab") { BackColor = Canvas };
    private readonly TabControl _labModes = new() { Name = "SoundLabModes", Dock = DockStyle.Fill };
    private readonly TabPage _labCoachPage = new("Sound coaching") { BackColor = Canvas };
    private readonly TabPage _labEarPage = new("Ear training") { BackColor = Canvas };
    private readonly ComboBox _labGroup = new() { Name = "SoundLabGroup", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, DropDownWidth = 390 };
    private readonly ListBox _labTargets = new() { Name = "SoundLabTargets", Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly Label _labGroupNote = LabelOf("", 10, Muted);
    private readonly Label _labTargetText = LabelOf("", 25, Ink, true);
    private readonly Label _labTargetReading = LabelOf("", 12, Muted);
    private readonly TextBox _labCue = new() { Name = "SoundLabCue", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
        BackColor = Paper, ForeColor = Ink, Font = new Font("Segoe UI", 10), ScrollBars = ScrollBars.Vertical };
    private readonly ComboBox _labMic = new() { Name = "SoundLabMicrophone", DropDownStyle = ComboBoxStyle.DropDownList, Width = 215, DropDownWidth = 390 };
    private readonly Button _labRefresh = ButtonOf("Refresh mics");
    private readonly Button _labReferenceListen = ButtonOf("▶ Reference", true);
    private readonly Button _labRecord = ButtonOf("● Record", true);
    private readonly Button _labStop = ButtonOf("Stop");
    private readonly Button _labPlay = ButtonOf("▶ My recording");
    private readonly Button _labCompare = ButtonOf("Compare sounds", true);
    private readonly Button _labDiscard = ButtonOf("Discard");
    private readonly Button _labCheckWords = ButtonOf("Check words");
    private readonly TabControl _labResultsTabs = new() { Name = "SoundLabResultsTabs", Dock = DockStyle.Fill };
    private readonly TabPage _labMeasurementsPage = new("Sound measurements");
    private readonly TabPage _labWordsPage = new("Recognized words");
    private readonly TextBox _labTranscript = new() { Name = "SoundLabTranscript", Dock = DockStyle.Fill, Multiline = true,
        ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Paper, ForeColor = Ink, Font = new Font("Segoe UI", 10) };
    private readonly Label _labStatus = LabelOf("", 10, Accent);
    private readonly AcousticPlot _labPlot = new();
    private readonly VowelMapPlot _labVowelPlot = new();
    private readonly TabControl _labChartTabs = new() { Name = "SoundLabChartTabs", Dock = DockStyle.Fill };
    private readonly TabPage _labPitchPage = new("Pitch and energy");
    private readonly TabPage _labVowelPage = new("My vowel map");
    private readonly Button _labResetVowels = ButtonOf("Reset vowel map");
    private readonly VowelContrastSession _labVowels = new();
    private string _labBaseReport = "";
    private long _labRecordingId;
    private readonly TextBox _labReport = new() { Name = "SoundLabReport", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
        ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 10), BackColor = Paper, ForeColor = Ink };

    private readonly ComboBox _earGroup = new() { Name = "EarTrainingGroup", DropDownStyle = ComboBoxStyle.DropDownList, Width = 350, DropDownWidth = 450 };
    private readonly CheckBox _earDue = new() { Name = "EarTrainingDueOnly", Text = "Due & new only", AutoSize = true, Checked = true, Margin = new Padding(5, 10, 0, 0) };
    private readonly Label _earHistory = LabelOf("", 11, Muted);
    private readonly Label _earPrompt = LabelOf("", 17, Ink, true);
    private readonly Label _earDescription = LabelOf("", 11, Muted);
    private readonly ListBox _earChoices = new() { Name = "EarTrainingChoices", Dock = DockStyle.Fill, IntegralHeight = false, Font = new Font("Segoe UI", 15) };
    private readonly Button _earNext = ButtonOf("Start / next", true);
    private readonly Button _earListen = ButtonOf("▶ Listen", true);
    private readonly Button _earStop = ButtonOf("Cancel audio");
    private readonly Button _earCheck = ButtonOf("Check answer", true);
    private readonly Button _earPractise = ButtonOf("Practise heard sound");
    private readonly Label _earStatus = LabelOf("", 10, Accent);
    private readonly TextBox _earFeedback = new() { Name = "EarTrainingFeedback", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
        ScrollBars = ScrollBars.Vertical, Font = new Font("Segoe UI", 11), BackColor = Paper, ForeColor = Ink };

    private readonly IPronunciationReference _labReferenceSource;
    private bool _labShown, _labLoading, _labStopping;
    private int _labVersion;
    private CancellationTokenSource? _labOperation;
    private LabOperation _labKind;
    private RecordedSpeech? _labRecording;
    private ReferenceSample? _labReference;
    private SoundQuestion? _earQuestion;
    private ReferenceSample? _earReference;
    private bool _earHeard, _earAnswered;
    private string? _earPrevious;
    private enum LabOperation { Record, Reference, Replay, Compare, Words, EarListen }
    private sealed record LabGroup(string Title, SoundDrill? Drill) { public override string ToString() => Title; }
    private sealed record EarChoice(SoundTarget Target)
    {
        public override string ToString() => $"{Target.Display}   —   {Target.Meaning}";
    }
    private sealed record ComparisonResult(AcousticProfile Learner, ReferenceSample? Reference, AcousticProfile? ReferenceProfile, string? ReferenceIssue);

    private SoundTarget? LabTarget => _labTargets.SelectedItem as SoundTarget;
    private bool LabIdle => _labShown && !SpeechOperationActive;

    private void BuildSoundLab()
    {
        _labTargetText.Name = "SoundLabTargetText";
        _labTargetReading.Name = "SoundLabReading";
        _labStatus.Name = "SoundLabStatus";
        _labReferenceListen.Name = "SoundLabListenReference";
        _labRecord.Name = "SoundLabRecord";
        _labStop.Name = "SoundLabStop";
        _labPlay.Name = "SoundLabPlay";
        _labCompare.Name = "SoundLabCompare";
        _labDiscard.Name = "SoundLabDiscard";
        _labCheckWords.Name = "SoundLabCheckWords";
        _labResetVowels.Name = "SoundLabResetVowels";
        _earNext.Name = "EarTrainingNext";
        _earListen.Name = "EarTrainingListen";
        _earStop.Name = "EarTrainingStop";
        _earCheck.Name = "EarTrainingCheck";
        _earPractise.Name = "EarTrainingPractise";
        _earPrompt.Name = "EarTrainingPrompt";
        _earStatus.Name = "EarTrainingStatus";
        _earHistory.Name = "EarTrainingHistory";

        _labModes.TabPages.AddRange([_labCoachPage, _labEarPage]);
        _labTab.Controls.Add(_labModes);
        var coach = Grid(2, 1, Canvas);
        coach.Padding = new Padding(12);
        coach.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
        coach.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var side = Grid(1, 5, Paper);
        side.Padding = new Padding(10);
        side.Margin = new Padding(0, 0, 10, 0);
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 116));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        side.Controls.Add(LabelOf("Choose a sound or phrase", 11, Ink, true), 0, 0);
        side.Controls.Add(_labGroup, 0, 1);
        _labTargets.ItemHeight = 32;
        side.Controls.Add(_labTargets, 0, 2);
        side.Controls.Add(_labGroupNote, 0, 3);
        side.Controls.Add(Flow(_labResetVowels), 0, 4);
        coach.Controls.Add(side, 0, 0);

        var panel = Grid(1, 7, Paper);
        panel.Padding = new Padding(10);
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _labTargetText.TextAlign = ContentAlignment.MiddleCenter;
        _labTargetReading.TextAlign = ContentAlignment.MiddleCenter;
        panel.Controls.Add(_labTargetText, 0, 0);
        panel.Controls.Add(_labTargetReading, 0, 1);
        panel.Controls.Add(_labCue, 0, 2);
        panel.Controls.Add(Flow(_labMic, _labRefresh, _labReferenceListen, _labCheckWords), 0, 3);
        panel.Controls.Add(Flow(_labRecord, _labStop, _labPlay, _labCompare, _labDiscard), 0, 4);
        panel.Controls.Add(_labStatus, 0, 5);
        var results = Grid(1, 2, Paper);
        results.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        results.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        _labPitchPage.Controls.Add(_labPlot);
        _labVowelPage.Controls.Add(_labVowelPlot);
        _labChartTabs.TabPages.AddRange([_labPitchPage, _labVowelPage]);
        results.Controls.Add(_labChartTabs, 0, 0);
        _labMeasurementsPage.Controls.Add(_labReport);
        _labWordsPage.Controls.Add(_labTranscript);
        _labResultsTabs.TabPages.AddRange([_labMeasurementsPage, _labWordsPage]);
        results.Controls.Add(_labResultsTabs, 0, 1);
        panel.Controls.Add(results, 0, 6);
        coach.Controls.Add(panel, 1, 0);
        _labCoachPage.Controls.Add(coach);

        var ear = Grid(1, 8, Paper);
        ear.Padding = new Padding(18, 12, 18, 12);
        ear.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        ear.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        ear.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        ear.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        ear.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        ear.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        ear.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        ear.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        ear.Controls.Add(Flow(_earGroup, _earDue, _earNext), 0, 0);
        ear.Controls.Add(_earDescription, 0, 1);
        ear.Controls.Add(_earHistory, 0, 2);
        ear.Controls.Add(_earPrompt, 0, 3);
        ear.Controls.Add(_earChoices, 0, 4);
        ear.Controls.Add(Flow(_earListen, _earStop, _earCheck, _earPractise), 0, 5);
        ear.Controls.Add(_earStatus, 0, 6);
        ear.Controls.Add(_earFeedback, 0, 7);
        _labEarPage.Controls.Add(ear);

        _labModes.SelectedIndexChanged += (_, _) =>
        {
            if (!_labShown || _labLoading) return;
            ClearLabAudio();
            ResetEarQuestion();
            ShowLabTarget();
            RefreshEarSummary();
            RefreshSoundLabButtons();
        };
        _labGroup.SelectedIndexChanged += (_, _) => { if (_labShown && !_labLoading) PopulateLabTargets(); };
        _labTargets.SelectedIndexChanged += (_, _) =>
        {
            if (_labShown && !_labLoading)
            {
                ClearLabAudio();
                ShowLabTarget();
                RefreshSoundLabButtons();
            }
        };
        _labMic.SelectedIndexChanged += (_, _) => RefreshSoundLabButtons();
        _labRefresh.Click += (_, _) => RefreshLabMics();
        _labReferenceListen.Click += async (_, _) => await ListenLabReference();
        _labRecord.Click += async (_, _) => await ToggleLabRecording();
        _labStop.Click += (_, _) => StopLabOperation();
        _labPlay.Click += async (_, _) => await PlayLabRecording();
        _labCompare.Click += async (_, _) => await CompareLabSounds();
        _labCheckWords.Click += async (_, _) => await CheckLabWords();
        _labResetVowels.Click += (_, _) =>
        {
            _labVowels.Reset((_labGroup.SelectedItem as LabGroup)?.Drill);
            UpdateVowelMap();
            _labStatus.Text = "Vowel map reset. Current recording is retained.";
            RefreshSoundLabButtons();
        };
        _labDiscard.Click += (_, _) =>
        {
            _labRecording = null;
            _labPlot.ShowProfiles(null, null);
            _labBaseReport = "";
            UpdateVowelMap();
            _labTranscript.Clear();
            _labStatus.Text = "Recording discarded.";
            RefreshSoundLabButtons();
        };
        _earGroup.SelectedIndexChanged += (_, _) =>
        {
            if (!_labShown || _labLoading) return;
            ResetEarQuestion();
            _earPrevious = null;
            RefreshEarSummary();
            RefreshSoundLabButtons();
        };
        _earDue.CheckedChanged += (_, _) =>
        {
            if (!_labShown || _labLoading) return;
            ResetEarQuestion();
            RefreshEarSummary();
            RefreshSoundLabButtons();
        };
        _earNext.Click += (_, _) => NextEarQuestion();
        _earListen.Click += async (_, _) => await ListenEarQuestion();
        _earStop.Click += (_, _) => StopLabOperation();
        _earChoices.SelectedIndexChanged += (_, _) => RefreshSoundLabButtons();
        _earCheck.Click += (_, _) => CheckEarQuestion();
        _earPractise.Click += (_, _) => PractiseEarAnswer();
        RefreshSoundLabButtons();
    }

    private void EnterSoundLab()
    {
        if (_course is null || _lesson is null) return;
        _labShown = true;
        ClearLabAudio();
        ResetEarQuestion();
        var groups = SoundDrills.ForCulture(_course.SpeechCulture);
        _labLoading = true;
        try
        {
            _labGroup.Items.Clear();
            _labGroup.Items.Add(new LabGroup("Current Learn phrase", null));
            _labGroup.Items.AddRange(groups.Select(d => new LabGroup(d.Title, d)).Cast<object>().ToArray());
            _labGroup.SelectedIndex = 0;
            _earGroup.Items.Clear();
            _earGroup.Items.AddRange(groups.Cast<object>().ToArray());
            if (groups.Count > 0) _earGroup.SelectedIndex = 0;
            _earPrevious = null;
        }
        finally { _labLoading = false; }
        PopulateLabTargets();
        RefreshLabMics();
        RefreshEarSummary();
        RefreshSoundLabButtons();
    }

    private void LeaveSoundLab()
    {
        if (!_labShown) return;
        _labShown = false;
        _labVowels.Reset(null);
        ClearLabAudio();
        ResetEarQuestion();
        if (!InSpeechWorkspace && !CurrentRecognition.KeepWhisperLoaded) _whisperRecognition.Release();
        RefreshSoundLabButtons();
    }

    private void PopulateLabTargets()
    {
        ClearLabAudio();
        var group = (_labGroup.SelectedItem as LabGroup)?.Drill;
        _labVowels.Reset(group);
        _labLoading = true;
        try
        {
            _labTargets.Items.Clear();
            IReadOnlyList<SoundTarget> targets = group?.Targets ?? [SoundDrills.FromPhrase(Phrase)];
            _labTargets.Items.AddRange(targets.Cast<object>().ToArray());
            _labTargets.SelectedIndex = 0;
        }
        finally { _labLoading = false; }
        _labGroupNote.Text = group?.Description ?? "The current phrase follows your Learn workspace. Choose a drill to practise specific sounds.";
        ShowLabTarget();
        RefreshSoundLabButtons();
    }

    private void ShowLabTarget()
    {
        var target = LabTarget;
        _labTargetText.Text = target?.Text ?? "";
        _labTargetReading.Text = target is null ? "" : string.Join("  ·  ", new[] { target.Reading, target.Meaning }.Where(x => !string.IsNullOrWhiteSpace(x)));
        _labCue.Text = target?.Cue ?? "";
        _labStatus.Text = "Listen to a reference, record yourself, then compare. No accent or phoneme score.";
        UpdateVowelMap();
    }

    private void RefreshLabMics()
    {
        if (!_labShown || SpeechOperationActive) return;
        var previous = _labMic.SelectedItem as Microphone;
        _labMic.Items.Clear();
        try
        {
            _labMic.Items.AddRange(_pronAudio.Microphones().Cast<object>().ToArray());
            if (_labMic.Items.Count > 0)
            {
                var index = _labMic.Items.Cast<Microphone>().ToList().FindIndex(m => m.Number == previous?.Number && m.Name == previous?.Name);
                _labMic.SelectedIndex = Math.Max(0, index);
            }
            else _labStatus.Text = "No microphone detected. Reference playback and ear training are still available.";
        }
        catch (Exception ex) { _labStatus.Text = "Microphone enumeration failed: " + ex.Message; }
        RefreshSoundLabButtons();
    }

    private void ClearLabAudio()
    {
        ++_labVersion;
        _labRecording = null;
        _labReference = null;
        _labPlot.ShowProfiles(null, null);
        _labBaseReport = "";
        UpdateVowelMap();
        _labTranscript.Clear();
        StopLabOperation();
    }

    private void StopLabOperation()
    {
        if (_labOperation is null || _labStopping) return;
        var operation = _labOperation;
        _labStopping = true;
        if (_labShown)
        {
            if (_labKind == LabOperation.EarListen) _earStatus.Text = "Stopping playback…";
            else _labStatus.Text = _labKind == LabOperation.Record ? "Finishing recording…" : "Stopping…";
        }
        RefreshSoundLabButtons();
        operation.Cancel();
    }

    private void RefreshSoundLabButtons()
    {
        bool idle = LabIdle, coach = idle && _labModes.SelectedTab == _labCoachPage, ear = idle && _labModes.SelectedTab == _labEarPage;
        _labGroup.Enabled = _labTargets.Enabled = _labMic.Enabled = _labRefresh.Enabled = coach;
        _labReferenceListen.Enabled = coach && LabTarget is not null;
        _labResetVowels.Enabled = coach && _labVowelPlot.Points.Count > 0;
        bool recording = _labShown && _labModes.SelectedTab == _labCoachPage && _labOperation is not null && _labKind == LabOperation.Record;
        UpdateRecordingToggle(_labRecord, recording, _labStopping, coach && LabTarget is not null && _labMic.SelectedItem is Microphone);
        _labPlay.Enabled = _labCompare.Enabled = _labDiscard.Enabled = _labCheckWords.Enabled = coach && _labRecording is not null;
        _labStop.Visible = _labShown && _labOperation is not null && _labKind is not (LabOperation.EarListen or LabOperation.Record);
        _labStop.Enabled = _labStop.Visible && !_labStopping;
        _labStop.Text = "Cancel";
        _earGroup.Enabled = _earDue.Enabled = ear;
        _earNext.Enabled = ear && _earGroup.SelectedItem is SoundDrill;
        _earNext.Text = _earQuestion is null ? "Start / next" : _earAnswered ? "Next question" : "Skip / next";
        _earListen.Enabled = ear && _earQuestion is not null;
        _earStop.Enabled = _labShown && _labOperation is not null && _labKind == LabOperation.EarListen && !_labStopping;
        _earChoices.Enabled = ear && _earQuestion is not null && !_earAnswered;
        _earCheck.Enabled = ear && _earQuestion is not null && _earHeard && !_earAnswered && _earChoices.SelectedItem is EarChoice;
        _earPractise.Enabled = ear && _earAnswered && _earQuestion is not null;
    }

    private SpeechPreference LabVoicePreference()
    {
        var selected = _progress.ForSpeech(_course.SpeechCulture);
        // Capture immutable values on the UI thread before the synthesizer starts.
        return new() { Mode = selected.Mode, VoiceName = selected.VoiceName, NormalRate = selected.NormalRate, SlowRate = selected.SlowRate };
    }

    private Task ListenLabReference()
    {
        var target = LabTarget;
        if (!LabIdle || target is null) return Task.CompletedTask;
        var cached = _labReference;
        var culture = _course.SpeechCulture;
        var preference = LabVoicePreference();
        return RunLabOperation(LabOperation.Reference, "Preparing and playing reference…", async stop =>
        {
            var reference = cached ?? await _labReferenceSource.CreateAsync(target.Text, culture, preference, stop).ConfigureAwait(false);
            stop.ThrowIfCancellationRequested();
            await _pronAudio.PlayAsync(reference.Audio, stop).ConfigureAwait(false);
            return reference;
        }, (reference, stop) =>
        {
            if (stop.IsCancellationRequested) { _labStatus.Text = "Reference stopped."; return; }
            _labReference = reference;
            _labStatus.Text = $"Reference: {reference.VoiceName} · rate {reference.Rate}. Record yourself when ready.";
        });
    }

    private Task ToggleLabRecording()
    {
        if (!_labRecord.Enabled) return Task.CompletedTask;
        if (_labOperation is not null && _labKind == LabOperation.Record)
        {
            StopLabOperation();
            return Task.CompletedTask;
        }
        return RecordLab();
    }

    private Task RecordLab()
    {
        if (!LabIdle || _labMic.SelectedItem is not Microphone mic || LabTarget is null) return Task.CompletedTask;
        _labRecording = null;
        _labBaseReport = "";
        UpdateVowelMap();
        _labTranscript.Clear();
        _labPlot.ShowProfiles(null, null);
        return RunLabOperation(LabOperation.Record, "Recording… say the target, then press Stop or Ctrl+R (20-second limit).",
            stop => _pronAudio.RecordAsync(mic.Number, stop), (clip, _) =>
            {
                _labRecording = clip;
                _labRecordingId++;
                _labStatus.Text = $"Recorded {clip.Duration.TotalSeconds:0.0}s. Play your recording or compare sounds.";
            });
    }

    private Task PlayLabRecording()
    {
        var clip = _labRecording;
        if (!LabIdle || clip is null) return Task.CompletedTask;
        return RunLabOperation(LabOperation.Replay, "Playing your recording…", async stop =>
        {
            await _pronAudio.PlayAsync(clip, stop).ConfigureAwait(false);
            return true;
        }, (_, stop) => _labStatus.Text = stop.IsCancellationRequested ? "Playback stopped." : "Playback finished.");
    }

    private Task CompareLabSounds()
    {
        var target = LabTarget;
        var clip = _labRecording;
        if (!LabIdle || target is null || clip is null) return Task.CompletedTask;
        var cached = _labReference;
        var culture = _course.SpeechCulture;
        var preference = LabVoicePreference();
        var group = (_labGroup.SelectedItem as LabGroup)?.Drill;
        long recordingId = _labRecordingId;
        _labPlot.ShowProfiles(null, null);
        _labBaseReport = "";
        UpdateVowelMap();
        _labResultsTabs.SelectedTab = _labMeasurementsPage;
        return RunLabOperation(LabOperation.Compare, "Measuring local audio and reference…", async stop =>
        {
            var learner = await AcousticAudio.AnalyzeAsync(clip, target.EstimateVowel, stop).ConfigureAwait(false);
            ReferenceSample? reference = cached;
            AcousticProfile? profile = null;
            string? issue = null;
            try
            {
                reference ??= await _labReferenceSource.CreateAsync(target.Text, culture, preference, stop).ConfigureAwait(false);
                profile = await AcousticAudio.AnalyzeAsync(reference.Audio, target.EstimateVowel, stop).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { throw; }
            catch (Exception ex) { issue = ex.Message; reference = null; }
            stop.ThrowIfCancellationRequested();
            return new ComparisonResult(learner, reference, profile, issue);
        }, (result, stop) =>
        {
            if (stop.IsCancellationRequested) { _labStatus.Text = "Comparison cancelled."; return; }
            _labReference = result.Reference;
            _labPlot.ShowProfiles(result.Learner, result.ReferenceProfile);
            _labBaseReport = AcousticFeedback.Describe(target, result.Learner, result.ReferenceProfile, result.ReferenceIssue);
            if (group is not null && target.EstimateVowel) _labVowels.Record(group, target, recordingId, result.Learner.Vowel);
            UpdateVowelMap();
            var name = result.Reference?.VoiceName;
            _labStatus.Text = name is null ? "Your recording analysed; reference unavailable. See details."
                : $"Comparison ready · reference: {name} · pitch and energy are shown on normalized time axes.";
        });
    }

    private void UpdateVowelMap()
    {
        var drill = (_labGroup.SelectedItem as LabGroup)?.Drill;
        var points = _labVowels.Points(drill);
        _labVowelPlot.ShowPoints(points);
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(_labBaseReport)) lines.Add(_labBaseReport);
        if (_labShown && drill?.Targets.Any(t => t.EstimateVowel) == true)
        {
            lines.Add("Personal vowel map (current drill; prompted sounds, not detected phonemes):");
            foreach (var point in points)
                lines.Add($"• {point.Target.Display}: F1/F2 {point.F1Hz:0}/{point.F2Hz:0} Hz · {point.Recordings} separate recording(s).");
            lines.Add(_labVowels.Suggestion(drill));
        }
        _labReport.Text = string.Join(Environment.NewLine + Environment.NewLine, lines);
    }

    private Task CheckLabWords()
    {
        var target = LabTarget;
        var sample = _labRecording;
        if (!LabIdle || target is null || sample is null) return Task.CompletedTask;
        var settings = _progress.Recognition.Validated();
        var culture = _course.SpeechCulture;
        // A current Learn phrase may have authored valid alternate answers;
        // retain them instead of treating the Sound Lab display target as the
        // complete list of acceptable responses.
        var expected = (_labGroup.SelectedItem as LabGroup)?.Drill is null
            ? Phrase : new Phrase(target.Id, target.Text, target.Meaning, target.Cue);
        _labTranscript.Clear();
        _labResultsTabs.SelectedTab = _labWordsPage;
        return RunLabOperation(LabOperation.Words, $"Checking words with {settings.Engine} (settings from Pronunciation)…", async stop =>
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
            if (stop.IsCancellationRequested) { _labStatus.Text = "Recognition cancelled."; return; }
            _labTranscript.Text = string.Join(Environment.NewLine + Environment.NewLine, runs.Select(run => DescribeRun(expected, run, culture)));
            _labStatus.Text = runs.All(run => run.Error is not null)
                ? "Recognition unavailable. Check engine/model settings in Pronunciation."
                : "Words checked. Refer to sound measurements for separate acoustic observations.";
        });
    }

    private void ResetEarQuestion()
    {
        ++_labVersion;
        StopLabOperation();
        _earQuestion = null;
        _earReference = null;
        _earHeard = _earAnswered = false;
        _earChoices.Items.Clear();
        _earFeedback.Clear();
        _earPrompt.Text = "Choose a sound set, then Start / next.";
        _earStatus.Text = "Listen before choosing. Answers measure listening practice, not your spoken pronunciation.";
    }

    private void RefreshEarSummary()
    {
        if (!_labShown || _earGroup.SelectedItem is not SoundDrill group)
        {
            _earHistory.Text = "";
            _earDescription.Text = "No sound sets for this course.";
            return;
        }
        _earDescription.Text = group.Description;
        var history = group.Targets.Select(t => CourseProgress.FindSoundReview(group.Id, t.Id)).OfType<ReviewEntry>().ToArray();
        int attempts = history.Sum(h => h.Attempts), correct = history.Sum(h => h.Correct);
        int due = SoundPractice.DueAndNew(group, CourseProgress, DateTimeOffset.UtcNow).Count;
        _earHistory.Text = $"Due or new: {due}/{group.Targets.Count}   ·   Listening attempts: {attempts}   ·   Correct: {correct}";
    }

    private void NextEarQuestion()
    {
        if (!LabIdle || _earGroup.SelectedItem is not SoundDrill group) return;
        ResetEarQuestion();
        var question = SoundPractice.Next(group, CourseProgress, DateTimeOffset.UtcNow, _earDue.Checked, _earPrevious);
        if (question is null)
        {
            _earPrompt.Text = "No sounds currently due in this set.";
            _earStatus.Text = "Uncheck Due & new only to practise again, or choose another set.";
        }
        else
        {
            _earQuestion = question;
            _earPrevious = question.Answer.Id;
            _earChoices.Items.AddRange(question.Choices.Select(t => new EarChoice(t)).Cast<object>().ToArray());
            _earPrompt.Text = "Listen. Which sound did you hear?";
            _earStatus.Text = "Play the hidden reference before submitting an answer.";
        }
        RefreshEarSummary();
        RefreshSoundLabButtons();
    }

    private Task ListenEarQuestion()
    {
        var question = _earQuestion;
        if (!LabIdle || question is null) return Task.CompletedTask;
        var cached = _earReference;
        var preference = LabVoicePreference();
        return RunLabOperation(LabOperation.EarListen, "Playing the hidden reference…", async stop =>
        {
            var reference = cached ?? await _labReferenceSource.CreateAsync(question.Answer.Text, question.Drill.Culture, preference, stop).ConfigureAwait(false);
            stop.ThrowIfCancellationRequested();
            await _pronAudio.PlayAsync(reference.Audio, stop).ConfigureAwait(false);
            return reference;
        }, (reference, stop) =>
        {
            if (stop.IsCancellationRequested) { _earStatus.Text = "Playback stopped."; return; }
            _earReference = reference;
            _earHeard = true;
            _earStatus.Text = _earAnswered ? "Reference replayed." : "Choose the sound you heard, then check your answer.";
        });
    }

    private void CheckEarQuestion()
    {
        if (!LabIdle || !_earHeard || _earAnswered || _earQuestion is not { } question || _earChoices.SelectedItem is not EarChoice choice)
            return;
        _earAnswered = true;
        bool correct = question.IsCorrect(choice.Target);
        var entry = SoundPractice.Record(CourseProgress, question, choice.Target, DateTimeOffset.UtcNow);
        bool saved = SaveProgress();
        _earFeedback.Text = $"{(correct ? "Correct!" : "Not quite.")} Heard: {question.Answer.Display} — {question.Answer.Meaning}.{Environment.NewLine}" +
            (!correct ? $"You selected: {choice.Target.Display}.{Environment.NewLine}" : "") +
            question.Answer.Cue + Environment.NewLine +
            $"Next review: {entry.DueUtc.ToLocalTime():g}. " + (saved ? "" : "Progress could not be saved.");
        _earStatus.Text = "Replay the sound, practise it in Sound coaching, or select Next question.";
        RefreshEarSummary();
        RefreshSoundLabButtons();
    }

    private void PractiseEarAnswer()
    {
        if (!LabIdle || !_earAnswered || _earQuestion is not { } question) return;
        var group = _labGroup.Items.Cast<LabGroup>().FirstOrDefault(g => g.Drill?.Id == question.Drill.Id);
        if (group is null) return;
        string targetId = question.Answer.Id;
        _labModes.SelectedTab = _labCoachPage;
        _labGroup.SelectedItem = group;
        var target = _labTargets.Items.Cast<SoundTarget>().FirstOrDefault(t => t.Id == targetId);
        if (target is not null) _labTargets.SelectedItem = target;
    }

    private async Task RunLabOperation<T>(LabOperation kind, string message,
        Func<CancellationToken, Task<T>> work, Action<T, CancellationToken> apply)
    {
        if (!LabIdle) return;
        StopSpeech();
        int version = _labVersion;
        using var cancellation = new CancellationTokenSource();
        _labOperation = cancellation;
        _labKind = kind;
        _labStopping = false;
        var status = kind == LabOperation.EarListen ? _earStatus : _labStatus;
        status.Text = message;
        RefreshSoundLabButtons();
        T? result = default;
        Exception? failure = null;
        bool cancelled = false;
        try { result = await work(cancellation.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { cancelled = true; }
        catch (Exception ex) { failure = ex; }
        await OnPronunciationUiAsync(() =>
        {
            try
            {
                if (_labShown && version == _labVersion && !IsDisposed && !Disposing)
                {
                    if (cancelled) status.Text = "Operation cancelled.";
                    else if (failure is not null) status.Text = $"{kind} unavailable: {failure.Message}";
                    else apply(result!, cancellation.Token);
                }
            }
            catch (Exception ex) { status.Text = $"{kind} unavailable: {ex.Message}"; }
            finally
            {
                _labOperation = null;
                _labStopping = false;
                RefreshSpeechWorkspaces();
            }
        }).ConfigureAwait(false);
    }
}
