using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed partial class MainForm
{
    private readonly TabPage _practiceTab = new("Practice") { BackColor = Canvas };
    private readonly Label _practiceContext = LabelOf("", 15, Ink, true);
    private readonly Label _reviewSummary = LabelOf("", 11, Muted);
    private readonly ComboBox _practiceScope = new() { Name = "PracticeScope", DropDownStyle = ComboBoxStyle.DropDownList, Width = 185 };
    private readonly ComboBox _practiceKind = new() { Name = "PracticeKind", DropDownStyle = ComboBoxStyle.DropDownList, Width = 185 };
    private readonly Button _startPractice = ButtonOf("Start session", true);
    private readonly Label _practiceCounter = LabelOf("", 11, Accent, true);
    private readonly Label _practicePrompt = LabelOf("", 22, Ink, true);
    private readonly ListBox _practiceChoices = new() { Name = "PracticeChoices", Dock = DockStyle.Fill, IntegralHeight = false, Font = new Font("Segoe UI", 15) };
    private readonly Label _practiceFeedback = LabelOf("", 12, Ink);
    private readonly Button _practiceListen = ButtonOf("▶ Listen", true);
    private readonly Button _practiceSlow = ButtonOf("▶ Slow");
    private readonly Button _practiceStop = ButtonOf("Stop");
    private readonly Button _practiceSubmit = ButtonOf("Check answer", true);
    private readonly Button _practiceReveal = ButtonOf("Show answer");
    private readonly Button _practiceSkip = ButtonOf("Skip");
    private readonly Button _practiceNext = ButtonOf("Next question", true);
    private readonly List<ReviewItem> _practiceQueue = [];
    private PracticeQuestion? _question;
    private PracticeKind _sessionKind;
    private int _questionIndex, _sessionCorrect, _sessionMissed, _sessionSkipped;
    private bool _questionResolved;

    private sealed record Choice<T>(string Label, T Value) { public override string ToString() => Label; }

    private void BuildPractice()
    {
        _practiceScope.Items.AddRange(new object[] { new Choice<bool>("Selected lesson", false), new Choice<bool>("Due review", true) });
        _practiceScope.SelectedIndex = 0;
        _practiceKind.Items.AddRange(new object[] {
            new Choice<PracticeKind>("Listening", PracticeKind.Listening),
            new Choice<PracticeKind>("Read → English", PracticeKind.Reading),
            new Choice<PracticeKind>("English → phrase", PracticeKind.MeaningToPhrase) });
        _practiceKind.SelectedIndex = 0;

        var root = Grid(1, 5, Canvas);
        root.Padding = new Padding(22);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.Controls.Add(_practiceContext, 0, 0);
        root.Controls.Add(_reviewSummary, 0, 1);
        root.Controls.Add(Flow(LabelOf("Scope", 10, Muted), _practiceScope, LabelOf("Exercise", 10, Muted),
            _practiceKind, _startPractice), 0, 2);

        var card = Grid(1, 5, Paper);
        card.Padding = new Padding(22, 12, 22, 12);
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 75));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        _practicePrompt.Name = "PracticePrompt";
        _practicePrompt.TextAlign = ContentAlignment.MiddleCenter;
        _practiceFeedback.Name = "PracticeFeedback";
        _practiceFeedback.TextAlign = ContentAlignment.MiddleLeft;
        _practiceChoices.Margin = new Padding(0, 8, 0, 8);
        _practiceChoices.ItemHeight = 33;
        card.Controls.Add(_practiceCounter, 0, 0);
        card.Controls.Add(_practicePrompt, 0, 1);
        card.Controls.Add(Flow(_practiceListen, _practiceSlow, _practiceStop), 0, 2);
        card.Controls.Add(_practiceChoices, 0, 3);
        card.Controls.Add(_practiceFeedback, 0, 4);
        root.Controls.Add(card, 0, 3);
        root.Controls.Add(Flow(_practiceSubmit, _practiceReveal, _practiceSkip, _practiceNext), 0, 4);
        _practiceTab.Controls.Add(root);

        _startPractice.Name = "StartPractice";
        _practiceSubmit.Name = "PracticeSubmit";
        _practiceReveal.Name = "PracticeReveal";
        _practiceNext.Name = "PracticeNext";
        _practiceSkip.Name = "PracticeSkip";
        _practiceScope.SelectedIndexChanged += (_, _) => ResetPracticeSession();
        _practiceKind.SelectedIndexChanged += (_, _) => ResetPracticeSession();
        _startPractice.Click += (_, _) => StartPracticeSession();
        _practiceChoices.SelectedIndexChanged += (_, _) => RefreshPracticeButtons();
        _practiceChoices.DoubleClick += (_, _) => SubmitPracticeChoice();
        _practiceSubmit.Click += (_, _) => SubmitPracticeChoice();
        _practiceReveal.Click += (_, _) => ResolvePractice(false, true);
        _practiceNext.Click += (_, _) => NextPracticeQuestion();
        _practiceSkip.Click += (_, _) =>
        {
            if (_question is null || _questionResolved) return;
            _sessionSkipped++;
            NextPracticeQuestion();
        };
        _practiceListen.Click += (_, _) => PracticePlayback(false);
        _practiceSlow.Click += (_, _) => PracticePlayback(true);
        _practiceStop.Click += (_, _) => StopSpeech();
    }

    private void UpdatePracticeSummary()
    {
        if (_course is null || _lesson is null) return;
        var now = DateTimeOffset.UtcNow;
        var eligible = ReviewScheduler.Eligible(_course, CourseProgress);
        var due = eligible.Count(i => i.DueUtc <= now);
        var next = eligible.FirstOrDefault(i => i.DueUtc > now);
        var future = next is null ? "" : $"  ·  Next scheduled: {next.DueUtc.LocalDateTime:g}";
        _practiceContext.Text = $"{_course.Name}  /  {_lesson.Title}";
        _reviewSummary.Text = $"{due} due for review · {eligible.Count} tracked phrases{future}";
        // The due count is calculated on demand, not stored as a separate number.
    }

    private void ResetPracticeSession()
    {
        StopSpeech();
        _practiceQueue.Clear();
        _question = null;
        _questionIndex = _sessionCorrect = _sessionMissed = _sessionSkipped = 0;
        _questionResolved = false;
        _practiceChoices.Items.Clear();
        _practicePrompt.Text = "Choose an exercise and start a session.";
        _practiceCounter.Text = "";
        _practiceFeedback.Text = "Selected lesson practices its phrases. Due review revisits learned phrases and previous attempts when they are scheduled.";
        _startPractice.Text = "Start session";
        UpdatePracticeSummary();
        RefreshPracticeButtons();
    }

    private void StartPracticeSession()
    {
        if (_course is null || _lesson is null) return;
        ResetPracticeSession();
        var dueOnly = ((Choice<bool>)_practiceScope.SelectedItem!).Value;
        _sessionKind = ((Choice<PracticeKind>)_practiceKind.SelectedItem!).Value;
        var now = DateTimeOffset.UtcNow;
        if (dueOnly)
            _practiceQueue.AddRange(ReviewScheduler.Due(_course, CourseProgress, now));
        else
            _practiceQueue.AddRange(_lesson.Phrases.OrderBy(_ => Random.Shared.Next())
                .Select(p => new ReviewItem(_lesson, p, now)));
        if (_practiceQueue.Count == 0)
        {
            _practicePrompt.Text = "You're up to date!";
            _practiceFeedback.Text = "No phrases are due right now. Choose Selected lesson for extra practice.";
            RefreshPracticeButtons();
            return;
        }
        _startPractice.Text = "Restart session";
        DisplayPracticeQuestion();
    }

    private void DisplayPracticeQuestion()
    {
        StopSpeech();
        _questionResolved = false;
        _practiceChoices.Items.Clear();
        if (_questionIndex >= _practiceQueue.Count)
        {
            _question = null;
            _practicePrompt.Text = "Session complete";
            _practiceCounter.Text = $"{_sessionCorrect} correct  ·  {_sessionMissed} missed  ·  {_sessionSkipped} skipped";
            _practiceFeedback.Text = "Incorrect or revealed answers return in 10 minutes. Correct due answers move to progressively longer review intervals.";
            _startPractice.Text = "Start session";
            RefreshPracticeButtons();
            UpdatePracticeSummary();
            return;
        }

        try
        {
            _question = PracticeQuestions.Create(_course, _practiceQueue[_questionIndex], _sessionKind);
            _practicePrompt.Text = _question.Prompt;
            _practiceCounter.Text = $"QUESTION {_questionIndex + 1} OF {_practiceQueue.Count}  ·  {_question.Item.Lesson.Title}";
            _practiceChoices.Items.AddRange(_question.Choices);
            _practiceFeedback.Text = _sessionKind == PracticeKind.Listening
                ? "Play the audio as often as needed, then choose the meaning."
                : "Choose the best answer from the options.";
        }
        catch (InvalidOperationException ex)
        {
            _question = null;
            _practiceQueue.Clear();
            _practicePrompt.Text = "Cannot create a question";
            _practiceFeedback.Text = ex.Message;
            _startPractice.Text = "Start session";
        }
        RefreshPracticeButtons();
    }

    private void RefreshPracticeButtons()
    {
        var active = _question is not null;
        var answerable = active && !_questionResolved;
        _practiceChoices.Enabled = answerable;
        _practiceSubmit.Enabled = answerable && _practiceChoices.SelectedIndex >= 0;
        _practiceReveal.Enabled = _practiceSkip.Enabled = answerable;
        _practiceNext.Enabled = active && _questionResolved;
        _practiceListen.Enabled = _practiceSlow.Enabled = _practiceStop.Enabled =
            active && (_question!.Kind == PracticeKind.Listening || _questionResolved);
        // A change of exercise/scope discards only the active session; recorded answers remain saved.
    }

    private void SubmitPracticeChoice()
    {
        if (_question is null || _questionResolved || _practiceChoices.SelectedIndex < 0) return;
        ResolvePractice(_question.IsCorrect(_practiceChoices.SelectedIndex), false);
    }

    private void ResolvePractice(bool correct, bool revealed)
    {
        if (_question is null || _questionResolved) return;
        _questionResolved = true;
        if (correct) _sessionCorrect++; else _sessionMissed++;
        var item = _question.Item;
        var entry = ReviewScheduler.Record(CourseProgress, item.Lesson.Id, item.Phrase.Id, correct, DateTimeOffset.UtcNow);
        var saved = SaveProgress();
        _practicePrompt.Text = $"{item.Phrase.Text}  —  {item.Phrase.Meaning}";
        _practiceFeedback.Text = $"{(revealed ? "Answer revealed" : correct ? "Correct!" : "Not quite.")}  ·  {item.Phrase.Note}\n" +
            $"Review again: {entry.DueUtc.LocalDateTime:g}{(saved ? "" : " (not saved)")}.";
        _practiceChoices.SelectedIndex = _question.CorrectIndex;
        RefreshPracticeButtons();
        UpdatePracticeSummary();
    }

    private void NextPracticeQuestion()
    {
        if (_question is null) return;
        _questionIndex++;
        DisplayPracticeQuestion();
    }

    private void PracticePlayback(bool slow)
    {
        if (_question is null || !_practiceListen.Enabled) return;
        PlaySpeech(_question.Item.Phrase.Text, _course.SpeechCulture, slow);
    }
}
