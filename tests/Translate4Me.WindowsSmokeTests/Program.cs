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
                form.Close();
            }

            using (var restored = new MainForm(dataDirectory))
            {
                restored.Show();
                Application.DoEvents();
                Require(Find<ComboBox>(restored, "CoursePicker").SelectedItem is Course { Id: "zh-mandarin-beginner" },
                    "Last selected course did not restore.");
                Require(Find<Label>(restored, "PhraseText").Text == "您好", "Last selected phrase did not restore.");
                restored.Close();
            }

            Console.WriteLine("PASS: WinForms startup, language choices, course navigation, and resume.");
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
