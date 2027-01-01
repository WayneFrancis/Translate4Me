using System.Globalization;
using System.Text;
using System.Text.Json;
using Translate4Me.Core;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace Translate4Me.App;

internal static class WhisperWorker
{
    public static async Task<int> RunAsync(string[] args)
    {
        WhisperWorkerResponse response;
        try
        {
            if (args is ["--probe"])
                response = new("ready", "probe");
            else
                response = await RecognizeAsync(args).ConfigureAwait(false);
        }
        catch (Exception ex) { response = new("", "", ex.Message); }
        // Do not use a GUI startup dialog, nor write recording data to disk.
        using var writer = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false), leaveOpen: true);
        await writer.WriteLineAsync(WhisperWorkerProcess.ResultPrefix + JsonSerializer.Serialize(response)).ConfigureAwait(false);
        await writer.FlushAsync().ConfigureAwait(false);
        return response.Error is null ? 0 : 1;
    }

    private static async Task<WhisperWorkerResponse> RecognizeAsync(string[] args)
    {
        if (args.Length != 5 || !Enum.TryParse<WhisperModel>(args[1], out var model) ||
            !Enum.IsDefined(model) || args[2].Length != 2 || args[3] is not ("gpu" or "cpu") ||
            !int.TryParse(args[4], NumberStyles.None, CultureInfo.InvariantCulture, out var device) || device is < 0 or > 15)
            throw new ArgumentException("Invalid Whisper worker request.");
        var spec = WhisperModels.Get(model);
        await WhisperModels.VerifyAsync(args[0], spec, CancellationToken.None).ConfigureAwait(false);
        // Bound the worker input even if invoked independently of the desktop app.
        await using var input = Console.OpenStandardInput();
        using var wave = new MemoryStream();
        var buffer = new byte[8192];
        while (true)
        {
            var length = await input.ReadAsync(buffer).ConfigureAwait(false);
            if (length == 0) break;
            if (wave.Length + length > 650000) throw new InvalidDataException("Recording exceeds the 20-second WAV limit.");
            wave.Write(buffer, 0, length);
        }
        wave.Position = 0;
        var useGpu = args[3] == "gpu";
        // Runtime selection is process-local. Avoid unloading/reloading native runtimes on Windows.
        RuntimeOptions.RuntimeLibraryOrder = useGpu ? [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu] : [RuntimeLibrary.Cpu];
        using var factory = WhisperFactory.FromPath(args[0], new WhisperFactoryOptions { UseGpu = useGpu, GpuDevice = device });
        await using var processor = factory.CreateBuilder()
            .WithLanguage(args[2])
            .WithNoContext()
            .WithNoSpeechThreshold(0.6f)
            .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 2, 12))
            .Build();
        var words = new List<string>();
        await foreach (var segment in processor.ProcessAsync(wave).ConfigureAwait(false))
        {
            if (!string.IsNullOrWhiteSpace(segment.Text)) words.Add(segment.Text.Trim());
        }
        var runtime = RuntimeOptions.LoadedLibrary.ToString() ?? "unknown";
        return new(string.Join(" ", words), runtime + (useGpu && runtime.Contains("Vulkan", StringComparison.OrdinalIgnoreCase)
            ? $" (GPU requested, device {device})" : ""));
    }
}
