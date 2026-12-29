using System.Globalization;
using System.Speech.Synthesis;

namespace Translate4Me.App;

internal sealed class WindowsSpeech : IDisposable
{
    private SpeechSynthesizer? _synth;
    public string Play(string text, string culture, bool slow)
    {
        _synth ??= new SpeechSynthesizer();
        _synth.SpeakAsyncCancelAll();
        var requested = CultureInfo.GetCultureInfo(culture);
        var voices = _synth.GetInstalledVoices().Where(v => v.Enabled)
            .Select(v => v.VoiceInfo).ToArray();
        var voice = voices.FirstOrDefault(v => v.Culture.Name == requested.Name)
            ?? voices.FirstOrDefault(v => v.Culture.TwoLetterISOLanguageName == requested.TwoLetterISOLanguageName);
        if (voice is null) throw new InvalidOperationException(
            $"No installed desktop speech voice for {requested.DisplayName}. Install a compatible Windows speech voice or use Google playback.");
        _synth.SelectVoice(voice.Name);
        _synth.Rate = slow ? -4 : 0;
        _synth.SpeakAsync(text);
        return $"Playing {voice.Name} ({voice.Culture.Name})" + (slow ? " slowly." : ".");
    }
    public void Stop() => _synth?.SpeakAsyncCancelAll();
    public void Dispose() => _synth?.Dispose();
}
