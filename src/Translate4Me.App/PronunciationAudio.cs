using NAudio.Wave;

namespace Translate4Me.App;

internal sealed record Microphone(int Number, string Name)
{
    public override string ToString() => Name;
}
internal sealed record RecordedSpeech(byte[] Wave, TimeSpan Duration, double Peak);
internal interface IPronunciationAudio
{
    IReadOnlyList<Microphone> Microphones();
    // Cancellation requests a graceful end to capture so the completed clip can be replayed.
    Task<RecordedSpeech> RecordAsync(int deviceNumber, CancellationToken stop);
    Task PlayAsync(RecordedSpeech recording, CancellationToken stop);
}

internal sealed class WindowsPronunciationAudio : IPronunciationAudio
{
    public const int MaximumSeconds = 20;
    private const int SampleRate = 16000;
    private const int BytesPerSecond = SampleRate * 2;

    public IReadOnlyList<Microphone> Microphones()
    {
        var count = WaveInEvent.DeviceCount;
        if (count == 0) return [];
        var devices = new List<Microphone> { new(-1, "Windows default microphone") };
        for (int i = 0; i < count; i++)
            devices.Add(new(i, WaveInEvent.GetCapabilities(i).ProductName));
        return devices;
    }

    // Run device callbacks away from WinForms, so stopping or closing a form
    // cannot block an audio callback waiting on the UI thread.
    public Task<RecordedSpeech> RecordAsync(int deviceNumber, CancellationToken stop) => Task.Run(async () =>
    {
        stop.ThrowIfCancellationRequested();
        using var pcm = new MemoryStream();
        using var input = new WaveInEvent
        {
            DeviceNumber = deviceNumber,
            WaveFormat = new WaveFormat(SampleRate, 16, 1),
            BufferMilliseconds = 100
        };
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        input.DataAvailable += (_, e) =>
        {
            int remaining = MaximumSeconds * BytesPerSecond - (int)pcm.Length;
            int count = Math.Min(remaining, e.BytesRecorded);
            if (count > 0) pcm.Write(e.Buffer, 0, count);
        };
        input.RecordingStopped += (_, e) =>
        {
            if (e.Exception is not null) completion.TrySetException(e.Exception);
            else completion.TrySetResult();
        };
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(stop);
        input.StartRecording();
        using var registration = timer.Token.Register(() =>
        {
            try { input.StopRecording(); }
            catch (Exception ex) { completion.TrySetException(ex); }
        });
        timer.CancelAfter(TimeSpan.FromSeconds(MaximumSeconds));
        try { await completion.Task.WaitAsync(TimeSpan.FromSeconds(MaximumSeconds + 5)).ConfigureAwait(false); }
        finally { if (!completion.Task.IsCompleted) timer.Cancel(); }

        return CreateRecording(pcm.ToArray());
    });

    // Kept separate from device capture so the WAV can be verified on hardware-free CI.
    internal static RecordedSpeech CreateRecording(byte[] bytes, double minimumSeconds = .25)
    {
        if (bytes.Length < BytesPerSecond * minimumSeconds)
            throw new InvalidOperationException(minimumSeconds >= .25 ? "Recording is too short. Hold the phrase for at least a quarter of a second." : "Reference audio is too short.");
        if (bytes.Length > MaximumSeconds * BytesPerSecond || bytes.Length % 2 != 0)
            throw new InvalidDataException("Invalid PCM recording length.");
        var duration = TimeSpan.FromSeconds((double)bytes.Length / BytesPerSecond);
        int peak = 0;
        for (int i = 0; i + 1 < bytes.Length; i += 2)
            peak = Math.Max(peak, Math.Abs((int)(short)(bytes[i] | (bytes[i + 1] << 8))));
        using var wave = new MemoryStream();
        using (var writer = new WaveFileWriter(wave, new WaveFormat(SampleRate, 16, 1))) writer.Write(bytes, 0, bytes.Length);
        return new RecordedSpeech(wave.ToArray(), duration, peak / 32768.0);
    }

    public Task PlayAsync(RecordedSpeech recording, CancellationToken stop) => Task.Run(async () =>
    {
        stop.ThrowIfCancellationRequested();
        using var stream = new MemoryStream(recording.Wave, writable: false);
        using var wave = new WaveFileReader(stream);
        using var output = new WaveOutEvent();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        output.PlaybackStopped += (_, e) =>
        {
            if (e.Exception is not null) completion.TrySetException(e.Exception);
            else completion.TrySetResult();
        };
        output.Init(wave);
        output.Play();
        using var registration = stop.Register(() =>
        {
            try { output.Stop(); }
            catch (Exception ex) { completion.TrySetException(ex); }
        });
        try { await completion.Task.WaitAsync(recording.Duration + TimeSpan.FromSeconds(5)).ConfigureAwait(false); }
        finally { output.Stop(); }
    });
}
