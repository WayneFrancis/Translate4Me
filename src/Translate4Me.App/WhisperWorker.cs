using System.Buffers.Binary;
using System.Diagnostics;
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
        using var writer = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        await using var input = Console.OpenStandardInput();
        try
        {
            if (args is ["--probe"])
            {
                int count = 0;
                while (await ReadRequestAsync(input).ConfigureAwait(false) is { } frame)
                {
                    // Exercise the same framing/reply loop as production without a multi-GB model.
                    if (frame.Language == "zz") await Task.Delay(TimeSpan.FromMinutes(1)).ConfigureAwait(false);
                    await Reply(writer, new("ready", "probe", ModelReused: count > 0,
                        ProcessId: Environment.ProcessId, RequestNumber: ++count)).ConfigureAwait(false);
                }
                return 0;
            }
            if (args is ["--devices"])
            {
                if (await ReadRequestAsync(input).ConfigureAwait(false) is not null)
                    await Reply(writer, new("", "Vulkan", Devices: WhisperVulkanDevices.Enumerate())).ConfigureAwait(false);
                return 0;
            }
            return await ServeAsync(args, input, writer).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            try { await Reply(writer, new("", "", ex.Message)).ConfigureAwait(false); }
            catch (IOException) { }
            return 1;
        }
    }

    private sealed record Request(string Language, byte[] Wave);

    private static async Task<Request?> ReadRequestAsync(Stream input)
    {
        var header = new byte[WhisperWorkerProcess.HeaderBytes];
        // EOF between requests means the parent closed; EOF mid-frame is an error.
        if (await input.ReadAsync(header.AsMemory(0, 1)).ConfigureAwait(false) == 0) return null;
        await input.ReadExactlyAsync(header.AsMemory(1)).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length is < 1 or > WhisperWorkerProcess.MaxWaveBytes || header[4] is < (byte)'a' or > (byte)'z' ||
            header[5] is < (byte)'a' or > (byte)'z')
            throw new InvalidDataException("Invalid Whisper request frame.");
        var wave = new byte[length];
        await input.ReadExactlyAsync(wave).ConfigureAwait(false);
        return new(Encoding.ASCII.GetString(header, 4, 2), wave);
    }

    private static Task Reply(StreamWriter writer, WhisperWorkerResponse response) =>
        writer.WriteLineAsync(WhisperWorkerProcess.ResultPrefix + JsonSerializer.Serialize(response));

    private static async Task<int> ServeAsync(string[] args, Stream input, StreamWriter writer)
    {
        if (args.Length != 4 || !Enum.TryParse<WhisperModel>(args[1], out var model) ||
            !Enum.IsDefined(model) || args[2] is not ("gpu" or "cpu") ||
            !int.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out var device) || device is < 0 or > 15)
            throw new ArgumentException("Invalid Whisper worker request.");

        var first = await ReadRequestAsync(input).ConfigureAwait(false);
        if (first is null) return 0;
        var timer = Stopwatch.StartNew();
        var spec = WhisperModels.Get(model);
        // Hold a read-only, no-write/no-delete handle for the entire session. This
        // keeps the verified bytes immutable while the factory still uses the file.
        FileStream verified;
        try
        {
            verified = File.OpenRead(args[0]);
            try { await WhisperModels.VerifyAsync(verified, spec, CancellationToken.None).ConfigureAwait(false); }
            catch { verified.Dispose(); throw; }
        }
        catch (Exception ex)
        {
            await Reply(writer, new("", "", $"Model verification failed: {ex.Message}", CanRetryCpu: false)).ConfigureAwait(false);
            return 1;
        }
        await using var modelFile = verified;
        long verifyMs = timer.ElapsedMilliseconds;
        timer.Restart();
        bool useGpu = args[2] == "gpu";
        RuntimeOptions.RuntimeLibraryOrder = useGpu ? [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu] : [RuntimeLibrary.Cpu];
        using var factory = WhisperFactory.FromPath(args[0], new WhisperFactoryOptions { UseGpu = useGpu, GpuDevice = device });
        long loadMs = timer.ElapsedMilliseconds;
        WhisperProcessor? processor = null;
        string? language = null;
        int requestNumber = 0;
        try
        {
            for (Request? frame = first; frame is not null; frame = await ReadRequestAsync(input).ConfigureAwait(false))
            {
                bool reused = requestNumber > 0;
                long processorMs = 0;
                if (processor is null || language != frame.Language)
                {
                    timer.Restart();
                    if (processor is not null) await processor.DisposeAsync().ConfigureAwait(false);
                    processor = null;
                    processor = factory.CreateBuilder().WithLanguage(frame.Language).WithNoContext()
                        .WithNoSpeechThreshold(0.6f).WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 2, 12)).Build();
                    language = frame.Language;
                    processorMs = timer.ElapsedMilliseconds;
                }
                // Reuse native model/state, but WithNoContext prevents previous
                // utterances from becoming a prompt for this independent clip.
                using var wave = new MemoryStream(frame.Wave, writable: false);
                var words = new List<string>();
                timer.Restart();
                await foreach (var segment in processor.ProcessAsync(wave).ConfigureAwait(false))
                    if (!string.IsNullOrWhiteSpace(segment.Text)) words.Add(segment.Text.Trim());
                long inferenceMs = timer.ElapsedMilliseconds;
                Array.Clear(frame.Wave);
                var runtime = RuntimeOptions.LoadedLibrary.ToString() ?? "unknown";
                await Reply(writer, new(string.Join(" ", words), runtime, ModelReused: reused,
                    VerifyMs: reused ? 0 : verifyMs, LoadMs: reused ? 0 : loadMs, ProcessorMs: processorMs,
                    InferenceMs: inferenceMs, ProcessId: Environment.ProcessId, RequestNumber: ++requestNumber)).ConfigureAwait(false);
            }
            return 0;
        }
        finally { if (processor is not null) await processor.DisposeAsync().ConfigureAwait(false); }
    }
}
