using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed partial class MainForm
{
    private readonly TabPage _dialogueTab = new("Conversation") { BackColor = Canvas };
    private readonly ComboBox _dialogueScenario = new() { Name = "ConversationScenario", DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
    private readonly Label _dialogueSetting = LabelOf("", 11, Muted);
    private readonly Label _dialogueHistory = LabelOf("", 10, Muted);
    private readonly Label _dialoguePosition = LabelOf("", 10, Accent, true);
    private readonly Label _dialoguePartner = LabelOf("", 21, Ink, true);
    private readonly Label _dialogueMeaning = LabelOf("", 11, Muted);
    private readonly Label _dialogueGoal = LabelOf("", 15, Ink, true);
    private readonly Label _dialogueStatus = LabelOf("", 10, Accent);
    private readonly Label _dialogueEngine = LabelOf("", 10, Muted);
    private readonly TextBox _dialogueReply = new() { Name = "ConversationReply", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 14), MaxLength = 500 };
    private readonly TextBox _dialogueFeedback = new() { Name = "ConversationFeedback", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
        BackColor = Paper, ForeColor = Ink, Font = new Font("Segoe UI", 11) };
    private readonly ComboBox _dialogueMic = new() { Name = "ConversationMicrophone", DropDownStyle = ComboBoxStyle.DropDownList, Width = 245, DropDownWidth = 390 };
    private readonly ComboBox _dialogueTranscripts = new() { Name = "ConversationTranscripts", Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 620 };
    private readonly Button _dialogueStart = ButtonOf("Start / restart", true);
    private readonly Button _dialogueListen = ButtonOf("▶ Listen", true);
    private readonly Button _dialogueSlow = ButtonOf("▶ Slow");
    private readonly Button _dialogueStopReference = ButtonOf("Stop audio");
    private readonly Button _dialogueShowMeaning = ButtonOf("Show meaning");
    private readonly Button _dialogueRefresh = ButtonOf("Refresh mics");
    private readonly Button _dialogueRecord = ButtonOf("● Record", true);
    private readonly Button _dialogueCancel = ButtonOf("Cancel");
    private readonly Button _dialogueReplay = ButtonOf("▶ My recording");
    private readonly Button _dialogueRecognize = ButtonOf("Transcribe");
    private readonly Button _dialogueUseTranscript = ButtonOf("Use transcript");
    private readonly Button _dialogueCheck = ButtonOf("Check reply", true);
    private readonly Button _dialogueReveal = ButtonOf("Show example");
    private readonly Button _dialogueListenReply = ButtonOf("▶ Example");
    private readonly Button _dialogueNext = ButtonOf("Next turn", true);

    private DialogueSession? _dialogueSession;
    private bool _dialogueShown, _dialogueStopping, _dialogueRecognizable;
    private int _dialogueVersion;
    private CancellationTokenSource? _dialogueOperation;
    private DialogueOperation _dialogueKind;
    private RecordedSpeech? _dialogueRecording;
    private enum DialogueOperation { Record, Replay, Transcribe }
    private sealed record TranscriptChoice(string Engine, string Words)
    {
        public override string ToString() => $"{Engine}: {Words}";
    }

    private bool SpeechOperationActive => _pronOperation is not null || _labOperation is not null || _dialogueOperation is not null;
    private bool DialogueIdle => _dialogueShown && !SpeechOperationActive;
    private bool InSpeechWorkspace => _tabs.SelectedTab == _pronTab || _tabs.SelectedTab == _labTab || _tabs.SelectedTab == _dialogueTab;

    private void BuildConversation()
    {
        _dialoguePartner.Name = "ConversationPartner";
        _dialogueMeaning.Name = "ConversationMeaning";
        _dialogueGoal.Name = "ConversationGoal";
        _dialogueStatus.Name = "ConversationStatus";
        _dialogueHistory.Name = "ConversationHistory";
        _dialoguePosition.Name = "ConversationPosition";
        _dialogueStart.Name = "ConversationStart";
        _dialogueRecord.Name = "ConversationRecord";
        _dialogueCancel.Name = "ConversationCancel";
        _dialogueRecognize.Name = "ConversationRecognize";
        _dialogueUseTranscript.Name = "ConversationUseTranscript";
        _dialogueCheck.Name = "ConversationCheck";
        _dialogueReveal.Name = "ConversationReveal";
        _dialogueNext.Name = "ConversationNext";
        _dialogueShowMeaning.Name = "ConversationShowMeaning";
        _dialogueListenReply.Name = "ConversationListenReply";
        var root = Grid(1, 13, Canvas);
        root.Padding = new Padding(18, 10, 18, 10);
        foreach (int height in new[] { 44, 27, 25, 23, 76, 42, 42, 42, 42, 38, 34 })
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.Controls.Add(Flow(_dialogueScenario, _dialogueStart), 0, 0);
        root.Controls.Add(_dialogueSetting, 0, 1);
        root.Controls.Add(_dialogueHistory, 0, 2);
        root.Controls.Add(_dialoguePosition, 0, 3);
        var partner = Grid(1, 2, Paper);
        partner.Padding = new Padding(12, 1, 12, 1);
        partner.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
        partner.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
        partner.Controls.Add(_dialoguePartner, 0, 0);
        partner.Controls.Add(_dialogueMeaning, 0, 1);
        root.Controls.Add(partner, 0, 4);
        root.Controls.Add(Flow(_dialogueListen, _dialogueSlow, _dialogueStopReference, _dialogueShowMeaning), 0, 5);
        root.Controls.Add(_dialogueGoal, 0, 6);
        root.Controls.Add(Flow(LabelOf("Microphone", 10, Muted), _dialogueMic, _dialogueRefresh), 0, 7);
        root.Controls.Add(Flow(_dialogueRecord, _dialogueCancel, _dialogueReplay, _dialogueRecognize), 0, 8);
        var transcriptRow = Grid(2, 1, Canvas);
        transcriptRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        transcriptRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        transcriptRow.Controls.Add(_dialogueTranscripts, 0, 0);
        _dialogueUseTranscript.Dock = DockStyle.Fill;
        transcriptRow.Controls.Add(_dialogueUseTranscript, 1, 0);
        root.Controls.Add(transcriptRow, 0, 9);
        var replyRow = Grid(2, 1, Canvas);
        replyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        replyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        _dialogueReply.PlaceholderText = "Type your reply, or use and correct a transcript…";
        replyRow.Controls.Add(_dialogueReply, 0, 0);
        _dialogueCheck.Dock = DockStyle.Fill;
        _dialogueCheck.Margin = new Padding(3, 0, 0, 0);
        replyRow.Controls.Add(_dialogueCheck, 1, 0);
        root.Controls.Add(replyRow, 0, 10);
        var feedback = Grid(1, 3, Canvas);
        feedback.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        feedback.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        feedback.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        feedback.Controls.Add(_dialogueEngine, 0, 0);
        feedback.Controls.Add(_dialogueStatus, 0, 1);
        feedback.Controls.Add(_dialogueFeedback, 0, 2);
        root.Controls.Add(feedback, 0, 11);
        root.Controls.Add(Flow(_dialogueReveal, _dialogueListenReply, _dialogueNext), 0, 12);
        _dialogueTab.Controls.Add(root);

        _dialogueScenario.SelectedIndexChanged += (_, _) => ResetDialogue();
        _dialogueStart.Click += (_, _) => StartDialogue();
        _dialogueListen.Click += (_, _) => PlayDialoguePartner(false);
        _dialogueSlow.Click += (_, _) => PlayDialoguePartner(true);
        _dialogueStopReference.Click += (_, _) => StopSpeech();
        _dialogueShowMeaning.Click += (_, _) =>
        {
            if (_dialogueSession?.Current is { } turn) _dialogueMeaning.Text = turn.PartnerMeaning;
            RefreshDialogueButtons();
        };
        _dialogueRefresh.Click += (_, _) => RefreshDialogueMics();
        _dialogueMic.SelectedIndexChanged += (_, _) => RefreshDialogueButtons();
        _dialogueRecord.Click += async (_, _) => await ToggleDialogueRecording();
        _dialogueCancel.Click += (_, _) => StopDialogueOperation();
        _dialogueReplay.Click += async (_, _) => await ReplayDialogue();
        _dialogueRecognize.Click += async (_, _) => await TranscribeDialogue();
        _dialogueTranscripts.SelectedIndexChanged += (_, _) => RefreshDialogueButtons();
        _dialogueUseTranscript.Click += (_, _) =>
        {
            if (_dialogueTranscripts.SelectedItem is TranscriptChoice choice)
            {
                _dialogueReply.Text = choice.Words;
                _dialogueReply.Focus();
                _dialogueStatus.Text = "Review or edit the transcript before checking your reply.";
            }
        };
        _dialogueReply.TextChanged += (_, _) => RefreshDialogueButtons();
        _dialogueReply.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CheckDialogueReply(); }
        };
        _dialogueCheck.Click += (_, _) => CheckDialogueReply();
        _dialogueReveal.Click += (_, _) => RevealDialogueReply();
        _dialogueListenReply.Click += (_, _) =>
        {
            if (_dialogueSession?.Current is { } turn) PlaySpeech(turn.Reply.Text, _course.SpeechCulture, false);
        };
        _dialogueNext.Click += (_, _) => AdvanceDialogue();
        RefreshDialogueButtons();
    }

    private void EnterConversation()
    {
        if (_course is null) return;
        _dialogueShown = true;
        _dialogueScenario.Items.Clear();
        _dialogueScenario.Items.AddRange(DialogueCatalog.ForCulture(_course.SpeechCulture).Cast<object>().ToArray());
        if (_dialogueScenario.Items.Count > 0) _dialogueScenario.SelectedIndex = 0;
        ResetDialogue();
        RefreshDialogueMics();
        RefreshDialogueRecognizer();
    }

    private void LeaveConversation()
    {
        if (!_dialogueShown) return;
        _dialogueShown = false;
        ResetDialogue();
        if (!InSpeechWorkspace && !CurrentRecognition.KeepWhisperLoaded) _whisperRecognition.Release();
    }

    private void ResetDialogue()
    {
        StopSpeech();
        _dialogueSession = null;
        ClearDialogueAudio();
        _dialogueSetting.Text = (_dialogueScenario.SelectedItem as DialogueScenario)?.Setting ?? "No scenarios for this course yet.";
        _dialoguePosition.Text = _dialogueScenario.SelectedItem is null ? "" : "Guided conversation";
        _dialoguePartner.Text = "Choose a scenario and start.";
        _dialogueMeaning.Text = _dialogueGoal.Text = _dialogueReply.Text = "";
        _dialogueFeedback.Text = "Listen to your conversation partner, then write or speak a reply. " +
            "Only the scripted replies and their listed variants are checked; other natural replies may also be valid. " +
            "Finished sessions count first-try replies, not pronunciation.";
        _dialogueStatus.Text = "";
        UpdateDialogueHistory();
        RefreshDialogueButtons();
    }

    private void StartDialogue()
    {
        if (!DialogueIdle || _dialogueScenario.SelectedItem is not DialogueScenario scenario) return;
        _dialogueSession = new(scenario, _course.SpeechCulture);
        ShowDialogueTurn();
    }

    private void ShowDialogueTurn()
    {
        StopSpeech();
        ClearDialogueAudio();
        _dialogueReply.Clear();
        _dialogueMeaning.Text = "";
        _dialogueFeedback.Clear();
        if (_dialogueSession?.Current is { } turn)
        {
            _dialoguePosition.Text = $"Turn {_dialogueSession.Index + 1} of {_dialogueSession.Scenario.Turns.Count} · {_dialogueSession.FirstTryCorrect} first-try replies";
            _dialoguePartner.Text = turn.Partner;
            _dialogueGoal.Text = turn.Reply.Meaning;
            _dialogueStatus.Text = "Listen, then reply in the language you're learning.";
        }
        RefreshDialogueButtons();
    }

    private void UpdateDialogueHistory()
    {
        if (_course is null || _dialogueScenario.SelectedItem is not DialogueScenario scenario) { _dialogueHistory.Text = ""; return; }
        _dialogueHistory.Text = CourseProgress.Conversations.TryGetValue(scenario.Id, out var history)
            ? $"Sessions: {history.Sessions} · Last: {history.LastCorrect}/{history.LastTotal} first try · Best: {history.BestCorrect}/{history.BestTotal}"
            : "No completed sessions yet.";
    }

    private void ClearDialogueAudio()
    {
        ++_dialogueVersion;
        _dialogueRecording = null;
        _dialogueTranscripts.Items.Clear();
        StopDialogueOperation();
    }

    private void PlayDialoguePartner(bool slow)
    {
        if (DialogueIdle && _dialogueSession?.Current is { } turn)
        {
            PlaySpeech(turn.Partner, _course.SpeechCulture, slow);
            _dialogueStatus.Text = _status.Text;
        }
    }

    private void CheckDialogueReply()
    {
        if (!DialogueIdle || _dialogueSession is not { Resolved: false, Current: { } turn } session ||
            string.IsNullOrWhiteSpace(_dialogueReply.Text)) return;
        if (session.Submit(_dialogueReply.Text))
        {
            _dialogueFeedback.Text = $"Accepted reply!\r\n\r\nExample: {turn.Reply.Text}\r\n{turn.Reply.Note}";
            _dialogueStatus.Text = "Reply accepted. Listen to the example or continue.";
        }
        else
        {
            _dialogueFeedback.Text = "That does not match the taught replies. A different natural reply may still be valid. " +
                "Try again, or show the example. Accents, characters and word order matter.";
            _dialogueStatus.Text = "Try again or reveal the example.";
        }
        RefreshDialogueButtons();
    }

    private void RevealDialogueReply()
    {
        if (!DialogueIdle || _dialogueSession is not { Resolved: false, Current: { } turn } session) return;
        session.Reveal();
        _dialogueFeedback.Text = $"Example reply: {turn.Reply.Text}\r\n{turn.Reply.Note}" +
            (turn.Reply.AcceptedAnswers is { Count: > 0 } alternatives ? "\r\nOther accepted replies: " + string.Join("  /  ", alternatives) : "");
        _dialogueStatus.Text = "Example revealed — this turn does not count as a first-try reply.";
        RefreshDialogueButtons();
    }

    private void AdvanceDialogue()
    {
        if (!DialogueIdle || _dialogueSession is not { } session || !session.Advance()) return;
        ShowDialogueTurn();
        if (session.Completed)
        {
            if (!CourseProgress.Conversations.TryGetValue(session.Scenario.Id, out var history))
                CourseProgress.Conversations[session.Scenario.Id] = history = new();
            history.Record(session, DateTimeOffset.UtcNow);
            bool saved = SaveProgress();
            _dialoguePosition.Text = "Conversation complete";
            _dialoguePartner.Text = $"{session.FirstTryCorrect} of {session.Scenario.Turns.Count} replies accepted on the first try";
            _dialogueGoal.Text = "";
            _dialogueFeedback.Text = "Try the scene again until the replies come naturally. This score checks the confirmed written replies, not speech sounds, fluency or accent.";
            _dialogueStatus.Text = saved ? "Session saved." : "Session complete; progress could not be saved.";
            UpdateDialogueHistory();
            RefreshDialogueButtons();
        }
    }

    private void RefreshDialogueMics()
    {
        if (!_dialogueShown || SpeechOperationActive) return;
        var prior = _dialogueMic.SelectedItem as Microphone;
        _dialogueMic.Items.Clear();
        try
        {
            _dialogueMic.Items.AddRange(_pronAudio.Microphones().Cast<object>().ToArray());
            if (_dialogueMic.Items.Count > 0)
            {
                var index = _dialogueMic.Items.Cast<Microphone>().ToList().FindIndex(m => m.Number == prior?.Number && m.Name == prior?.Name);
                _dialogueMic.SelectedIndex = Math.Max(0, index);
            }
        }
        catch (Exception ex) { _dialogueStatus.Text = "Microphone unavailable: " + ex.Message; }
        RefreshDialogueButtons();
    }

    private void RefreshDialogueRecognizer()
    {
        if (!_dialogueShown || SpeechOperationActive) return;
        var settings = _progress.Recognition.Validated();
        var windows = settings.Engine != RecognitionEngine.Whisper ? _pronRecognition.Availability(_course.SpeechCulture) : null;
        var whisper = settings.Engine != RecognitionEngine.Windows ? _whisperRecognition.Availability(settings.Model) : null;
        _dialogueRecognizable = windows?.Available == true || whisper?.Available == true;
        _dialogueEngine.Text = $"Recognition: {settings.Engine}" +
            (settings.Engine == RecognitionEngine.Windows ? "" : $" · {WhisperModels.Get(settings.Model).Name}") +
            (_dialogueRecognizable ? " — edit or confirm its transcript before checking." : " — unavailable; configure in Pronunciation. Typing still works.");
        RefreshDialogueButtons();
    }

    private void RefreshDialogueButtons()
    {
        bool idle = DialogueIdle;
        bool turn = idle && _dialogueSession?.Current is not null;
        bool reply = turn && _dialogueSession is { Resolved: false };
        bool recording = _dialogueShown && _dialogueOperation is not null && _dialogueKind == DialogueOperation.Record;
        _dialogueScenario.Enabled = idle;
        _dialogueStart.Enabled = idle && _dialogueScenario.SelectedItem is DialogueScenario;
        _dialogueListen.Enabled = _dialogueSlow.Enabled = _dialogueStopReference.Enabled = turn;
        _dialogueShowMeaning.Enabled = turn && _dialogueMeaning.Text.Length == 0;
        _dialogueMic.Enabled = _dialogueRefresh.Enabled = idle;
        UpdateRecordingToggle(_dialogueRecord, recording, _dialogueStopping, reply && _dialogueMic.SelectedItem is Microphone);
        _dialogueCancel.Visible = _dialogueShown && _dialogueOperation is not null && !recording;
        _dialogueCancel.Enabled = _dialogueCancel.Visible && !_dialogueStopping;
        _dialogueReplay.Enabled = turn && _dialogueRecording is not null;
        _dialogueRecognize.Enabled = reply && _dialogueRecording is not null && _dialogueRecognizable;
        _dialogueTranscripts.Enabled = reply && _dialogueTranscripts.Items.Count > 0;
        _dialogueUseTranscript.Enabled = reply && _dialogueTranscripts.SelectedItem is TranscriptChoice;
        _dialogueReply.Enabled = reply;
        _dialogueCheck.Enabled = reply && !string.IsNullOrWhiteSpace(_dialogueReply.Text);
        _dialogueReveal.Enabled = reply;
        _dialogueListenReply.Enabled = _dialogueNext.Enabled = turn && _dialogueSession is { Resolved: true };
        _dialogueNext.Text = _dialogueSession is { } session && session.Index == session.Scenario.Turns.Count - 1 ? "Finish conversation" : "Next turn";
    }

    private void StopDialogueOperation()
    {
        if (_dialogueOperation is null || _dialogueStopping) return;
        var operation = _dialogueOperation;
        _dialogueStopping = true;
        if (_dialogueShown) _dialogueStatus.Text = _dialogueKind == DialogueOperation.Record ? "Finishing recording…" : "Stopping…";
        RefreshDialogueButtons();
        operation.Cancel();
    }

    private Task ToggleDialogueRecording()
    {
        if (!_dialogueRecord.Enabled) return Task.CompletedTask;
        if (_dialogueOperation is not null && _dialogueKind == DialogueOperation.Record)
        {
            StopDialogueOperation();
            return Task.CompletedTask;
        }
        if (!DialogueIdle || _dialogueMic.SelectedItem is not Microphone mic) return Task.CompletedTask;
        ClearDialogueAudio();
        return RunDialogueOperation(DialogueOperation.Record, "Recording… press Stop or Ctrl+R when finished (20-second limit).",
            stop => _pronAudio.RecordAsync(mic.Number, stop), (clip, _) =>
            {
                _dialogueRecording = clip;
                _dialogueStatus.Text = $"Recorded {clip.Duration.TotalSeconds:0.0}s. Replay or transcribe your reply.";
            });
    }

    private Task ReplayDialogue()
    {
        if (_dialogueRecording is not { } clip) return Task.CompletedTask;
        return RunDialogueOperation(DialogueOperation.Replay, "Playing your recording…", async stop =>
        {
            await _pronAudio.PlayAsync(clip, stop).ConfigureAwait(false);
            return true;
        }, (_, _) => _dialogueStatus.Text = "Playback finished.");
    }

    private Task TranscribeDialogue()
    {
        if (_dialogueRecording is not { } clip || !DialogueIdle || !_dialogueRecognizable) return Task.CompletedTask;
        var settings = _progress.Recognition.Validated();
        var culture = _course.SpeechCulture;
        _dialogueTranscripts.Items.Clear();
        return RunDialogueOperation(DialogueOperation.Transcribe, "Transcribing your recorded reply locally…", async stop =>
        {
            var jobs = new List<Task<RecognitionRun>>();
            if (settings.Engine != RecognitionEngine.Whisper)
                jobs.Add(CheckEngineAsync("Windows Speech", () => _pronRecognition.TranscribeAsync(clip, culture, stop), stop));
            if (settings.Engine != RecognitionEngine.Windows)
                jobs.Add(CheckEngineAsync($"Whisper {WhisperModels.Get(settings.Model).Name}", () => _whisperRecognition.TranscribeAsync(clip, culture, settings, stop), stop));
            return await Task.WhenAll(jobs).ConfigureAwait(false);
        }, (runs, stop) =>
        {
            if (stop.IsCancellationRequested) return;
            foreach (var run in runs)
                if (!string.IsNullOrWhiteSpace(run.Transcript?.Text))
                    _dialogueTranscripts.Items.Add(new TranscriptChoice(run.Engine, run.Transcript!.Text));
            if (_dialogueTranscripts.Items.Count > 0) _dialogueTranscripts.SelectedIndex = 0;
            _dialogueFeedback.Text = string.Join("\r\n\r\n", runs.Select(run =>
                $"{run.Engine} · {run.Elapsed.TotalSeconds:0.0}s\r\n" +
                (run.Error ?? (run.Transcript?.Detail is { Length: > 0 } detail ? detail + "\r\n" : "") +
                    (string.IsNullOrWhiteSpace(run.Transcript?.Text) ? "(no words recognized)" : run.Transcript!.Text))));
            _dialogueStatus.Text = _dialogueTranscripts.Items.Count > 0
                ? "Choose a transcript, select Use transcript, then check or correct the reply. Nothing is graded automatically."
                : "No transcript available. Replay, record again or type your reply.";
        });
    }

    private async Task RunDialogueOperation<T>(DialogueOperation kind, string status,
        Func<CancellationToken, Task<T>> work, Action<T, CancellationToken> apply)
    {
        if (!DialogueIdle) return;
        StopSpeech();
        int version = _dialogueVersion;
        using var cancellation = new CancellationTokenSource();
        _dialogueOperation = cancellation;
        _dialogueKind = kind;
        _dialogueStopping = false;
        _dialogueStatus.Text = status;
        RefreshDialogueButtons();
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
                if (_dialogueShown && version == _dialogueVersion && !IsDisposed && !Disposing)
                {
                    if (cancelled || (kind != DialogueOperation.Record && cancellation.IsCancellationRequested))
                        _dialogueStatus.Text = "Operation cancelled.";
                    else if (failure is not null) _dialogueStatus.Text = $"{kind} unavailable: {failure.Message}";
                    else apply(result!, cancellation.Token);
                }
            }
            catch (Exception ex) { _dialogueStatus.Text = $"{kind} unavailable: {ex.Message}"; }
            finally
            {
                _dialogueOperation = null;
                _dialogueStopping = false;
                RefreshSpeechWorkspaces();
            }
        }).ConfigureAwait(false);
    }

    // One operation across all microphone workspaces. Recover device selectors
    // when a cancelled operation finishes after navigation.
    private void RefreshSpeechWorkspaces()
    {
        RefreshPronunciationButtons();
        RefreshSoundLabButtons();
        RefreshDialogueButtons();
        if (!SpeechOperationActive)
        {
            if (_labShown && _labMic.Items.Count == 0) RefreshLabMics();
            if (_pronShown && _pronMic.Items.Count == 0) RefreshPronunciationDevices();
            if (_dialogueShown)
            {
                if (_dialogueMic.Items.Count == 0) RefreshDialogueMics();
                RefreshDialogueRecognizer();
            }
        }
    }
}
