using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed partial class MainForm
{
    private enum PracticeScope { Lesson, DuePhrases, Vocabulary, DueVocabulary, Assessment }

    private readonly TabPage _practiceTab = new("Practice") { BackColor = Canvas };
    private readonly Label _practiceContext = LabelOf("", 15, Ink, true);
    private readonly Label _reviewSummary = LabelOf("", 11, Muted);
    private readonly ComboBox _practiceScope = new() { Name = "PracticeScope", DropDownStyle = ComboBoxStyle.DropDownList, Width = 195 };
    private readonly ComboBox _practiceKind = new() { Name = "PracticeKind", DropDownStyle = ComboBoxStyle.DropDownList, Width = 225 };
    private readonly Label _mixedAssessmentLabel = LabelOf("Mixed written assessment · 80% pass mark", 10, Muted);
    private readonly Button _startPractice = ButtonOf("Start session", true);
    private readonly Label _practiceCounter = LabelOf("", 11, Accent, true);
    private readonly Label _practicePrompt = LabelOf("", 22, Ink, true);
    private readonly ListBox _practiceChoices = new() { Name = "PracticeChoices", Dock = DockStyle.Fill, IntegralHeight = false, Font = new Font("Segoe UI", 15) };
    private readonly TextBox _writtenAnswer = new() { Name = "WrittenAnswer", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 17), PlaceholderText = "Type your translation…" };
    private readonly Panel _answerSurface = new() { Dock = DockStyle.Fill, BackColor = Paper };
    private readonly Label _writingHint = LabelOf("", 11, Muted);
    private readonly Label _flashcardHint = LabelOf("Recall the other side, then select Show answer.", 14, Muted);
    private TableLayoutPanel _writingPanel = null!;
    private FlowLayoutPanel _accentBar = null!;
    private readonly Label _practiceFeedback = LabelOf("", 12, Ink);
    private readonly Button _practiceListen = ButtonOf("▶ Listen", true);
    private readonly Button _practiceSlow = ButtonOf("▶ Slow");
    private readonly Button _practiceStop = ButtonOf("Stop");
    private readonly Button _practiceSubmit = ButtonOf("Check answer", true);
    private readonly Button _practiceReveal = ButtonOf("Show answer");
    private readonly Button _practiceSkip = ButtonOf("Skip");
    private readonly Button _practiceNext = ButtonOf("Next question", true);
    private readonly Button _flashcardKnew = ButtonOf("Knew it", true);
    private readonly Button _flashcardAgain = ButtonOf("Again");
    private readonly List<ReviewItem> _practiceQueue = [];
    private IReadOnlyList<AssessmentQuestion> _assessmentPlan = [];
    private PracticeQuestion? _question;
    private PracticeKind _sessionKind;
    private PracticeScope _sessionScope;
    private int _questionIndex, _sessionCorrect, _sessionMissed, _sessionSkipped;
    private bool _questionResolved, _flashcardRevealed;
    private bool IsAssessment => _sessionScope == PracticeScope.Assessment;
    private PracticeScope SelectedScope => (_practiceScope.SelectedItem as Choice<PracticeScope>)?.Value ?? PracticeScope.Lesson;

    private sealed record Choice<T>(string Label, T Value) { public override string ToString() => Label; }

    private void BuildPractice()
    {
        _practiceScope.Items.AddRange(new object[] {
            new Choice<PracticeScope>("Selected lesson", PracticeScope.Lesson),
            new Choice<PracticeScope>("Due review", PracticeScope.DuePhrases),
            new Choice<PracticeScope>("Lesson vocabulary", PracticeScope.Vocabulary),
            new Choice<PracticeScope>("Due vocabulary", PracticeScope.DueVocabulary),
            new Choice<PracticeScope>("Lesson assessment", PracticeScope.Assessment) });
        _practiceScope.SelectedIndex = 0;
        _practiceKind.Items.AddRange(new object[] {
            new Choice<PracticeKind>("Listening", PracticeKind.Listening),
            new Choice<PracticeKind>("Read → English", PracticeKind.Reading),
            new Choice<PracticeKind>("English → phrase", PracticeKind.MeaningToPhrase),
            new Choice<PracticeKind>("Write English translation", PracticeKind.WriteEnglish),
            new Choice<PracticeKind>("Write target translation", PracticeKind.WriteTarget),
            new Choice<PracticeKind>("Flashcard → English", PracticeKind.FlashcardToEnglish),
            new Choice<PracticeKind>("Flashcard → target language", PracticeKind.FlashcardToTarget) });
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
            _practiceKind, _mixedAssessmentLabel, _startPractice), 0, 2);

        var card = Grid(1, 5, Paper);
        card.Padding = new Padding(22, 12, 22, 12);
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 75));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
        _practicePrompt.Name = "PracticePrompt";
        _practicePrompt.TextAlign = ContentAlignment.MiddleCenter;
        _practiceFeedback.Name = "PracticeFeedback";
        _practiceFeedback.TextAlign = ContentAlignment.MiddleLeft;
        _practiceChoices.Margin = new Padding(0, 8, 0, 8);
        _practiceChoices.ItemHeight = 33;
        card.Controls.Add(_practiceCounter, 0, 0);
        card.Controls.Add(_practicePrompt, 0, 1);
        card.Controls.Add(Flow(_practiceListen, _practiceSlow, _practiceStop), 0, 2);

        _writingPanel = Grid(1, 3, Paper);
        _writingPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        _writingPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        _writingPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _writingPanel.Controls.Add(_writingHint, 0, 0);
        _writingPanel.Controls.Add(_writtenAnswer, 0, 1);
        _accentBar = Flow("à â æ ç é è ê ë î ï ô œ ù û ü ÿ".Split(' ')
            .Select(letter => (Control)ButtonOf(letter, false, (_, _) => InsertAccent(letter))).ToArray());
        _accentBar.WrapContents = true;
        _writingPanel.Controls.Add(_accentBar, 0, 2);
        _flashcardHint.TextAlign = ContentAlignment.MiddleCenter;
        _answerSurface.Controls.Add(_practiceChoices);
        _answerSurface.Controls.Add(_writingPanel);
        _answerSurface.Controls.Add(_flashcardHint);
        card.Controls.Add(_answerSurface, 0, 3);
        card.Controls.Add(_practiceFeedback, 0, 4);

        root.Controls.Add(card, 0, 3);
        var navigation = Flow(_practiceSubmit, _practiceReveal, _flashcardKnew, _flashcardAgain, _practiceSkip, _practiceNext);
        navigation.WrapContents = true;
        root.Controls.Add(navigation, 0, 4);
        _practiceTab.Controls.Add(root);

        _startPractice.Name = "StartPractice";
        _practiceSubmit.Name = "PracticeSubmit";
        _practiceReveal.Name = "PracticeReveal";
        _practiceNext.Name = "PracticeNext";
        _practiceSkip.Name = "PracticeSkip";
        _flashcardKnew.Name = "FlashcardKnew";
        _flashcardAgain.Name = "FlashcardAgain";
        _practiceScope.SelectedIndexChanged += (_, _) => ResetPracticeSession();
        _practiceKind.SelectedIndexChanged += (_, _) => ResetPracticeSession();
        _startPractice.Click += (_, _) => StartPracticeSession();
        _practiceChoices.SelectedIndexChanged += (_, _) => RefreshPracticeButtons();
        _writtenAnswer.TextChanged += (_, _) => RefreshPracticeButtons();
        _writtenAnswer.KeyDown += (_, e) =>
        {
            // Ctrl+Enter avoids interfering with IME composition/selection.
            if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SubmitPracticeChoice(); }
        };
        _practiceChoices.DoubleClick += (_, _) => SubmitPracticeChoice();
        _practiceSubmit.Click += (_, _) => SubmitPracticeChoice();
        _practiceReveal.Click += (_, _) => RevealPractice();
        _flashcardKnew.Click += (_, _) => RateFlashcard(true);
        _flashcardAgain.Click += (_, _) => RateFlashcard(false);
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
        var vocabulary = ReviewScheduler.Eligible(_course, CourseProgress, vocabulary: true);
        var due = eligible.Count(i => i.DueUtc <= now);
        var vocabularyDue = vocabulary.Count(i => i.DueUtc <= now);
        var next = eligible.Concat(vocabulary).Where(i => i.DueUtc > now).OrderBy(i => i.DueUtc).FirstOrDefault();
        var future = next is null ? "" : $"  ·  Next: {next.DueUtc.LocalDateTime:g}";
        var assessment = CourseProgress.Assessments.GetValueOrDefault(_lesson.Id);
        var assessmentText = assessment is null ? "Assessment not yet taken" :
            $"Best assessment: {assessment.BestCorrect}/{assessment.BestTotal}{(assessment.Passed ? " · passed" : "")}";
        _practiceContext.Text = $"{_course.Name}  /  {_lesson.Title}";
        _reviewSummary.Text = $"{due} phrases due · {vocabularyDue} vocabulary due{future}\n{assessmentText}";
    }

    private void ResetPracticeSession()
    {
        StopSpeech();
        _practiceQueue.Clear();
        _assessmentPlan = [];
        _question = null;
        _sessionScope = SelectedScope;
        _questionIndex = _sessionCorrect = _sessionMissed = _sessionSkipped = 0;
        _questionResolved = _flashcardRevealed = false;
        _practiceChoices.Items.Clear();
        _writtenAnswer.Clear();
        _practicePrompt.Text = "Choose an exercise and start a session.";
        _practiceCounter.Text = "";
        _practiceFeedback.Text = IsAssessment
            ? "One question per phrase in this lesson. Reading, choices and written translations. No reveal; skipped answers count as missed. Pass at 80%."
            : "Practise phrases or vocabulary in the selected lesson, or review previously scheduled items. Flashcards are self-rated.";
        _startPractice.Text = "Start session";
        _practiceKind.Visible = !IsAssessment;
        _mixedAssessmentLabel.Visible = IsAssessment;
        UpdatePracticeSummary();
        RefreshPracticeButtons();
    }

    private void StartPracticeSession()
    {
        if (_course is null || _lesson is null) return;
        ResetPracticeSession();
        _sessionKind = ((Choice<PracticeKind>)_practiceKind.SelectedItem!).Value;
        var now = DateTimeOffset.UtcNow;
        if (IsAssessment)
        {
            _assessmentPlan = LessonAssessment.Build(_lesson);
            _practiceQueue.AddRange(_assessmentPlan.Select(q => q.Item));
        }
        else if (_sessionScope is PracticeScope.DuePhrases or PracticeScope.DueVocabulary)
            _practiceQueue.AddRange(ReviewScheduler.Due(_course, CourseProgress, now, _sessionScope == PracticeScope.DueVocabulary));
        else
        {
            var vocabulary = _sessionScope == PracticeScope.Vocabulary;
            var items = vocabulary ? _lesson.Vocabulary ?? [] : _lesson.Phrases;
            _practiceQueue.AddRange(items.OrderBy(_ => Random.Shared.Next()).Select(p => new ReviewItem(_lesson, p, now, vocabulary)));
        }
        if (_practiceQueue.Count == 0)
        {
            var dueOnly = _sessionScope is PracticeScope.DuePhrases or PracticeScope.DueVocabulary;
            _practicePrompt.Text = dueOnly ? "You're up to date!" : "No items available";
            _practiceFeedback.Text = dueOnly ? "No items in this deck are due right now. Choose the lesson for extra practice."
                : "This lesson has no items in this deck.";
            RefreshPracticeButtons();
            return;
        }
        _startPractice.Text = "Restart session";
        DisplayPracticeQuestion();
    }

    private void DisplayPracticeQuestion()
    {
        StopSpeech();
        _questionResolved = _flashcardRevealed = false;
        _question = null;
        _practiceChoices.Items.Clear();
        _writtenAnswer.Clear();
        if (_questionIndex >= _practiceQueue.Count)
        {
            CompletePracticeSession();
            return;
        }

        try
        {
            var kind = IsAssessment ? _assessmentPlan[_questionIndex].Kind : _sessionKind;
            _question = PracticeQuestions.Create(_course, _practiceQueue[_questionIndex], kind);
            _practicePrompt.Text = _question.Prompt;
            _practiceCounter.Text = $"QUESTION {_questionIndex + 1} OF {_practiceQueue.Count}  ·  {_question.Item.Lesson.Title}";
            _practiceChoices.Items.AddRange(_question.Choices);
            _writingHint.Text = kind == PracticeKind.WriteTarget
                ? (_course.TargetLanguage == "zh-CN" ? "Type the Simplified Chinese characters using a Chinese input method. Ctrl+Enter checks." : "Type the target phrase; accents matter. Ctrl+Enter checks.")
                : "Type an English translation. Ctrl+Enter checks.";
            _practiceFeedback.Text = kind switch
            {
                PracticeKind.Listening => "Play the audio as often as needed, then choose the meaning.",
                PracticeKind.WriteEnglish or PracticeKind.WriteTarget => "Type your answer. The checker accepts the course's expected translations and listed alternatives.",
                PracticeKind.FlashcardToEnglish or PracticeKind.FlashcardToTarget => "Recall the answer before turning the card over.",
                _ => "Choose the best answer from the options."
            };
        }
        catch (InvalidOperationException ex)
        {
            _practiceQueue.Clear();
            _practicePrompt.Text = "Cannot create a question";
            _practiceFeedback.Text = ex.Message;
            _startPractice.Text = "Start session";
        }
        RefreshPracticeButtons();
        if (_question?.IsWritten == true && _tabs.SelectedTab == _practiceTab) _writtenAnswer.Focus();
    }

    private void CompletePracticeSession()
    {
        _practicePrompt.Text = "Session complete";
        _practiceCounter.Text = $"{_sessionCorrect} correct  ·  {_sessionMissed} missed  ·  {_sessionSkipped} skipped";
        if (IsAssessment && _practiceQueue.Count > 0)
        {
            var history = LessonAssessment.Record(CourseProgress, _lesson.Id, _sessionCorrect, _practiceQueue.Count, DateTimeOffset.UtcNow);
            var saved = SaveProgress();
            var percent = (int)Math.Round(100.0 * _sessionCorrect / _practiceQueue.Count);
            var passed = (long)_sessionCorrect * 100 >= (long)_practiceQueue.Count * LessonAssessment.PassPercent;
            _practicePrompt.Text = passed ? "Assessment passed!" : "Assessment complete";
            _practiceFeedback.Text = $"Score: {_sessionCorrect}/{_practiceQueue.Count} ({percent}%) · Best: {history.BestCorrect}/{history.BestTotal}. " +
                $"{(passed ? "You reached the 80% pass mark." : "Review the lesson and try again.")}{(saved ? "" : " Score not saved.")}";
            RefreshLessonList(_lessonList.SelectedIndex);
            UpdateLessonGuide();
        }
        else _practiceFeedback.Text = "Missed or revealed answers return in 10 minutes. Correct due answers move to progressively longer review intervals.";
        _startPractice.Text = "Start session";
        RefreshPracticeButtons();
        UpdatePracticeSummary();
    }

    private void RefreshPracticeButtons()
    {
        var active = _question is not null;
        var written = active && _question!.IsWritten;
        var flashcard = active && _question!.IsFlashcard;
        var answerable = active && !_questionResolved;
        _practiceChoices.Visible = active && !written && !flashcard;
        _practiceChoices.Enabled = answerable;
        _writingPanel.Visible = written;
        _writtenAnswer.Enabled = written && answerable;
        _accentBar.Visible = written && _question!.Kind == PracticeKind.WriteTarget && _course.TargetLanguage == "fr";
        _accentBar.Enabled = answerable;
        _flashcardHint.Visible = flashcard;
        _flashcardHint.Text = _questionResolved ? "Answer rated. Select Next question." :
            _flashcardRevealed ? "Compare with the answer, then rate your recall." : "Recall the other side, then select Show answer.";
        _practiceSubmit.Visible = active && !flashcard;
        _practiceSubmit.Enabled = answerable && !flashcard &&
            (written ? !string.IsNullOrWhiteSpace(_writtenAnswer.Text) : _practiceChoices.SelectedIndex >= 0);
        _practiceReveal.Enabled = answerable && !IsAssessment && !_flashcardRevealed;
        _practiceReveal.Visible = !IsAssessment;
        _flashcardKnew.Visible = _flashcardAgain.Visible = flashcard;
        _flashcardKnew.Enabled = _flashcardAgain.Enabled = answerable && _flashcardRevealed;
        _practiceSkip.Enabled = answerable;
        _practiceNext.Enabled = active && _questionResolved;
        _practiceNext.Text = active && _questionIndex == _practiceQueue.Count - 1
            ? IsAssessment ? "Finish assessment" : "Finish session"
            : "Next question";
        _practiceListen.Enabled = _practiceSlow.Enabled = _practiceStop.Enabled =
            active && (_question!.Kind is PracticeKind.Listening or PracticeKind.FlashcardToEnglish ||
                _questionResolved || _flashcardRevealed);
    }

    private void InsertAccent(string letter)
    {
        if (!_writtenAnswer.Enabled) return;
        _writtenAnswer.SelectedText = letter;
        _writtenAnswer.Focus();
    }

    private void SubmitPracticeChoice()
    {
        if (_question is null || _questionResolved || _question.IsFlashcard) return;
        if (_question.IsWritten)
        {
            if (string.IsNullOrWhiteSpace(_writtenAnswer.Text)) return;
            ResolvePractice(_question.IsCorrect(_writtenAnswer.Text), false);
        }
        else if (_practiceChoices.SelectedIndex >= 0)
            ResolvePractice(_question.IsCorrect(_practiceChoices.SelectedIndex), false);
    }

    private void RevealPractice()
    {
        if (_question is null || _questionResolved || IsAssessment) return;
        if (_question.IsFlashcard)
        {
            _flashcardRevealed = true;
            ShowPracticeAnswer();
            _practiceFeedback.Text = _question.Item.Phrase.Note + "\nRate whether you recalled the answer before revealing it.";
            RefreshPracticeButtons();
        }
        else ResolvePractice(false, true);
    }

    private void RateFlashcard(bool known)
    {
        if (_question is null || !_question.IsFlashcard || !_flashcardRevealed || _questionResolved) return;
        ResolvePractice(known, false);
    }

    private void ShowPracticeAnswer()
    {
        var item = _question!.Item;
        _practicePrompt.Text = $"{item.Phrase.Text}  —  {item.Phrase.Meaning}";
    }

    private void ResolvePractice(bool correct, bool revealed)
    {
        if (_question is null || _questionResolved) return;
        _questionResolved = true;
        if (correct) _sessionCorrect++; else _sessionMissed++;
        var item = _question.Item;
        var result = revealed ? "Answer revealed" : _question.IsFlashcard ? (correct ? "Self-rated: knew it" : "Self-rated: again")
            : correct ? "Correct!" : _question.IsWritten ? "Not among the expected answers." : "Not quite.";
        ShowPracticeAnswer();
        var detail = $"{result}  ·  {item.Phrase.Note}";
        if (!IsAssessment)
        {
            var entry = ReviewScheduler.Record(CourseProgress, item.Lesson.Id, item.Phrase.Id, correct, DateTimeOffset.UtcNow, item.IsVocabulary);
            var saved = SaveProgress();
            detail += $"\nReview again: {entry.DueUtc.LocalDateTime:g}{(saved ? "" : " (not saved)")}.";
        }
        else detail += "\nAssessment result counts toward this session only.";
        _practiceFeedback.Text = detail;
        if (_question.CorrectIndex >= 0) _practiceChoices.SelectedIndex = _question.CorrectIndex;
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

    private void LaunchGuidePractice(bool assessment)
    {
        _practiceScope.SelectedIndex = assessment ? 4 : 2;
        if (!assessment) _practiceKind.SelectedIndex = 5;
        _tabs.SelectedTab = _practiceTab;
        StartPracticeSession();
    }
}
