namespace Translate4Me.Core;

public enum VowelRole { FrontUnrounded, FrontRounded, BackRounded }
public sealed record VowelContrastPoint(SoundTarget Target, double F1Hz, double F2Hz, int Recordings, double F2RangeHz);

// Only within-speaker, independent recording measurements. A target is a cue,
// not a detected phoneme. Retain three recent reliable measurements per target
// for the current drill; never persist any audio or resonance history.
public sealed class VowelContrastSession
{
    private sealed record Trial(long RecordingId, VowelEstimate Estimate);
    private readonly Dictionary<string, List<Trial>> _trials = new(StringComparer.Ordinal);
    private string? _groupId;
    public void Reset(SoundDrill? drill)
    {
        _groupId = drill?.Id;
        _trials.Clear();
    }

    public void Record(SoundDrill drill, SoundTarget target, long recordingId, VowelEstimate? estimate)
    {
        if (_groupId != drill.Id) Reset(drill);
        if (!target.EstimateVowel || !drill.Targets.Any(t => t.Id == target.Id) ||
            estimate is not { Frames: >= 4, F1Hz: >= 180 and <= 1100, F2Hz: >= 650 and <= 3450 } ||
            !double.IsFinite(estimate.F1Hz) || !double.IsFinite(estimate.F2Hz) || estimate.F2Hz - estimate.F1Hz < 200)
            return;
        if (!_trials.TryGetValue(target.Id, out var items)) _trials[target.Id] = items = [];
        if (items.Any(t => t.RecordingId == recordingId)) return;
        items.Add(new(recordingId, estimate));
        if (items.Count > 3) items.RemoveAt(0);
    }

    public IReadOnlyList<VowelContrastPoint> Points(SoundDrill? drill)
    {
        if (drill is null || drill.Id != _groupId) return [];
        return drill.Targets.Where(t => _trials.TryGetValue(t.Id, out var v) && v.Count > 0).Select(t =>
        {
            var values = _trials[t.Id].Select(v => v.Estimate).ToArray();
            return new VowelContrastPoint(t, AcousticAnalysis.Median(values.Select(v => v.F1Hz)),
                AcousticAnalysis.Median(values.Select(v => v.F2Hz)), values.Length, values.Max(v => v.F2Hz) - values.Min(v => v.F2Hz));
        }).ToArray();
    }

    public string Suggestion(SoundDrill? drill)
    {
        if (drill?.Targets.Any(t => t.EstimateVowel) != true) return "Choose a rounded-vowel drill to build a personal vowel map.";
        var points = Points(drill);
        var front = points.FirstOrDefault(v => v.Target.Role == VowelRole.FrontRounded);
        var back = points.FirstOrDefault(v => v.Target.Role == VowelRole.BackRounded);
        if (front is not { Recordings: >= 2 } || back is not { Recordings: >= 2 })
            return "Make at least two separate reliable recordings of both the front-rounded and back-rounded targets. Rechecking one recording does not count twice.";
        if (front.F2RangeHz > 350 || back.F2RangeHz > 350)
            return "Second-resonance estimates vary between your takes. Try steadier vowels and clearer recordings before comparing them.";
        double difference = front.F2Hz - back.F2Hz;
        string name = front.Target.Display, other = back.Target.Display;
        if (difference < -180)
            return $"Your recordings prompted by {name} have a lower estimated F2 than those prompted by {other}. Listen again; try keeping your tongue forward for the front-rounded vowel while maintaining lip rounding. Re-record to check the contrast.";
        if (difference < 180)
            return $"Your recordings prompted by {name} and {other} have similar estimated F2 values. Try a more distinct forward tongue position for the front-rounded vowel and compare again. This may also reflect measurement uncertainty.";
        return $"Your recordings prompted by {name} have a higher estimated F2 than {other}. That direction is broadly consistent with the intended front/back contrast; it does not establish that either vowel was correct.";
    }
}
