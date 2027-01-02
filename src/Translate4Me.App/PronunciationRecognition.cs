using System.Speech.Recognition;

namespace Translate4Me.App;

internal sealed record RecognitionAvailability(bool Available, string Message);
internal sealed record SpeechTranscript(string Text, int RejectedSegments, string? Detail = null);

internal interface IPronunciationRecognizer
{
    RecognitionAvailability Availability(string culture);
    Task<SpeechTranscript> TranscribeAsync(RecordedSpeech recording, string culture, CancellationToken cancellation);
}

internal sealed class WindowsPronunciationRecognizer : IPronunciationRecognizer
{
    public RecognitionAvailability Availability(string culture)
    {
        try
        {
            var installed = SpeechRecognitionEngine.InstalledRecognizers();
            var match = installed.FirstOrDefault(r => r.Culture.Name.Equals(culture, StringComparison.OrdinalIgnoreCase));
            return match is not null
                ? new(true, $"Local recognizer: {match.Name} ({culture}).")
                : new(false, $"No desktop recognizer for {culture}. Recording and playback still work. " +
                    "Install the matching Windows speech capability, then refresh. Installed: " +
                    (installed.Count == 0 ? "none" : string.Join(", ", installed.Select(r => r.Culture.Name).Distinct())) + ".");
        }
        catch (Exception ex) { return new(false, "Speech recognition unavailable: " + ex.Message); }
    }

    public Task<SpeechTranscript> TranscribeAsync(RecordedSpeech recording, string culture, CancellationToken cancellation) =>
        Task.Run(async () =>
        {
            cancellation.ThrowIfCancellationRequested();
            // Never substitute a different language or use a grammar containing the answer.
            // Unconstrained dictation is imperfect, but does not coerce the expected phrase.
            var info = SpeechRecognitionEngine.InstalledRecognizers()
                .FirstOrDefault(r => r.Culture.Name.Equals(culture, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"No installed desktop speech recognizer for {culture}.");
            using var stream = new MemoryStream(recording.Wave, writable: false);
            using var engine = new SpeechRecognitionEngine(info);
            engine.LoadGrammar(new DictationGrammar());
            engine.SetInputToWaveStream(stream);
            var text = new List<string>();
            int rejected = 0;
            var completed = new TaskCompletionSource<SpeechTranscript>(TaskCreationOptions.RunContinuationsAsynchronously);
            engine.SpeechRecognized += (_, e) => text.Add(e.Result.Text);
            engine.SpeechRecognitionRejected += (_, _) => rejected++;
            engine.RecognizeCompleted += (_, e) =>
            {
                if (e.Error is not null) completed.TrySetException(e.Error);
                else if (e.Cancelled) completed.TrySetCanceled();
                else completed.TrySetResult(new(string.Join(" ", text), rejected));
            };
            cancellation.ThrowIfCancellationRequested();
            engine.RecognizeAsync(RecognizeMode.Multiple);
            try
            {
                return await completed.Task.WaitAsync(TimeSpan.FromSeconds(35), cancellation).ConfigureAwait(false);
            }
            finally
            {
                if (!completed.Task.IsCompleted)
                {
                    engine.RecognizeAsyncCancel();
                    // Let SAPI release the stream before disposing. Never block the UI.
                    try { await completed.Task.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false); }
                    catch { }
                }
            }
        });
}
