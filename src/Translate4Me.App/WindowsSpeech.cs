using System.Speech.Synthesis;
using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed class WindowsSpeech : IDisposable
{
    private SpeechSynthesizer? _synth;
    private string? _lastVoice;
    private SpeechSynthesizer Synth => _synth ??= new SpeechSynthesizer();

    public IReadOnlyList<VoiceDescriptor> GetVoices(bool refresh = false)
    {
        // Recreate the synthesizer on demand so voices installed while the app
        // was running can be discovered again.
        if (refresh)
        {
            Stop();
            _synth?.Dispose();
            _synth = null;
        }
        return DescribeVoices(Synth);
    }

    internal static IReadOnlyList<VoiceDescriptor> DescribeVoices(SpeechSynthesizer synth) =>
        synth.GetInstalledVoices().Where(v => v.Enabled)
            .Select(v => new VoiceDescriptor(v.VoiceInfo.Name, v.VoiceInfo.Culture.Name, v.VoiceInfo.Gender switch
            {
                VoiceGender.Male => SpeakerGender.Male,
                VoiceGender.Female => SpeakerGender.Female,
                VoiceGender.Neutral => SpeakerGender.Neutral,
                _ => SpeakerGender.Unknown
            })).ToArray();

    public string Play(string text, string culture, bool slow, SpeechPreference preference)
    {
        var voices = GetVoices();
        var voice = VoiceSelector.Choose(voices, culture, preference, _lastVoice);
        Synth.SpeakAsyncCancelAll();
        Synth.SelectVoice(voice.Name);
        Synth.Rate = slow ? preference.SlowRate : preference.NormalRate;
        Synth.SetOutputToDefaultAudioDevice();
        Synth.SpeakAsync(text);
        _lastVoice = voice.Name;
        return $"Playing {voice.Name} ({voice.Culture}) · rate {Synth.Rate}.";
    }
    public void Stop() => _synth?.SpeakAsyncCancelAll();
    public void Dispose() => _synth?.Dispose();
}
