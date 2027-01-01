using System.Buffers.Binary;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using NAudio.Wave;
using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed record ReferenceSample(RecordedSpeech Audio, string VoiceName, int Rate);
internal interface IPronunciationReference
{
    Task<ReferenceSample> CreateAsync(string text, string culture, SpeechPreference preference, CancellationToken cancellation);
}

// Synthesize to a local memory stream in the same PCM format as the microphone.
// The clip we analyse is exactly the clip that Listen reference plays.
internal sealed class WindowsPronunciationReference : IPronunciationReference
{
    public Task<ReferenceSample> CreateAsync(string text, string culture, SpeechPreference preference, CancellationToken cancellation) =>
        Task.Run(async () =>
        {
            cancellation.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(text) || text.Length > 500)
                throw new ArgumentException("Reference text must be a short phrase.");
            using var raw = new MemoryStream();
            using var synth = new SpeechSynthesizer();
            var voice = VoiceSelector.Choose(WindowsSpeech.DescribeVoices(synth), culture, preference);
            synth.SelectVoice(voice.Name);
            synth.Rate = preference.NormalRate;
            synth.SetOutputToAudioStream(raw, new SpeechAudioFormatInfo(AcousticAnalysis.SampleRate,
                AudioBitsPerSample.Sixteen, AudioChannel.Mono));
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            synth.SpeakCompleted += (_, e) =>
            {
                if (e.Error is not null) completion.TrySetException(e.Error);
                else if (e.Cancelled) completion.TrySetCanceled();
                else completion.TrySetResult();
            };
            synth.SpeakAsync(text);
            using var cancel = cancellation.Register(() =>
            {
                try { synth.SpeakAsyncCancelAll(); }
                catch (InvalidOperationException) { }
            });
            try
            {
                await completion.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellation).ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();
                synth.SetOutputToNull();
                return new ReferenceSample(WindowsPronunciationAudio.CreateRecording(raw.ToArray(), .05), voice.Name, preference.NormalRate);
            }
            finally
            {
                if (!completion.Task.IsCompleted)
                {
                    try { synth.SpeakAsyncCancelAll(); }
                    catch (InvalidOperationException) { }
                }
            }
        }, cancellation);
}

internal static class AcousticAudio
{
    public static Task<AcousticProfile> AnalyzeAsync(RecordedSpeech recording, bool estimateVowel, CancellationToken cancellation) =>
        Task.Run(() =>
        {
            cancellation.ThrowIfCancellationRequested();
            using var memory = new MemoryStream(recording.Wave, writable: false);
            using var reader = new WaveFileReader(memory);
            var format = reader.WaveFormat;
            if (format.Encoding != WaveFormatEncoding.Pcm || format.SampleRate != AcousticAnalysis.SampleRate ||
                format.Channels != 1 || format.BitsPerSample != 16 || reader.Length is < 2 or > AcousticAnalysis.MaxSamples * 2 ||
                reader.Length % 2 != 0)
                throw new InvalidDataException("Acoustic analysis requires a bounded mono 16-bit PCM WAV at 16 kHz.");
            var bytes = new byte[(int)reader.Length];
            reader.ReadExactly(bytes);
            var samples = new float[bytes.Length / 2];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i * 2, 2)) / 32768f;
            return AcousticAnalysis.Analyze(samples, estimateVowel, cancellation);
        }, cancellation);
}

internal static class AcousticFeedback
{
    public static string Describe(SoundTarget target, AcousticProfile learner, AcousticProfile? reference, string? referenceIssue)
    {
        var lines = new List<string>();
        if (learner.Peak >= .99) lines.Add("Recording reaches full scale; distortion may make the analysis unreliable.");
        else if (learner.Peak < .05) lines.Add("Recording is quiet. Move closer to the microphone if pitch is missing.");
        if (!learner.HasActiveAudio)
        {
            lines.Add("No sustained audio above the energy gate. Record again and check your microphone.");
            return string.Join(Environment.NewLine, lines);
        }
        lines.Add($"Your active audio: {learner.ActiveSeconds:0.00}s ({learner.DurationSeconds:0.00}s recorded). " +
            $"Internal quiet gaps ≥120ms: {learner.Pauses}.");
        if (reference?.HasActiveAudio == true)
        {
            lines.Add($"Reference active audio: {reference.ActiveSeconds:0.00}s. Your span is {learner.ActiveSeconds / reference.ActiveSeconds:0.00}× the reference. " +
                "This is timing feedback, not a fluency score.");
        }
        else if (referenceIssue is not null)
            lines.Add("Reference unavailable: " + referenceIssue + " Showing your recording only.");
        else lines.Add("Reference has no sustained audio above the gate.");

        if (learner.MedianPitchHz is { } median)
        {
            lines.Add($"Your estimated median pitch {median:0} Hz; middle 80% span {learner.PitchSpanSemitones:0.0} semitones. " +
                $"Voiced estimates in {learner.VoicedFraction:P0} of the active span.");
            if (reference?.MedianPitchHz is { } refMedian)
                lines.Add($"Reference median pitch {refMedian:0} Hz. Pitch traces are centred on each speaker's own median; don't imitate absolute pitch.");
            if (learner.VoicedFraction < .35) lines.Add("Pitch coverage is low; noise, quiet audio and unvoiced consonants can cause gaps.");
        }
        else lines.Add("No reliable pitch track. Try a clearer recording or sustain the vowel; don't force your voice.");

        if (target.Tone is { } tone)
        {
            string expected = tone switch
            {
                MandarinTone.First => "relatively level",
                MandarinTone.Second => "rising",
                MandarinTone.Third => "low, often dipping and rising in isolation",
                _ => "falling"
            };
            lines.Add($"Isolated tone {((int)tone)} target: {expected}.");
            if (learner.Contour is { } contour && learner.VoicedFraction >= .4)
            {
                lines.Add($"Observed pitch shape: {contour.Shape.ToString().ToLowerInvariant()}; early-to-late {contour.EarlyToLateSemitones:+0.0;-0.0;0.0} semitones.");
                bool agrees = (tone, contour.Shape) is (MandarinTone.First, PitchShape.Level) or
                    (MandarinTone.Second, PitchShape.Rising) or (MandarinTone.Third, PitchShape.Dipping) or
                    (MandarinTone.Fourth, PitchShape.Falling);
                lines.Add(agrees ? "The broad contour resembles the isolated target. This is not a tone accuracy score."
                    : "The estimated contour is not a clear example of the target shape. Replay the reference and try again; pitch tracking may be imperfect.");
                if (tone == MandarinTone.Third)
                    lines.Add("A low or falling third tone without a full rise can be normal in connected speech. Relative pitch alone cannot establish a low register.");
            }
            else lines.Add("Not enough reliable voiced pitch to describe a tone contour. Try one relaxed isolated syllable.");
        }
        if (target.EstimateVowel)
        {
            if (learner.Vowel is { } vowel)
                lines.Add($"Exploratory vowel resonance estimates (F1/F2): {vowel.F1Hz:0}/{vowel.F2Hz:0} Hz, {vowel.Frames} stable frames.");
            else lines.Add("Vowel resonance estimate withheld: the voiced centre did not provide enough stable spectral peaks.");
            if (reference?.Vowel is { } refVowel)
                lines.Add($"Reference F1/F2: {refVowel.F1Hz:0}/{refVowel.F2Hz:0} Hz. Compare your own repeated vowels; speaker anatomy and recording affect these values.");
            lines.Add("F1/F2 estimates are approximate resonances, not detected phonemes or mouth-position measurements.");
        }
        lines.Add("Pitch and energy use each clip's active span, not word or phoneme alignment. TTS is one reference voice, not an accent standard.");
        return string.Join(Environment.NewLine, lines);
    }
}
