using System.Diagnostics;
using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed partial class MainForm
{
    private readonly TabPage _voiceTab = new("Voice settings") { BackColor = Canvas };
    private readonly ComboBox _voiceCulture = new() { Name = "VoiceCulture", DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
    private readonly ComboBox _voiceMode = new() { Name = "VoiceMode", DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
    private readonly ComboBox _specificVoice = new() { Name = "SpecificVoice", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly NumericUpDown _normalRate = new() { Name = "NormalRate", Minimum = -10, Maximum = 10, Width = 93 };
    private readonly NumericUpDown _slowRate = new() { Name = "SlowRate", Minimum = -10, Maximum = 10, Value = -4, Width = 93 };
    private readonly Label _availableVoiceInfo = LabelOf("", 12, Ink);
    private readonly Label _voiceFeedback = LabelOf("", 11, Accent);
    private readonly Label _sampleText = LabelOf("", 22, Ink, true);
    private IReadOnlyList<VoiceDescriptor> _matchingVoices = [];
    private bool _loadingVoices;
    private bool _voiceTabVisited;

    private void BuildVoices()
    {
        foreach (var course in _courses.DistinctBy(c => c.SpeechCulture))
            _voiceCulture.Items.Add(new Choice<string>(course.Name, course.SpeechCulture));
        _voiceCulture.SelectedIndex = 0;
        _voiceMode.Items.AddRange(new object[] {
            new Choice<VoiceMode>("Automatic (default)", VoiceMode.Automatic),
            new Choice<VoiceMode>("Specific voice", VoiceMode.Specific),
            new Choice<VoiceMode>("Male voice", VoiceMode.Male),
            new Choice<VoiceMode>("Female voice", VoiceMode.Female),
            new Choice<VoiceMode>("Random voice", VoiceMode.Random)
        });
        _voiceMode.SelectedIndex = 0;

        var root = Grid(1, 5, Canvas);
        root.Padding = new Padding(22);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.Controls.Add(LabelOf("Playback preferences", 18, Ink, true), 0, 0);
        root.Controls.Add(LabelOf("Choose a language, inspect installed desktop voices, and test how the lessons will sound. Changes save automatically.", 11, Muted), 0, 1);

        var card = Grid(1, 7, Paper);
        card.Padding = new Padding(22);
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        card.Controls.Add(Flow(LabelOf("Language", 11, Muted), _voiceCulture), 0, 0);
        card.Controls.Add(Flow(LabelOf("Voice selection", 11, Muted), _voiceMode), 0, 1);

        var voiceRow = Grid(2, 1, Paper);
        voiceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        voiceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        voiceRow.Controls.Add(LabelOf("Specific voice", 11, Muted), 0, 0);
        voiceRow.Controls.Add(_specificVoice, 1, 0);
        card.Controls.Add(voiceRow, 0, 2);
        card.Controls.Add(Flow(LabelOf("Normal speed", 11, Muted), _normalRate, LabelOf("Slow speed", 11, Muted), _slowRate,
            LabelOf("−10 slowest · 0 normal · +10 fastest", 10, Muted)), 0, 3);
        _availableVoiceInfo.Name = "AvailableVoiceInfo";
        _availableVoiceInfo.TextAlign = ContentAlignment.TopLeft;
        card.Controls.Add(_availableVoiceInfo, 0, 4);
        card.Controls.Add(LabelOf("SAMPLE PHRASE", 10, Accent, true), 0, 5);
        _sampleText.TextAlign = ContentAlignment.MiddleCenter;
        card.Controls.Add(_sampleText, 0, 6);
        root.Controls.Add(card, 0, 2);
        root.Controls.Add(Flow(ButtonOf("▶ Test normal", true, (_, _) => PreviewVoice(false)),
            ButtonOf("▶ Test slow", false, (_, _) => PreviewVoice(true)),
            ButtonOf("Stop", false, (_, _) => StopSpeech()),
            ButtonOf("Refresh voices", false, (_, _) => LoadVoiceSettings(refresh: true)),
            ButtonOf("Windows speech settings", false, (_, _) => OpenWindowsSpeechSettings())), 0, 3);
        root.Controls.Add(_voiceFeedback, 0, 4);
        _voiceTab.Controls.Add(root);
        _voiceCulture.SelectedIndexChanged += (_, _) => { if (!_loadingVoices) LoadVoiceSettings(); };
        _voiceMode.SelectedIndexChanged += (_, _) => SaveVoiceSettings();
        _specificVoice.SelectedIndexChanged += (_, _) => SaveVoiceSettings();
        _normalRate.ValueChanged += (_, _) => SaveVoiceSettings();
        _slowRate.ValueChanged += (_, _) => SaveVoiceSettings();
    }

    private string SelectedVoiceCulture => ((Choice<string>)_voiceCulture.SelectedItem!).Value;
    private VoiceMode SelectedVoiceMode => ((Choice<VoiceMode>)_voiceMode.SelectedItem!).Value;

    private void ShowVoiceSettingsForCourse()
    {
        // Start a first visit on the active course; on subsequent visits keep the user's chosen language.
        if (!_voiceTabVisited && _course is not null)
        {
            _loadingVoices = true;
            var index = _voiceCulture.Items.Cast<Choice<string>>().ToList().FindIndex(v => v.Value == _course.SpeechCulture);
            if (index >= 0) _voiceCulture.SelectedIndex = index;
            _loadingVoices = false;
        }
        _voiceTabVisited = true;
        LoadVoiceSettings();
    }

    private void LoadVoiceSettings(bool refresh = false)
    {
        if (_voiceCulture.SelectedItem is null) return;
        StopSpeech();
        _loadingVoices = true;
        try
        {
            var culture = SelectedVoiceCulture;
            var preference = _progress.ForSpeech(culture);
            _voiceMode.SelectedIndex = _voiceMode.Items.Cast<Choice<VoiceMode>>().ToList().FindIndex(v => v.Value == preference.Mode);
            _normalRate.Value = preference.NormalRate;
            _slowRate.Maximum = preference.NormalRate;
            _slowRate.Value = preference.SlowRate;
            try
            {
                _matchingVoices = VoiceSelector.Matching(_speech.GetVoices(refresh), culture);
                _availableVoiceInfo.Text = _matchingVoices.Count == 0
                    ? $"No compatible desktop voices installed for {culture}. Add the language's text-to-speech capability in Windows and use Refresh voices."
                    : $"{_matchingVoices.Count} compatible desktop voice(s)\n" + string.Join("\n", _matchingVoices);
                _voiceFeedback.Text = "Windows Narrator natural voices may not be available to this desktop speech engine.";
            }
            catch (Exception ex)
            {
                _matchingVoices = [];
                _availableVoiceInfo.Text = $"Voice enumeration failed: {ex.Message}";
                _voiceFeedback.Text = "You can still edit speed settings, or use Google playback in Learn.";
            }

            _specificVoice.Items.Clear();
            foreach (var voice in _matchingVoices)
                _specificVoice.Items.Add(new Choice<string>(voice.ToString(), voice.Name));
            // Retain a configured but temporarily unavailable voice rather than silently changing it.
            if (preference.VoiceName is not null && !_matchingVoices.Any(v => v.Name == preference.VoiceName))
                _specificVoice.Items.Add(new Choice<string>($"{preference.VoiceName} (unavailable)", preference.VoiceName));
            var selected = _specificVoice.Items.Cast<Choice<string>>().ToList().FindIndex(v => v.Value == preference.VoiceName);
            if (_specificVoice.Items.Count > 0) _specificVoice.SelectedIndex = Math.Max(0, selected);
            _specificVoice.Enabled = SelectedVoiceMode == VoiceMode.Specific && _specificVoice.Items.Count > 0;
            _sampleText.Text = _courses.First(c => c.SpeechCulture == culture).Lessons[0].Phrases[0].Text;
        }
        finally { _loadingVoices = false; }
    }

    private void SaveVoiceSettings()
    {
        if (_loadingVoices || _voiceCulture.SelectedItem is null || _voiceMode.SelectedItem is null) return;
        _loadingVoices = true;
        try
        {
            _slowRate.Maximum = _normalRate.Value;
            var preference = new SpeechPreference
            {
                Mode = SelectedVoiceMode,
                VoiceName = (_specificVoice.SelectedItem as Choice<string>)?.Value ?? _progress.ForSpeech(SelectedVoiceCulture).VoiceName,
                NormalRate = (int)_normalRate.Value,
                SlowRate = (int)_slowRate.Value
            };
            preference.Validate();
            _progress.SpeechPreferences[SelectedVoiceCulture] = preference;
            _specificVoice.Enabled = SelectedVoiceMode == VoiceMode.Specific && _specificVoice.Items.Count > 0;
            _voiceFeedback.Text = SaveProgress() ? "Saved for this language." : "Voice settings could not be saved.";
            if (preference.Mode == VoiceMode.Specific && preference.VoiceName is null)
                _voiceFeedback.Text += " Install or choose a specific voice before playback.";
        }
        finally { _loadingVoices = false; }
    }

    private void PreviewVoice(bool slow)
    {
        if (_voiceCulture.SelectedItem is null) return;
        PlaySpeech(_sampleText.Text, SelectedVoiceCulture, slow);
        _voiceFeedback.Text = _status.Text;
    }

    private void PlaySpeech(string text, string culture, bool slow)
    {
        try { _status.Text = _speech.Play(text, culture, slow, _progress.ForSpeech(culture)); }
        catch (Exception ex) { _status.Text = "Windows playback unavailable: " + ex.Message; }
    }

    private void OpenWindowsSpeechSettings()
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:speech") { UseShellExecute = true }); }
        catch (Exception ex) { _voiceFeedback.Text = "Could not open Windows speech settings: " + ex.Message; }
    }
}
