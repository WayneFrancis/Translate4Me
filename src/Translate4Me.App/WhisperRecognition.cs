using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Globalization;
using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed record WhisperGpuDevice(int Index, string Name)
{
    public override string ToString() => $"{Index}: {Name}";
}
internal sealed record WhisperWorkerResponse(string Text, string Runtime, string? Error = null,
    bool ModelReused = false, long VerifyMs = 0, long LoadMs = 0, long ProcessorMs = 0, long InferenceMs = 0,
    int ProcessId = 0, int RequestNumber = 0, WhisperGpuDevice[]? Devices = null, bool CanRetryCpu = true);

internal sealed class LocalWhisperRecognition(string modelDirectory) : IWhisperRecognition
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private readonly object _gate = new();
    private readonly SemaphoreSlim _serial = new(1, 1);
    private WhisperWorkerSession? _session;
    private SessionKey? _key;
    private string? _fallbackReason;
    private WhisperGpuDevice[] _devices = [];
    private sealed record SessionKey(string Path, WhisperModel Model, bool UseGpu, int Device, DateTime LastModified);
    public string ModelDirectory { get; } = modelDirectory;
    private string PathFor(WhisperModel model) => Path.Combine(ModelDirectory, WhisperModels.Get(model).FileName);
    public bool WorkerRunning { get { lock (_gate) return _session?.IsAlive == true; } }

    public RecognitionAvailability Availability(WhisperModel model)
    {
        var spec = WhisperModels.Get(model);
        return WhisperModels.HasExpectedSize(PathFor(model), spec)
            ? new(true, $"Whisper {spec.Name} downloaded. " + (WorkerRunning ? "Local worker running." : "Model verified and loaded on first check."))
            : new(false, $"Whisper {spec.Name} not downloaded or incomplete ({spec.Bytes / 1e9:0.00} GB). Select Download / repair.");
    }

    public Task DownloadAsync(WhisperModel model, Func<long, long, Task> progress, CancellationToken cancellation)
    {
        Release();
        return WhisperModels.DownloadVerifiedAsync(Http, WhisperModels.Get(model), PathFor(model), progress, cancellation);
    }

    public async Task<IReadOnlyList<WhisperGpuDevice>> DetectGpusAsync(CancellationToken cancellation)
    {
        // Probe in a separate process: a bad driver must not crash or change the running recognizer.
        using var probe = WhisperWorkerProcess.Start(["--devices"]);
        var response = await probe.RequestAsync("en", [1], cancellation, TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        if (response.Error is not null)
            throw new InvalidOperationException($"Vulkan device discovery failed: {response.Error} Manual Vulkan indices remain available; CPU mode also works.");
        lock (_gate) _devices = response.Devices ?? [];
        return response.Devices ?? [];
    }

    public void Release()
    {
        lock (_gate) ReleaseLocked();
    }

    private void ReleaseLocked()
    {
        _session?.Dispose();
        _session = null;
        _key = null;
        _fallbackReason = null;
    }

    private WhisperWorkerSession GetSession(SessionKey key, bool forceCpu, CancellationToken cancellation, string? fallbackReason = null)
    {
        lock (_gate)
        {
            cancellation.ThrowIfCancellationRequested();
            if (_session?.IsAlive == true && _key == key && !forceCpu) return _session;
            ReleaseLocked();
            _session = WhisperWorkerProcess.Start([key.Path, key.Model.ToString(), key.UseGpu && !forceCpu ? "gpu" : "cpu",
                (forceCpu ? 0 : key.Device).ToString(CultureInfo.InvariantCulture)]);
            _key = key;
            _fallbackReason = fallbackReason;
            return _session;
        }
    }

    private void Drop(WhisperWorkerSession session)
    {
        lock (_gate)
            if (ReferenceEquals(session, _session)) ReleaseLocked();
    }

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
        var key = new SessionKey(path, settings.Model, settings.UseGpu, settings.UseGpu ? settings.GpuDevice : 0, File.GetLastWriteTimeUtc(path));
        await _serial.WaitAsync(cancellation).ConfigureAwait(false);
        WhisperWorkerSession? session = null;
        try
        {
            session = GetSession(key, false, cancellation);
            // Only the WAV and recognition language go over the local pipe.
            var response = await session.RequestAsync(lang, recording.Wave, cancellation).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            if (response.Error is not null)
            {
                string error = response.Error;
                string? previousFallback;
                lock (_gate) previousFallback = _fallbackReason;
                Drop(session);
                if (!settings.UseGpu || !response.CanRetryCpu || previousFallback is not null)
                    throw new InvalidOperationException(error);
                session = GetSession(key, true, cancellation, error);
                response = await session.RequestAsync(lang, recording.Wave, cancellation).ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();
                if (response.Error is not null)
                    throw new InvalidOperationException($"GPU/automatic: {error} | CPU: {response.Error}");
            }
            string? fallback;
            string? name;
            lock (_gate)
            {
                fallback = _fallbackReason;
                name = _devices.FirstOrDefault(d => d.Index == settings.GpuDevice)?.Name;
            }
            var detail = $"Whisper {spec.Name} · {response.Runtime}";
            if (settings.UseGpu && response.Runtime.Contains("Vulkan", StringComparison.OrdinalIgnoreCase))
                detail += $" (GPU requested: {name ?? $"device {settings.GpuDevice}"}, Vulkan index {settings.GpuDevice})";
            if (fallback is not null) detail += $" · CPU retry session (GPU attempt failed: {fallback})";
            detail += Environment.NewLine + (response.ModelReused
                ? "Model: reused (no reload or verification)"
                : $"Model: verified {Seconds(response.VerifyMs)} · loaded {Seconds(response.LoadMs)}");
            detail += $" · processor setup {Seconds(response.ProcessorMs)} · inference {Seconds(response.InferenceMs)}";
            return new(response.Text, 0, detail);
        }
        catch
        {
            if (session is not null) Drop(session);
            throw;
        }
        finally { _serial.Release(); }
    }

    private static string Seconds(long ms) => $"{ms / 1000.0:0.000}s";
}

internal static class WhisperWorkerProcess
{
    internal const string ResultPrefix = "T4M_WHISPER_RESULT:";
    internal const string WorkerFlag = "--whisper-worker";
    internal const int MaxWaveBytes = 650000;
    internal const int HeaderBytes = 6;

    internal static WhisperWorkerSession Start(string[] args, string? appHost = null)
    {
        appHost ??= Path.Combine(AppContext.BaseDirectory, "Translate4Me.App.exe");
        var hasHost = File.Exists(appHost);
        var info = new ProcessStartInfo
        {
            FileName = hasHost ? appHost : "dotnet",
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        if (!hasHost) info.ArgumentList.Add(typeof(Program).Assembly.Location);
        info.ArgumentList.Add(WorkerFlag);
        foreach (var arg in args) info.ArgumentList.Add(arg);
        return new(info);
    }

    internal static async Task<WhisperWorkerResponse> ProbeAsync(string appHost, CancellationToken cancellation)
    {
        using var session = Start(["--probe"], appHost);
        return await session.RequestAsync("en", [1], cancellation).ConfigureAwait(false);
    }

    internal static byte[] Header(string language, int waveLength)
    {
        if (language.Length != 2 || language.Any(c => c is < 'a' or > 'z') || waveLength is < 1 or > MaxWaveBytes)
            throw new ArgumentException("Invalid language or recording length.");
        var header = new byte[HeaderBytes];
        BinaryPrimitives.WriteInt32LittleEndian(header, waveLength);
        header[4] = (byte)language[0];
        header[5] = (byte)language[1];
        return header;
    }
}

// The session owns exactly one process, one sequential request stream and a bounded stderr tail.
// Cancellation kills this process because native inference cannot reliably be interrupted.
internal sealed class WhisperWorkerSession : IDisposable
{
    private readonly Process _process;
    private readonly Stream _input;
    private readonly StreamReader _output;
    private readonly StreamReader _error;
    private readonly object _lifecycle = new();
    private readonly object _diagnostics = new();
    private string _tail = "";
    private bool _disposed;
    private readonly SemaphoreSlim _requests = new(1, 1);

    public WhisperWorkerSession(ProcessStartInfo info)
    {
        _process = new Process { StartInfo = info };
        try
        {
            if (!_process.Start()) throw new InvalidOperationException("Whisper worker could not start.");
            _input = _process.StandardInput.BaseStream;
            _output = _process.StandardOutput;
            _error = _process.StandardError;
            _ = DrainErrorsAsync(_error);
        }
        catch
        {
            try { if (!_process.HasExited) _process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            _process.Dispose();
            throw;
        }
    }

    public bool IsAlive
    {
        get { lock (_lifecycle) return !_disposed && !_process.HasExited; }
    }

    private async Task DrainErrorsAsync(StreamReader reader)
    {
        try
        {
            var buffer = new char[512];
            while (true)
            {
                int length = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false);
                if (length == 0) break;
                lock (_diagnostics)
                {
                    _tail += new string(buffer, 0, length);
                    if (_tail.Length > 1000) _tail = _tail[^1000..];
                }
            }
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
    }

    private void Kill()
    {
        lock (_lifecycle)
        {
            if (_disposed) return;
            try { if (!_process.HasExited) _process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }

    public async Task<WhisperWorkerResponse> RequestAsync(string language, byte[] wave, CancellationToken cancellation, TimeSpan? limit = null)
    {
        await _requests.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(limit ?? TimeSpan.FromMinutes(4));
            var stop = timeout.Token;
            using var killOnCancel = stop.Register(Kill);
            try
            {
                stop.ThrowIfCancellationRequested();
                var header = WhisperWorkerProcess.Header(language, wave.Length);
                await _input.WriteAsync(header, stop).ConfigureAwait(false);
                await _input.WriteAsync(wave, stop).ConfigureAwait(false);
                await _input.FlushAsync(stop).ConfigureAwait(false);
                while (await _output.ReadLineAsync(stop).ConfigureAwait(false) is { } line)
                {
                    stop.ThrowIfCancellationRequested();
                    if (!line.StartsWith(WhisperWorkerProcess.ResultPrefix, StringComparison.Ordinal)) continue;
                    return JsonSerializer.Deserialize<WhisperWorkerResponse>(line[WhisperWorkerProcess.ResultPrefix.Length..])
                        ?? throw new InvalidDataException("Empty Whisper worker response.");
                }
                stop.ThrowIfCancellationRequested();
                string diagnostic;
                lock (_diagnostics) diagnostic = _tail.Trim();
                Kill();
                return new("", "", $"Whisper worker exited without a result. {diagnostic}");
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                Kill();
                return new("", "", "Whisper worker timed out. Try a smaller model or CPU mode.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Kill();
                cancellation.ThrowIfCancellationRequested();
                return new("", "", $"Whisper worker unavailable: {ex.Message}");
            }
        }
        finally { _requests.Release(); }
    }

    private static void ClosePipe(IDisposable pipe)
    {
        try { pipe.Dispose(); }
        catch (IOException) { }
        catch (InvalidOperationException) { }
    }

    public void Dispose()
    {
        lock (_lifecycle)
        {
            if (_disposed) return;
            Kill();
            try { _process.WaitForExit(2000); }
            catch (InvalidOperationException) { }
            _disposed = true;
            ClosePipe(_input);
            ClosePipe(_output);
            ClosePipe(_error);
            _process.Dispose();
        }
    }
}
