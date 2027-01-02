namespace Translate4Me.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == WhisperWorkerProcess.WorkerFlag)
            return WhisperWorker.RunAsync(args[1..]).GetAwaiter().GetResult();
        ApplicationConfiguration.Initialize();
        try
        {
            Application.Run(new MainForm());
            return 0;
        }
        catch (Exception ex)
        {
            var detail = ex.Message;
            try
            {
                var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Translate4Me");
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, "startup-error.log");
                File.WriteAllText(path, $"{DateTimeOffset.Now:O}{Environment.NewLine}{ex}");
                detail += $"{Environment.NewLine}{Environment.NewLine}Diagnostic details: {path}";
            }
            catch (Exception)
            {
                detail += $"{Environment.NewLine}{Environment.NewLine}{ex.GetType().FullName}";
            }
            MessageBox.Show(detail, "Translate4Me could not start", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
