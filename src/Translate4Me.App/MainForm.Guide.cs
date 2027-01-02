using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed partial class MainForm
{
    private readonly TabPage _guideTab = new("Lesson guide") { BackColor = Canvas };
    private readonly Label _guideHeading = LabelOf("", 17, Ink, true);
    private readonly Label _guideStatus = LabelOf("", 11, Muted);
    private readonly RichTextBox _grammarText = new() { Name = "GrammarText", Dock = DockStyle.Fill, ReadOnly = true,
        BorderStyle = BorderStyle.None, BackColor = Paper, ForeColor = Ink, Font = new Font("Segoe UI", 12), DetectUrls = false };
    private readonly ListBox _vocabularyList = new() { Name = "VocabularyList", Dock = DockStyle.Fill, IntegralHeight = false, Font = new Font("Segoe UI", 14) };
    private readonly Label _vocabularyWord = LabelOf("", 20, Ink, true);
    private readonly Label _vocabularyMeaning = LabelOf("", 14, Muted);
    private readonly Label _vocabularyNote = LabelOf("", 12, Ink);
    private readonly Button _vocabularyListen = ButtonOf("▶ Listen", true);
    private readonly Button _vocabularySlow = ButtonOf("▶ Slow");
    private readonly Button _vocabularyCards = ButtonOf("Start vocabulary flashcards", true);
    private readonly Button _assessmentButton = ButtonOf("Start lesson assessment");

    private void BuildGuide()
    {
        var root = Grid(1, 3, Canvas);
        root.Padding = new Padding(22);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _guideHeading.Name = "GuideHeading";
        _guideStatus.Name = "GuideStatus";
        root.Controls.Add(_guideHeading, 0, 0);
        root.Controls.Add(_guideStatus, 0, 1);

        var content = Grid(2, 1, Canvas);
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 59));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 41));
        var grammar = Grid(1, 3, Paper);
        grammar.Margin = new Padding(0, 0, 12, 0);
        grammar.Padding = new Padding(18);
        grammar.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        grammar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grammar.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        grammar.Controls.Add(LabelOf("Grammar and examples", 15, Ink, true), 0, 0);
        grammar.Controls.Add(_grammarText, 0, 1);
        _assessmentButton.Name = "GuideAssessment";
        grammar.Controls.Add(Flow(_assessmentButton), 0, 2);
        content.Controls.Add(grammar, 0, 0);

        var vocabulary = Grid(1, 6, Paper);
        vocabulary.Padding = new Padding(18);
        vocabulary.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        vocabulary.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        vocabulary.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        vocabulary.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        vocabulary.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        vocabulary.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        vocabulary.Controls.Add(LabelOf("Key vocabulary", 15, Ink, true), 0, 0);
        vocabulary.Controls.Add(_vocabularyList, 0, 1);
        vocabulary.Controls.Add(_vocabularyWord, 0, 2);
        vocabulary.Controls.Add(_vocabularyMeaning, 0, 3);
        vocabulary.Controls.Add(_vocabularyNote, 0, 4);
        _vocabularyCards.Name = "GuideFlashcards";
        var buttons = Flow(_vocabularyListen, _vocabularySlow, ButtonOf("Stop", false, (_, _) => StopSpeech()), _vocabularyCards);
        buttons.WrapContents = true;
        vocabulary.Controls.Add(buttons, 0, 5);
        content.Controls.Add(vocabulary, 1, 0);
        root.Controls.Add(content, 0, 2);
        _guideTab.Controls.Add(root);

        _vocabularyList.SelectedIndexChanged += (_, _) => DisplayVocabulary();
        _vocabularyListen.Click += (_, _) => PlayVocabulary(false);
        _vocabularySlow.Click += (_, _) => PlayVocabulary(true);
        _vocabularyCards.Click += (_, _) => LaunchGuidePractice(false);
        _assessmentButton.Click += (_, _) => LaunchGuidePractice(true);
    }

    private void UpdateLessonGuide()
    {
        if (_course is null || _lesson is null) return;
        _guideHeading.Text = $"{_course.Name} · {_lesson.Title}";
        var assessment = CourseProgress.Assessments.GetValueOrDefault(_lesson.Id);
        _guideStatus.Text = assessment is null ? "Read the grammar, learn the vocabulary, then try the assessment (80% pass mark)." :
            $"Assessment: last {assessment.LastCorrect}/{assessment.LastTotal}, best {assessment.BestCorrect}/{assessment.BestTotal} · {(assessment.Passed ? "Passed" : "Not yet passed")} · {assessment.Attempts} attempt(s).";

        _grammarText.Clear();
        AppendGuide(_lesson.Goal + "\n\n", bold: true);
        AppendGuide(_lesson.Explanation + "\n\n");
        foreach (var point in _lesson.Grammar ?? [])
        {
            AppendGuide(point.Title + "\n", bold: true);
            AppendGuide(point.Explanation + "\n");
            foreach (var example in point.Examples) AppendGuide($"•  {example.Text}\n   {example.Meaning}\n");
            AppendGuide("\n");
        }
        _grammarText.SelectionStart = 0;
        _grammarText.ScrollToCaret();
        _vocabularyList.Items.Clear();
        foreach (var word in _lesson.Vocabulary ?? []) _vocabularyList.Items.Add(new Choice<Phrase>(word.Text, word));
        if (_vocabularyList.Items.Count > 0) _vocabularyList.SelectedIndex = 0;
        else DisplayVocabulary();
        _vocabularyCards.Enabled = _vocabularyList.Items.Count > 0;
    }

    private void AppendGuide(string text, bool bold = false)
    {
        _grammarText.SelectionStart = _grammarText.TextLength;
        _grammarText.SelectionLength = 0;
        using var font = new Font(_grammarText.Font, bold ? FontStyle.Bold : FontStyle.Regular);
        _grammarText.SelectionFont = font;
        _grammarText.SelectionColor = bold ? Accent : Ink;
        _grammarText.AppendText(text);
    }

    private void DisplayVocabulary()
    {
        StopSpeech();
        var word = (_vocabularyList.SelectedItem as Choice<Phrase>)?.Value;
        _vocabularyWord.Text = word?.Text ?? "No vocabulary";
        _vocabularyMeaning.Text = word?.Meaning ?? "";
        _vocabularyNote.Text = word?.Note ?? "";
        _vocabularyListen.Enabled = _vocabularySlow.Enabled = word is not null;
    }

    private void PlayVocabulary(bool slow)
    {
        if (_vocabularyList.SelectedItem is Choice<Phrase> { Value: var word })
            PlaySpeech(word.Text, _course.SpeechCulture, slow);
    }
}
