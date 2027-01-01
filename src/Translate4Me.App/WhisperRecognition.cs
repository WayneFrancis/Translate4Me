using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Globalization;
using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed record WhisperWorkerResponse(string Text, string Runtime, string? Error = null);
internal sealed class LocalWhisperRecognition(string modelDirectory) : IWhisperRecognition
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    public string ModelDirectory { get; } = modelDirectory;
    private string PathFor(WhisperModel model) => Path.Combine(ModelDirectory, WhisperModels.Get(model).FileName);

    public RecognitionAvailability Availability(WhisperModel model)
    {
        var spec = WhisperModels.Get(model);
        return WhisperModels.HasExpectedSize(PathFor(model), spec)
            ? new(true, $"Whisper {spec.Name} downloaded. Recognition runs locally (model verified at inference).")
            : new(false, $"Whisper {spec.Name} not downloaded or incomplete ({spec.Bytes / 1e9:0.00} GB). Select Download model.");
    }

    public Task DownloadAsync(WhisperModel model, Func<long, long, Task> progress, CancellationToken cancellation) =>
        WhisperModels.DownloadVerifiedAsync(Http, WhisperModels.Get(model), PathFor(model), progress, cancellation);

    public async Task<SpeechTranscript> TranscribeAsync(RecordedSpeech recording, string culture, RecognitionPreferences settings,
        CancellationToken cancellation)
    {
        if (recording.Peak < 0.003)
            return new("", 0, "Recording level is extremely low; Whisper was not run.");
        var lang = CultureInfo.GetCultureInfo(culture).TwoLetterISOLanguageName;
        var spec = WhisperModels.Get(settings.Model);
        var path = PathFor(settings.Model);
        if (!WhisperModels.HasExpectedSize(path, spec))
            throw new InvalidOperationException($"Download Whisper {spec.Name} first.");
        // Only the WAV bytes go over a local pipe. No phrase/expected answer is sent.
        var response = await WhisperWorkerProcess.RunAsync(path, settings.Model, lang, settings.UseGpu, settings.GpuDevice,
            recording.Wave, cancellation).ConfigureAwait(false);
        if (response.Error is null)
            return new(response.Text, 0, $"Whisper {spec.Name} · {response.Runtime}");
        if (!settings.UseGpu) throw new InvalidOperationException(response.Error);
        cancellation.ThrowIfCancellationRequested();
        var fallback = await WhisperWorkerProcess.RunAsync(path, settings.Model, lang, false, 0, recording.Wave, cancellation)
            .ConfigureAwait(false);
        if (fallback.Error is not null)
            throw new InvalidOperationException($"GPU/automatic: {response.Error} | CPU: {fallback.Error}");
        return new(fallback.Text, 0, $"Whisper {spec.Name} · CPU retry (automatic/GPU attempt failed: {response.Error})");
    }
}

internal static class WhisperWorkerProcess
{
    internal const string ResultPrefix = "T4M_WHISPER_RESULT:";
    internal const string WorkerFlag = "--whisper-worker";

    private static ProcessStartInfo StartInfo()
    {
        var appHost = Path.Combine(AppContext.BaseDirectory, "Translate4Me.App.exe");
        var info = new ProcessStartInfo
        {
            FileName = File.Exists(appHost) ? appHost : "dotnet",
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        if (!File.Exists(appHost)) info.ArgumentList.Add(typeof(Program).Assembly.Location);
        info.ArgumentList.Add(WorkerFlag);
        return info;
    }

    public static Task<WhisperWorkerResponse> RunAsync(string path, WhisperModel model, string language, bool useGpu, int gpuDevice,
        byte[] wave, CancellationToken cancellation)
    {
        var info = StartInfo();
        info.ArgumentList.Add(path);
        info.ArgumentList.Add(model.ToString());
        info.ArgumentList.Add(language);
        info.ArgumentList.Add(useGpu ? "gpu" : "cpu");
        info.ArgumentList.Add(gpuDevice.ToString(CultureInfo.InvariantCulture));
        return ExecuteAsync(info, wave, cancellation);
    }

    // The test uses the built app executable and a handshake that needs no real model.
    internal static Task<WhisperWorkerResponse> ProbeAsync(string appHost, CancellationToken cancellation)
    {
        var info = StartInfo();
        info.FileName = appHost;
        info.ArgumentList.Clear();
        info.ArgumentList.Add(WorkerFlag);
        info.ArgumentList.Add("--probe");
        return ExecuteAsync(info, [], cancellation);
    }

    private static async Task<WhisperWorkerResponse> ExecuteAsync(ProcessStartInfo info, byte[] wave, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromMinutes(4));
        var stop = timeout.Token;
        using var process = new Process { StartInfo = info };
        try
        {
            stop.ThrowIfCancellationRequested();
            if (!process.Start()) return new("", "", "Whisper worker could not start.");
            using var killOnCancel = stop.Register(() =>
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            });
            var stdout = process.StandardOutput.ReadToEndAsync(stop);
            var stderr = process.StandardError.ReadToEndAsync(stop);
            try
            {
                try { await process.StandardInput.BaseStream.WriteAsync(wave, stop).ConfigureAwait(false); }
                catch (IOException) { /* Worker may have rejected setup before consuming audio. Read its error. */ }
                finally { process.StandardInput.Close(); }
                await process.WaitForExitAsync(stop).ConfigureAwait(false);
                stop.ThrowIfCancellationRequested();
                var output = await stdout.ConfigureAwait(false);
                var error = await stderr.ConfigureAwait(false);
                var line = output.Split('\n').LastOrDefault(s => s.StartsWith(ResultPrefix, StringComparison.Ordinal));
                if (line is not null)
                {
                    var result = JsonSerializer.Deserialize<WhisperWorkerResponse>(line[ResultPrefix.Length..].TrimEnd('\r'));
                    if (result is not null) return result;
                }
                var diagnostic = string.IsNullOrWhiteSpace(error) ? output : error;
                if (diagnostic.Length > 500) diagnostic = diagnostic[^500..];
                return new("", "", $"Whisper worker exited ({process.ExitCode}) without a result. {diagnostic.Trim()}");
            }
            finally
            {
                if (!process.HasExited)
                {
                    try { process.Kill(entireProcessTree: true); await process.WaitForExitAsync().ConfigureAwait(false); }
                    catch (InvalidOperationException) { }
                }
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return new("", "", "Whisper recognition timed out (4 minutes). Try a smaller model or GPU acceleration.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new("", "", $"Whisper worker unavailable: {ex.Message}");
        }
    }
}
