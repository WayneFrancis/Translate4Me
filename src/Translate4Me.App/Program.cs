namespace Translate4Me.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        try { Application.Run(new MainForm()); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Translate4Me could not start", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
