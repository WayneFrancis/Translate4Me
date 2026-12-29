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
                Require(lessons.SelectedIndex >= 0 && phrase.Text == "Bonjour", "First French lesson was not displayed.");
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
                form.Close();
            }

            using (var restored = new MainForm(dataDirectory))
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
                restored.Close();
            }

            Console.WriteLine("PASS: WinForms startup, language choices, course navigation, listening and reading practice, due review, voice preference persistence, and resume.");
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

    private static T Find<T>(Form form, string name) where T : Control =>
        form.Controls.Find(name, true).Single() as T
        ?? throw new InvalidOperationException($"Control '{name}' was not found or had the wrong type.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
