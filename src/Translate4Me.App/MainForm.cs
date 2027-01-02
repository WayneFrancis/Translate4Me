using System.Diagnostics;
using Microsoft.Web.WebView2.WinForms;
using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed partial class MainForm : Form
{
    private static readonly Color Ink = Color.FromArgb(28, 41, 54);
    private static readonly Color Muted = Color.FromArgb(95, 112, 128);
    private static readonly Color Accent = Color.FromArgb(10, 109, 108);
    private static readonly Color Canvas = Color.FromArgb(241, 246, 247);
    private static readonly Color Paper = Color.White;

    private readonly IReadOnlyList<Course> _courses;
    private readonly ProgressStore _store;
    private readonly LearningProgress _progress;
    private readonly WindowsSpeech _speech = new();
    private readonly ComboBox _coursePicker = new() { Name = "CoursePicker", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ListBox _lessonList = new() { Name = "LessonList", Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };
    private readonly Label _courseOverview = LabelOf("", 10, Muted);
    private readonly Label _goal = LabelOf("", 15, Ink, true);
    private readonly Label _explanation = LabelOf("", 11, Muted);
    private readonly Label _position = LabelOf("", 10, Accent, true);
    private readonly Label _phraseText = LabelOf("", 26, Ink, true);
    private readonly Label _meaning = LabelOf("", 17, Muted);
    private readonly Label _note = LabelOf("", 12, Ink);
    private readonly Label _feedback = LabelOf("", 11, Accent);
    private readonly Label _status = LabelOf("Ready", 10, Muted);
    private readonly ProgressBar _bar = new() { Dock = DockStyle.Fill, Height = 10 };
    private readonly Button _previous = ButtonOf("Previous");
    private readonly Button _next = ButtonOf("Next");
    private readonly Button _reveal = ButtonOf("Reveal answer");
    private readonly Button _practice = ButtonOf("Writing practice");
    private readonly Button _check = ButtonOf("Check answer", true);
    private readonly Button _mark = ButtonOf("Mark learned & next", true);
    private readonly Button _listen = ButtonOf("▶ Listen", true);
    private readonly Button _slow = ButtonOf("▶ Slow");
    private readonly Button _google = ButtonOf("Google playback");
    private readonly TextBox _answer = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 14) };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11) };
    private readonly TabPage _learnTab = new("Learn") { BackColor = Canvas };
    private readonly TabPage _translateTab = new("Translate") { BackColor = Canvas };
    private readonly ComboBox _source = new() { Name = "SourceLanguage", DropDownStyle = ComboBoxStyle.DropDownList, Width = 142 };
    private readonly ComboBox _target = new() { Name = "TargetLanguage", DropDownStyle = ComboBoxStyle.DropDownList, Width = 142 };
    private readonly TextBox _translation = new() { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, MaxLength = 5000 };
    private readonly Label _webStatus = LabelOf("Enter text, choose languages and select Translate.", 10, Muted);
    private readonly Panel _webContainer = new() { Dock = DockStyle.Fill, BackColor = Paper };
    private WebView2? _web;
    private Task? _webInitialization;
    private int _navigationVersion;

    private Course _course = null!;
    private Lesson _lesson = null!;
    private int _index;
    private bool _quiz;
    private bool _revealed;
    private bool _switching;
    private bool _progressWritable = true;
    private Phrase Phrase => _lesson.Phrases[_index];
    private CourseProgress CourseProgress => _progress.ForCourse(_course.Id);

    public MainForm(string? dataDirectory = null, IPronunciationAudio? pronunciationAudio = null,
        IPronunciationRecognizer? pronunciationRecognizer = null, IWhisperRecognition? whisperRecognition = null,
        IPronunciationReference? pronunciationReference = null)
    {
        _pronAudio = pronunciationAudio ?? new WindowsPronunciationAudio();
        _pronRecognition = pronunciationRecognizer ?? new WindowsPronunciationRecognizer();
        _labReferenceSource = pronunciationReference ?? new WindowsPronunciationReference();
        _phraseText.Name = "PhraseText";
        _meaning.Name = "PhraseMeaning";
        _tabs.Name = "WorkspaceTabs";
        _next.Name = "NextPhrase";
        _mark.Name = "MarkLearned";
        _previous.Name = "PreviousPhrase";
        _feedback.Name = "LearnFeedback";
        _bar.Name = "LessonProgress";
        _courseOverview.Name = "CourseOverview";
        Text = "Translate4Me";
        Font = new Font("Segoe UI", 11);
        ForeColor = Ink;
        BackColor = Canvas;
        MinimumSize = new Size(1040, 800);
        Size = new Size(1260, 910);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        var userDir = dataDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Translate4Me");
        _whisperRecognition = whisperRecognition ?? new LocalWhisperRecognition(Path.Combine(userDir, "WhisperModels"));
        _store = new ProgressStore(Path.Combine(userDir, "progress.json"));
        try { _progress = _store.Load(); }
        catch (Exception ex)
        {
            _progress = new();
            _progressWritable = false;
            MessageBox.Show($"Progress could not be read. Learning will work, but saving is disabled to protect the existing file.\n\n{ex.Message}",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        _courses = CourseCatalog.Load(Path.Combine(AppContext.BaseDirectory, "Courses"));
        BuildUi();
        _coursePicker.DisplayMember = nameof(Course.Name);
        _coursePicker.Items.AddRange(_courses.ToArray());
        var resumeCourse = _courses.ToList().FindIndex(c => c.Id == _progress.LastCourseId);
        _coursePicker.SelectedIndex = Math.Max(0, resumeCourse);
        BindEvents();
        SwitchCourse();
        FormClosing += (_, _) => { LeaveConversation(); LeaveSoundLab(); LeavePronunciation(); _whisperRecognition.Release(); SaveProgress(); };
        Disposed += (_, _) => _whisperRecognition.Release();
        FormClosed += (_, _) => _speech.Dispose();
    }

    private void BuildUi()
    {
        var root = Grid(1, 3, Canvas);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        var header = Grid(1, 2, Ink);
        header.Padding = new Padding(24, 8, 24, 8);
        header.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.Controls.Add(LabelOf("Translate4Me", 20, Color.White, true), 0, 0);
        header.Controls.Add(LabelOf("Language studio  •  Learn, listen and translate", 10, Color.FromArgb(179, 211, 213)), 0, 1);
        root.Controls.Add(header, 0, 0);
        _tabs.TabPages.AddRange([_learnTab, _translateTab, _practiceTab, _voiceTab, _guideTab, _pronTab, _labTab, _dialogueTab]);
        root.Controls.Add(_tabs, 0, 1);
        _status.Padding = new Padding(18, 0, 0, 0);
        root.Controls.Add(_status, 0, 2);
        Controls.Add(root);
        BuildLearn();
        BuildTranslate();
        BuildPractice();
        BuildVoices();
        BuildGuide();
        BuildPronunciation();
        BuildSoundLab();
        BuildConversation();
    }

    private void BuildLearn()
    {
        var layout = Grid(2, 1, Canvas);
        layout.Padding = new Padding(14);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var sidebar = Grid(1, 5, Paper);
        sidebar.Margin = new Padding(0, 0, 14, 0);
        sidebar.Padding = new Padding(16);
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidebar.Controls.Add(LabelOf("YOUR COURSE", 10, Accent, true), 0, 0);
        sidebar.Controls.Add(_coursePicker, 0, 1);
        sidebar.Controls.Add(_courseOverview, 0, 2);
        sidebar.Controls.Add(LabelOf("LESSONS", 10, Accent, true), 0, 3);
        _lessonList.Font = new Font("Segoe UI", 11);
        _lessonList.ItemHeight = 33;
        _lessonList.DrawMode = DrawMode.OwnerDrawFixed;
        _lessonList.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            var active = (e.State & DrawItemState.Selected) != 0;
            using var brush = new SolidBrush(active ? Color.FromArgb(220, 242, 239) : Paper);
            e.Graphics.FillRectangle(brush, e.Bounds);
            var rect = Rectangle.Inflate(e.Bounds, -7, 0);
            TextRenderer.DrawText(e.Graphics, _lessonList.Items[e.Index]?.ToString() ?? "", _lessonList.Font,
                rect, active ? Accent : Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
        };
        sidebar.Controls.Add(_lessonList, 0, 4);
        layout.Controls.Add(sidebar, 0, 0);

        var work = Grid(1, 4, Canvas);
        work.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        work.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        work.RowStyles.Add(new RowStyle(SizeType.Absolute, 121));
        work.RowStyles.Add(new RowStyle(SizeType.Absolute, 59));
        var top = Grid(1, 4, Canvas);
        top.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        top.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        top.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        top.RowStyles.Add(new RowStyle(SizeType.Absolute, 9));
        top.Controls.Add(_position, 0, 0);
        top.Controls.Add(_goal, 0, 1);
        top.Controls.Add(_explanation, 0, 2);
        top.Controls.Add(_bar, 0, 3);
        work.Controls.Add(top, 0, 0);

        var card = Grid(1, 5, Paper);
        card.Padding = new Padding(24, 12, 24, 12);
        card.Margin = new Padding(0, 12, 0, 12);
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 20));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        _phraseText.TextAlign = ContentAlignment.MiddleCenter;
        _meaning.TextAlign = ContentAlignment.MiddleCenter;
        _note.TextAlign = ContentAlignment.MiddleCenter;
        var playback = Flow(_listen, _slow, _google, ButtonOf("Stop", false, (_, _) => StopSpeech()));
        playback.Anchor = AnchorStyles.None;
        card.Controls.Add(_phraseText, 0, 0);
        card.Controls.Add(_meaning, 0, 1);
        card.Controls.Add(_note, 0, 2);
        card.Controls.Add(playback, 0, 3);
        card.Controls.Add(LabelOf("Google playback opens Translate; select its speaker icon.", 9, Muted), 0, 4);
        work.Controls.Add(card, 0, 1);

        var answerPanel = Grid(1, 3, Canvas);
        answerPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        answerPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        answerPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        answerPanel.Controls.Add(LabelOf("WRITING PRACTICE — type the phrase in the language you're learning", 10, Accent, true), 0, 0);
        var inputRow = Grid(2, 1, Canvas);
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 143));
        inputRow.Controls.Add(_answer, 0, 0);
        inputRow.Controls.Add(_check, 1, 0);
        _check.Dock = DockStyle.Fill;
        answerPanel.Controls.Add(inputRow, 0, 1);
        answerPanel.Controls.Add(_feedback, 0, 2);
        work.Controls.Add(answerPanel, 0, 2);
        var navigation = Flow(_previous, _practice, _reveal, _mark, _next);
        navigation.WrapContents = true;
        work.Controls.Add(navigation, 0, 3);
        layout.Controls.Add(work, 1, 0);
        _learnTab.Controls.Add(layout);
    }

    private void BuildTranslate()
    {
        var panel = Grid(1, 4, Canvas);
        panel.Padding = new Padding(14);
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var languages = new[] { new Language("Detect language", "auto"), new Language("English", "en"),
            new Language("French", "fr"), new Language("Chinese (Simplified)", "zh-CN"),
            new Language("Chinese (Traditional)", "zh-TW"), new Language("Spanish", "es"), new Language("German", "de"),
            new Language("Italian", "it"), new Language("Japanese", "ja"), new Language("Korean", "ko"),
            new Language("Indonesian", "id"), new Language("Arabic", "ar"), new Language("Portuguese", "pt") };
        var allLanguages = languages.ToList();
        foreach (var course in _courses)
        {
            foreach (var code in new[] { course.TargetLanguage, course.SourceLanguage })
                if (!allLanguages.Any(l => l.Code == code))
                    allLanguages.Add(new Language(code, code));
        }
        // Unparented WinForms controls may not have a BindingContext yet.
        // Populate the item collections synchronously before selecting defaults.
        _source.Items.AddRange(allLanguages.ToArray());
        _target.Items.AddRange(allLanguages.Where(l => l.Code != "auto").ToArray());
        SelectLanguage(_source, "en");
        SelectLanguage(_target, "fr");
        var swap = ButtonOf("Swap", false, (_, _) =>
        {
            var from = (Language)_source.SelectedItem!;
            var to = (Language)_target.SelectedItem!;
            if (from.Code == "auto") { _webStatus.Text = "Choose a specific source language before swapping."; return; }
            SelectLanguage(_source, to.Code);
            SelectLanguage(_target, from.Code);
        });
        var translate = ButtonOf("Translate", true, async (_, _) => await ShowCurrentTranslation());
        var browser = ButtonOf("Open in browser", false, (_, _) => OpenExternal(CurrentTranslationUrl()));
        var tools = Flow(LabelOf("From", 10, Muted), _source, swap, LabelOf("To", 10, Muted), _target, translate, browser);
        panel.Controls.Add(tools, 0, 0);
        _translation.PlaceholderText = "Type or paste words, phrases or sentences…";
        panel.Controls.Add(_translation, 0, 1);
        panel.Controls.Add(_webStatus, 0, 2);
        _webContainer.Controls.Add(LabelOf("Google Translate will appear here. You may also use its full language list.", 12, Muted));
        panel.Controls.Add(_webContainer, 0, 3);
        _translateTab.Controls.Add(panel);
    }

    private void BindEvents()
    {
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            StopSpeech();
            if (_tabs.SelectedTab != _dialogueTab) LeaveConversation();
            if (_tabs.SelectedTab != _pronTab) LeavePronunciation();
            if (_tabs.SelectedTab != _labTab) LeaveSoundLab();
            if (_tabs.SelectedTab == _pronTab) EnterPronunciation();
            if (_tabs.SelectedTab == _labTab) EnterSoundLab();
            if (_tabs.SelectedTab == _dialogueTab) EnterConversation();
            if (_tabs.SelectedTab == _practiceTab) UpdatePracticeSummary();
            if (_tabs.SelectedTab == _voiceTab) ShowVoiceSettingsForCourse();
            if (_tabs.SelectedTab == _guideTab) UpdateLessonGuide();
        };
        _coursePicker.SelectedIndexChanged += (_, _) => SwitchCourse();
        _lessonList.SelectedIndexChanged += (_, _) =>
        {
            if (!_switching && _lessonList.SelectedIndex >= 0)
                SwitchLesson(_lessonList.SelectedIndex, restore: false);
        };
        _previous.Click += (_, _) => MovePhrase(-1);
        _next.Click += (_, _) => MovePhrase(1);
        _mark.Click += (_, _) =>
        {
            if (CourseProgress.IsComplete(_lesson.Id, Phrase.Id))
            {
                SetLearned(false);
                _feedback.Text = "Marked incomplete. Prior practice results are retained.";
            }
            else
            {
                SetLearned(true);
                MovePhrase(1);
            }
        };
        _practice.Click += (_, _) => { _quiz = !_quiz; _revealed = false; RenderPhrase(); if (_quiz && _answer.Enabled) _answer.Focus(); };
        _reveal.Click += (_, _) => { _revealed = true; RenderPhrase(); };
        _check.Click += (_, _) => CheckAnswer();
        _answer.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CheckAnswer(); } };
        _listen.Click += (_, _) => Speak(false);
        _slow.Click += (_, _) => Speak(true);
        _google.Click += async (_, _) =>
        {
            StopSpeech();
            SelectLanguage(_source, _course.TargetLanguage);
            SelectLanguage(_target, _course.SourceLanguage);
            _translation.Text = Phrase.Text;
            _tabs.SelectedTab = _translateTab;
            await ShowCurrentTranslation();
        };
    }

    private void SwitchCourse()
    {
        if (_coursePicker.SelectedItem is not Course course) return;
        StopSpeech();
        _switching = true;
        try
        {
            _course = course;
            _progress.LastCourseId = course.Id;
            var last = _course.Lessons.FindIndex(l => l.Id == CourseProgress.LastLessonId);
            RefreshLessonList(Math.Max(0, last));
        }
        finally { _switching = false; }
        SwitchLesson(_lessonList.SelectedIndex, restore: true);
    }

    private void RefreshLessonList(int selected)
    {
        var wasSwitching = _switching;
        _switching = true;
        try
        {
            _lessonList.BeginUpdate();
            try
            {
                _lessonList.Items.Clear();
                foreach (var (lesson, index) in _course.Lessons.Select((l, i) => (l, i)))
                    _lessonList.Items.Add($"{index + 1:D2}  {lesson.Title}  ·  {CourseProgress.Count(lesson)}/{lesson.Phrases.Count}" +
                        (CourseProgress.Assessments.GetValueOrDefault(lesson.Id)?.Passed == true ? "  ✓" : ""));
                _lessonList.SelectedIndex = selected;
            }
            finally { _lessonList.EndUpdate(); }
            var total = _course.Lessons.Sum(l => l.Phrases.Count);
            _courseOverview.Text = $"{_course.Description}\n{_course.Lessons.Sum(CourseProgress.Count)}/{total} phrases learned";
        }
        finally { _switching = wasSwitching; }
    }

    private void SwitchLesson(int index, bool restore)
    {
        if (index < 0) return;
        StopSpeech();
        _lesson = _course.Lessons[index];
        _index = restore ? Math.Max(0, _lesson.Phrases.FindIndex(p => p.Id == CourseProgress.LastPhraseId)) : 0;
        _quiz = false;
        _revealed = false;
        RenderPhrase();
        ResetPracticeSession();
        UpdateLessonGuide();
    }

    private void RenderPhrase()
    {
        _position.Text = $"{_lesson.Title}  /  PHRASE {_index + 1} OF {_lesson.Phrases.Count}";
        _goal.Text = _lesson.Goal;
        _explanation.Text = _lesson.Explanation;
        _bar.Maximum = _lesson.Phrases.Count;
        _phraseText.Text = _quiz && !_revealed ? "Can you say or write this?" : Phrase.Text;
        _meaning.Text = Phrase.Meaning;
        _note.Text = _quiz && !_revealed ? "Try recalling the phrase before revealing it." : Phrase.Note;
        _answer.Clear();
        _answer.Enabled = _quiz && !_revealed;
        _check.Enabled = _answer.Enabled;
        _reveal.Enabled = _quiz && !_revealed;
        _practice.Text = _quiz ? "Study mode" : "Writing practice";
        _listen.Enabled = _slow.Enabled = _google.Enabled = !_quiz || _revealed;
        _previous.Enabled = _index > 0;
        _next.Enabled = _index < _lesson.Phrases.Count - 1 || _lessonList.SelectedIndex < _course.Lessons.Count - 1;
        RefreshLearnedDisplay();
        CourseProgress.LastLessonId = _lesson.Id;
        CourseProgress.LastPhraseId = Phrase.Id;
        SaveProgress();
    }

    private void MovePhrase(int delta)
    {
        StopSpeech();
        var next = _index + delta;
        if (next >= 0 && next < _lesson.Phrases.Count)
        {
            _index = next;
            _revealed = false;
            RenderPhrase();
        }
        else if (delta > 0 && _lessonList.SelectedIndex < _course.Lessons.Count - 1)
            _lessonList.SelectedIndex++;
        else if (delta > 0) _feedback.Text = "You've reached the last phrase. Review lessons anytime.";
    }

    private void RefreshLearnedDisplay()
    {
        var learned = CourseProgress.IsComplete(_lesson.Id, Phrase.Id);
        _bar.Value = CourseProgress.Count(_lesson);
        _mark.Text = learned ? "Mark incomplete" : "Mark learned & next";
        // Undo is available even before revealing a learned phrase in writing practice.
        _mark.Enabled = learned || !_quiz || _revealed;
        _mark.BackColor = learned ? Paper : Accent;
        _mark.ForeColor = learned ? Ink : Paper;
        _mark.FlatAppearance.BorderColor = learned ? Color.FromArgb(204, 216, 221) : Accent;
        _feedback.Text = learned ? "Learned ✓" :
            _quiz ? "Recall the phrase from its English meaning." : "Listen and repeat, then mark the phrase learned when ready.";
    }

    private void SetLearned(bool learned)
    {
        if (learned) CourseProgress.Mark(_lesson.Id, Phrase.Id);
        else CourseProgress.Unmark(_lesson.Id, Phrase.Id);
        RefreshLessonList(_lessonList.SelectedIndex);
        RefreshLearnedDisplay();
        SaveProgress();
        UpdatePracticeSummary();
    }

    private void CheckAnswer()
    {
        if (!_quiz || _revealed || string.IsNullOrWhiteSpace(_answer.Text)) return;
        if (AnswerChecker.IsCorrect(_answer.Text, Phrase))
        {
            _revealed = true;
            SetLearned(true);
            RenderPhrase();
            _feedback.Text = "Correct! Marked as learned.";
        }
        else
            _feedback.Text = "Not an exact expected answer yet. Check accents, characters and word order, or reveal the answer.";
    }

    private void Speak(bool slow)
    {
        PlaySpeech(Phrase.Text, _course.SpeechCulture, slow);
    }
    private void StopSpeech() { try { _speech.Stop(); } catch { /* Optional playback may not be available. */ } }
    private bool SaveProgress()
    {
        if (!_progressWritable) return false;
        try { _store.Save(_progress); return true; }
        catch (Exception ex) { _status.Text = "Progress not saved: " + ex.Message; return false; }
    }

    private Uri CurrentTranslationUrl() =>
        GoogleTranslate.BuildUrl(((Language)_source.SelectedItem!).Code, ((Language)_target.SelectedItem!).Code, _translation.Text);
    private async Task ShowCurrentTranslation()
    {
        var url = CurrentTranslationUrl();
        var request = ++_navigationVersion;
        _webStatus.Text = "Opening Google Translate…";
        try
        {
            if (_web is null)
            {
                var view = new WebView2 { Dock = DockStyle.Fill };
                _web = view;
                _webContainer.Controls.Clear();
                _webContainer.Controls.Add(view);
                _webInitialization = InitializeBrowser(view);
            }
            await _webInitialization!;
            if (IsDisposed || request != _navigationVersion) return;
            _web!.Source = url;
            _webStatus.Text = "Google Translate • use the speaker icons to hear either language.";
        }
        catch (Exception ex)
        {
            if (IsDisposed || request != _navigationVersion) return;
            _webStatus.Text = "Embedded browser unavailable. Use Open in browser. " + ex.Message;
            _webContainer.Controls.Clear();
            _web?.Dispose();
            _web = null;
            _webInitialization = null;
        }
    }

    private async Task InitializeBrowser(WebView2 view)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Translate4Me", "WebView2");
        view.CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = folder };
        await view.EnsureCoreWebView2Async();
        view.CoreWebView2.Settings.AreDevToolsEnabled = false;
        view.NavigationCompleted += (_, e) =>
        {
            if (!e.IsSuccess && !IsDisposed) _webStatus.Text = $"Google page could not load ({e.WebErrorStatus}). Try Open in browser.";
        };
        view.CoreWebView2.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) && uri.Scheme == "https")
                OpenExternal(uri);
        };
    }

    private void OpenExternal(Uri url)
    {
        try { Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex) { _webStatus.Text = "Could not open browser: " + ex.Message; }
    }

    private static void SelectLanguage(ComboBox picker, string code)
    {
        for (var i = 0; i < picker.Items.Count; i++)
            if (picker.Items[i] is Language l && l.Code == code) { picker.SelectedIndex = i; return; }
    }

    private sealed record Language(string Name, string Code) { public override string ToString() => Name; }
    private static TableLayoutPanel Grid(int columns, int rows, Color color) =>
        new() { Dock = DockStyle.Fill, ColumnCount = columns, RowCount = rows, BackColor = color, Margin = Padding.Empty };
    private static Label LabelOf(string text, float size, Color color, bool bold = false) =>
        new() { Text = text, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = color, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Margin = Padding.Empty };
    // The same toggle and shortcut work in every microphone workspace. Ignore
    // auto-repeat so holding Ctrl+R cannot immediately stop a new recording.
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.R))
        {
            bool repeated = (msg.LParam.ToInt64() & (1L << 30)) != 0;
            if (HandleRecordShortcut(repeated)) return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal bool HandleRecordShortcut(bool repeated)
    {
        Button? button = _tabs.SelectedTab == _pronTab ? _pronRecord :
            _tabs.SelectedTab == _labTab && _labModes.SelectedTab == _labCoachPage ? _labRecord :
            _tabs.SelectedTab == _dialogueTab ? _dialogueRecord : null;
        if (button is null) return false;
        if (!repeated && button.Enabled && button.Visible) button.PerformClick();
        return true;
    }

    private static void UpdateRecordingToggle(Button button, bool recording, bool finishing, bool canStart)
    {
        button.Text = recording
            ? finishing ? "Finishing…" : "■ Stop (Ctrl+R)"
            : "● Record (Ctrl+R)";
        button.AccessibleName = recording ? finishing ? "Finishing recording" : "Stop recording, Control R" : "Start recording, Control R";
        // Keep the control in the same position when its label changes.
        button.MinimumSize = new Size(
            TextRenderer.MeasureText("● Record (Ctrl+R)", button.Font).Width + button.Padding.Horizontal + 12, 0);
        button.BackColor = recording ? Color.FromArgb(166, 49, 49) : Accent;
        button.FlatAppearance.BorderColor = button.BackColor;
        button.Enabled = recording ? !finishing : canStart;
    }

    private static Button ButtonOf(string text, bool primary = false, EventHandler? handler = null)
    {
        var button = new Button { Text = text, Height = 37, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(9, 0, 9, 0), Margin = new Padding(0, 3, 7, 3), FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Paper, ForeColor = primary ? Paper : Ink, Cursor = Cursors.Hand };
        button.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(204, 216, 221);
        if (handler is not null) button.Click += handler;
        return button;
    }
    private static FlowLayoutPanel Flow(params Control[] controls)
    {
        var flow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        foreach (var c in controls)
        {
            if (c is Label label) { label.Dock = DockStyle.None; label.AutoSize = true; label.Margin = new Padding(5, 11, 5, 0); }
            if (c is ComboBox combo) combo.Margin = new Padding(0, 7, 7, 0);
            flow.Controls.Add(c);
        }
        return flow;
    }
}
