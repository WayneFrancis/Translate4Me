using System.Security.Cryptography;
using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed record WhisperModelSpec(WhisperModel Model, string Name, string FileName, long Bytes, string Sha256, string Revision)
{
    public Uri DownloadUrl => new($"https://huggingface.co/ggerganov/whisper.cpp/resolve/{Revision}/{FileName}");
    public override string ToString() => $"{Name} ({Bytes / 1e9:0.00} GB)";
}

internal static class WhisperModels
{
    private const string Original = "0b364b566045a405be7225ee1e415a073e04da77";
    private const string LargeRevision = "c521a4b02f422512d734391fdf08bb08c0862f68";
    // Pinned ggml artifacts and published LFS SHA-256/size from whisper.cpp's model repository.
    public static IReadOnlyList<WhisperModelSpec> All { get; } =
    [
        new(WhisperModel.Base, "Base", "ggml-base.bin", 147951465, "60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe", Original),
        new(WhisperModel.Small, "Small", "ggml-small.bin", 487601967, "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b", Original),
        new(WhisperModel.Medium, "Medium", "ggml-medium.bin", 1533763059, "6c14d5adee5f86394037b4e4e8b59f1673b6cee10e3cf0b11bbdbee79c156208", Original),
        new(WhisperModel.LargeV3, "Large v3", "ggml-large-v3.bin", 3095033483, "64d182b440b98d5203c4f9bd541544d84c605196c4f7b845dfa11fb23594d1e2", LargeRevision)
    ];
    public static WhisperModelSpec Get(WhisperModel model) => All.Single(x => x.Model == model);

    public static bool HasExpectedSize(string path, WhisperModelSpec spec)
    {
        try { return new FileInfo(path).Length == spec.Bytes; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public static async Task VerifyAsync(string path, WhisperModelSpec spec, CancellationToken cancellation)
    {
        if (!HasExpectedSize(path, spec))
            throw new InvalidDataException($"Missing or incomplete {spec.Name} model. Download it from Pronunciation.");
        await using var file = File.OpenRead(path);
        await VerifyAsync(file, spec, cancellation).ConfigureAwait(false);
    }

    internal static async Task VerifyAsync(Stream file, WhisperModelSpec spec, CancellationToken cancellation)
    {
        if (file.Length != spec.Bytes) throw new InvalidDataException($"Missing or incomplete {spec.Name} model.");
        var digest = Convert.ToHexString(await SHA256.HashDataAsync(file, cancellation).ConfigureAwait(false));
        if (!digest.Equals(spec.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{spec.Name} model integrity check failed. Download it again.");
    }

    // No automatic or partial model becomes usable. A previously valid model
    // remains in place if replacing it fails or the user cancels.
    public static async Task DownloadVerifiedAsync(HttpClient http, WhisperModelSpec spec, string destination,
        Func<long, long, Task> progress, CancellationToken cancellation)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var partial = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromMinutes(90));
        var stop = timeout.Token;
        try
        {
            using var response = await http.GetAsync(spec.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is long length && length != spec.Bytes)
                throw new InvalidDataException("The model server returned an unexpected file length.");
            await using (var source = await response.Content.ReadAsStreamAsync(stop).ConfigureAwait(false))
            await using (var target = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true))
            {
                var buffer = new byte[131072];
                long total = 0;
                var report = System.Diagnostics.Stopwatch.StartNew();
                while (true)
                {
                    var count = await source.ReadAsync(buffer, stop).ConfigureAwait(false);
                    if (count == 0) break;
                    total += count;
                    if (total > spec.Bytes) throw new InvalidDataException("Model download exceeded expected size.");
                    await target.WriteAsync(buffer.AsMemory(0, count), stop).ConfigureAwait(false);
                    if (report.ElapsedMilliseconds >= 500) { await progress(total, spec.Bytes).ConfigureAwait(false); report.Restart(); }
                }
                await progress(total, spec.Bytes).ConfigureAwait(false);
            }
            await VerifyAsync(partial, spec, stop).ConfigureAwait(false);
            stop.ThrowIfCancellationRequested();
            File.Move(partial, destination, overwrite: true);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new TimeoutException("Model download timed out. Try again.");
        }
        finally
        {
            try { if (File.Exists(partial)) File.Delete(partial); } catch (IOException) { }
        }
    }
}

internal interface IWhisperRecognition
{
    RecognitionAvailability Availability(WhisperModel model);
    string ModelDirectory { get; }
    bool WorkerRunning { get; }
    void Release();
    Task<IReadOnlyList<WhisperGpuDevice>> DetectGpusAsync(CancellationToken cancellation);
    Task DownloadAsync(WhisperModel model, Func<long, long, Task> progress, CancellationToken cancellation);
    Task<SpeechTranscript> TranscribeAsync(RecordedSpeech recording, string culture, RecognitionPreferences settings, CancellationToken cancellation);
}
