namespace Translate4Me.Core;

public sealed record AcousticFrame(double Seconds, double Rms, double? PitchHz);
public sealed record VowelEstimate(double F1Hz, double F2Hz, int Frames);
public enum PitchShape { Unclear, Level, Rising, Falling, Dipping, Other }
public sealed record PitchContour(PitchShape Shape, double EarlyToLateSemitones, double? EarlyToMiddleSemitones, double? MiddleToLateSemitones);

public sealed record AcousticProfile(double DurationSeconds, double StartSeconds, double EndSeconds,
    double Peak, double PeakRms, double EnergyThreshold, IReadOnlyList<AcousticFrame> Frames,
    double? MedianPitchHz, double? PitchSpanSemitones, double VoicedFraction, int Pauses,
    double LongestPauseSeconds, PitchContour? Contour, VowelEstimate? Vowel)
{
    public bool HasActiveAudio => EndSeconds > StartSeconds;
    public double ActiveSeconds => Math.Max(0, EndSeconds - StartSeconds);
    public double RelativePitch(double hertz) => MedianPitchHz is > 0 ? 12 * Math.Log2(hertz / MedianPitchHz.Value) : 0;
}

// Model-free, local signal measurements. No phone recognition/alignment or
// accent scoring is implied. Pitch tracking uses a bounded YIN-style normalized
// difference function (de Cheveigné & Kawahara, 2002), not Whisper tokens.
public static class AcousticAnalysis
{
    public const int SampleRate = 16000;
    public const int MaxSamples = SampleRate * 20;
    private const int PitchRate = 8000;
    private const int Hop = 80;
    private const int MinLag = 16; // 500 Hz
    private const int MaxLag = 145; // ~55 Hz
    private const int DifferenceSamples = 224;
    private const int Window = DifferenceSamples + MaxLag + 1;
    private const double PitchThreshold = .18;

    public static AcousticProfile Analyze(float[] mono16k, bool estimateVowel = false, CancellationToken cancellation = default)
    {
        if (mono16k.Length is < 1 or > MaxSamples || mono16k.Any(x => !float.IsFinite(x) || x is < -1 or > 1))
            throw new ArgumentException("Expected bounded, normalized 16 kHz mono PCM.");
        cancellation.ThrowIfCancellationRequested();
        var duration = mono16k.Length / (double)SampleRate;
        double peak = mono16k.Max(x => Math.Abs((double)x));
        // Low-pass before 2:1 decimation for pitch and LPC; calculate frame
        // energy on the original recording so breath/consonant noise is visible.
        var down = new double[mono16k.Length / 2];
        for (int i = 0; i < down.Length; i++)
        {
            int j = i * 2;
            down[i] = .25 * mono16k[Math.Max(0, j - 1)] + .5 * mono16k[j] + .25 * mono16k[Math.Min(j + 1, mono16k.Length - 1)];
        }

        var frames = new List<AcousticFrame>();
        for (int offset = 0; offset + Window <= down.Length; offset += Hop)
        {
            cancellation.ThrowIfCancellationRequested();
            int center = 2 * offset + Window;
            int first = Math.Max(0, center - 160), last = Math.Min(mono16k.Length, center + 160);
            double sum = 0, power = 0;
            for (int j = first; j < last; j++) { double v = mono16k[j]; sum += v; power += v * v; }
            double rms = Math.Sqrt(Math.Max(0, power / (last - first) - Math.Pow(sum / (last - first), 2)));
            frames.Add(new(center / (double)SampleRate, rms, null));
        }
        double peakRms = frames.Count == 0 ? 0 : frames.Max(f => f.Rms);
        double threshold = Math.Max(.0025, .035 * peakRms);
        // When there is a clearly quieter baseline, raise the gate above it.
        // Do not gate out a continuous vowel or a nearly constant signal.
        if (frames.Count > 10)
        {
            double floor = Quantile(frames.Select(f => f.Rms), .15);
            if (floor < peakRms * .2) threshold = Math.Max(threshold, floor * 2.5);
        }
        var active = frames.Select(f => peakRms >= .004 && f.Rms >= threshold).ToArray();
        // Ignore one-frame transients as timing boundaries.
        int firstActive = -1, lastActive = -1;
        for (int i = 0; i + 2 < active.Length; i++)
            if (active[i] && active[i + 1] && active[i + 2])
            {
                if (firstActive < 0) firstActive = i;
                lastActive = i + 2;
            }
        if (firstActive < 0)
            return new(duration, 0, 0, peak, peakRms, threshold, frames, null, null, 0, 0, 0, null, null);

        // Estimate pitch only on energy-gated frames; reject weak periodicity.
        var raw = new double?[frames.Count];
        var difference = new double[MaxLag + 1];
        for (int i = firstActive; i <= lastActive; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            if (active[i]) raw[i] = EstimatePitch(down, i * Hop, difference);
        }
        for (int i = firstActive; i <= lastActive; i++)
        {
            if (raw[i] is not { } pitch) continue;
            // Median smooth isolated octave jumps, never fill unvoiced gaps.
            if (i > 0 && i + 1 < raw.Length && raw[i - 1] is { } left && raw[i + 1] is { } right)
                pitch = Median([left, pitch, right]);
            frames[i] = frames[i] with { PitchHz = pitch };
        }
        double start = Math.Max(0, frames[firstActive].Seconds - .01);
        double end = Math.Min(duration, frames[lastActive].Seconds + .01);
        var pitches = frames.Skip(firstActive).Take(lastActive - firstActive + 1)
            .Where(f => f.PitchHz.HasValue).Select(f => f.PitchHz!.Value).ToArray();
        double? median = pitches.Length >= 5 ? Median(pitches) : null;
        double? span = median.HasValue ? 12 * Math.Log2(Quantile(pitches, .9) / Quantile(pitches, .1)) : null;
        int pauses = 0, run = 0, longest = 0;
        for (int i = firstActive; i <= lastActive; i++)
        {
            if (!active[i]) { run++; continue; }
            if (run >= 12) { pauses++; longest = Math.Max(longest, run); }
            run = 0;
        }
        var contour = median.HasValue ? DescribeContour(frames, start, end, pitches.Length) : null;
        var vowel = estimateVowel && median.HasValue ? EstimateSteadyVowel(down, frames, start, end, cancellation) : null;
        return new(duration, start, end, peak, peakRms, threshold, frames, median, span,
            pitches.Length / (double)(lastActive - firstActive + 1), pauses, longest * .01, contour, vowel);
    }

    private static double? EstimatePitch(double[] samples, int offset, double[] difference)
    {
        double cumulative = 0;
        difference[0] = 1;
        // A fixed comparison span for every lag avoids a short-lag bias.
        for (int lag = 1; lag <= MaxLag; lag++)
        {
            double sum = 0;
            for (int j = 0; j < DifferenceSamples; j++)
            {
                double delta = samples[offset + j] - samples[offset + j + lag];
                sum += delta * delta;
            }
            cumulative += sum;
            difference[lag] = cumulative <= 1e-15 ? 1 : sum * lag / cumulative;
        }
        int selected = -1;
        for (int lag = MinLag; lag < MaxLag; lag++)
        {
            if (difference[lag] >= PitchThreshold) continue;
            while (lag + 1 <= MaxLag && difference[lag + 1] < difference[lag]) lag++;
            selected = lag;
            break;
        }
        if (selected < 0) return null;
        double refined = selected;
        if (selected > MinLag && selected < MaxLag)
        {
            double a = difference[selected - 1], b = difference[selected], c = difference[selected + 1];
            double denominator = a - 2 * b + c;
            if (denominator > 1e-12) refined += Math.Clamp(.5 * (a - c) / denominator, -.5, .5);
        }
        return PitchRate / refined;
    }

    // Describe only an observed contour, not a Mandarin tone classification.
    // Require substantial voiced coverage in the middle as well as both ends.
    private static PitchContour? DescribeContour(IReadOnlyList<AcousticFrame> frames, double start, double end, int pitchCount)
    {
        var voiced = frames.Where(f => f.PitchHz.HasValue && f.Seconds >= start && f.Seconds <= end).ToArray();
        if (pitchCount < 12 || end - start < .16 || voiced[^1].Seconds - voiced[0].Seconds < .13) return null;
        double first = voiced[0].Seconds, last = voiced[^1].Seconds;
        double span = last - first;
        double[] Region(double a, double b) => voiced.Where(f => (f.Seconds - first) / span >= a && (f.Seconds - first) / span <= b)
            .Select(f => f.PitchHz!.Value).ToArray();
        var early = Region(0, .28); var middle = Region(.36, .64); var late = Region(.72, 1);
        if (early.Length < 3 || middle.Length < 3 || late.Length < 3 || pitchCount * .01 < span * .55) return null;
        double e = Median(early), l = Median(late);
        double change = 12 * Math.Log2(l / e);
        double? em = middle.Length >= 3 ? 12 * Math.Log2(Median(middle) / e) : null;
        double? ml = middle.Length >= 3 ? 12 * Math.Log2(l / Median(middle)) : null;
        double totalSpan = 12 * Math.Log2(Quantile(voiced.Select(f => f.PitchHz!.Value), .9) /
                                            Quantile(voiced.Select(f => f.PitchHz!.Value), .1));
        var shape = em is < -1.3 && ml is > 1.3 ? PitchShape.Dipping
            : Math.Abs(change) <= 1.4 && totalSpan <= 2.5 ? PitchShape.Level
            : change >= 1.8 && em is not < -1.8 && ml is not < -1.8 ? PitchShape.Rising
            : change <= -1.8 && em is not > 1.8 && ml is not > 1.8 ? PitchShape.Falling
            : PitchShape.Other;
        return new(shape, change, em, ml);
    }

    // Exploratory first/two resonant peaks from the steady voiced centre only.
    // Formants vary substantially by speaker, vowel context and recording.
    // Suppress uncertain estimates rather than force a phoneme verdict.
    private static VowelEstimate? EstimateSteadyVowel(double[] down, IReadOnlyList<AcousticFrame> frames,
        double start, double end, CancellationToken cancellation)
    {
        var voiced = frames.Where(f => f.PitchHz.HasValue &&
            f.Seconds >= start + .27 * (end - start) && f.Seconds <= start + .73 * (end - start)).ToArray();
        if (voiced.Length < 5) return null;
        var f1s = new List<double>(); var f2s = new List<double>();
        int step = Math.Max(1, voiced.Length / 12);
        for (int i = 0; i < voiced.Length; i += step)
        {
            cancellation.ThrowIfCancellationRequested();
            int center = (int)Math.Round(voiced[i].Seconds * PitchRate);
            var peaks = LpcPeaks(down, center);
            if (peaks is not { } pair) continue;
            f1s.Add(pair.F1); f2s.Add(pair.F2);
        }
        if (f1s.Count < 4 || Quantile(f1s, .75) - Quantile(f1s, .25) > 180 ||
            Quantile(f2s, .75) - Quantile(f2s, .25) > 420) return null;
        return new(Median(f1s), Median(f2s), f1s.Count);
    }

    private static (double F1, double F2)? LpcPeaks(double[] down, int center)
    {
        const int size = 240, order = 12;
        int start = center - size / 2;
        if (start < 1 || start + size > down.Length) return null;
        var x = new double[size];
        for (int i = 0; i < size; i++)
            x[i] = (down[start + i] - .96 * down[start + i - 1]) * (.54 - .46 * Math.Cos(2 * Math.PI * i / (size - 1)));
        var r = new double[order + 1];
        for (int lag = 0; lag <= order; lag++)
            for (int i = lag; i < size; i++) r[lag] += x[i] * x[i - lag];
        if (r[0] < 1e-8) return null;
        r[0] *= 1.0001; // small regularization
        var a = new double[order + 1]; a[0] = 1;
        double error = r[0];
        for (int i = 1; i <= order; i++)
        {
            double reflection = r[i];
            for (int j = 1; j < i; j++) reflection += a[j] * r[i - j];
            reflection = -reflection / error;
            if (!double.IsFinite(reflection) || Math.Abs(reflection) >= .9999) return null;
            var previous = (double[])a.Clone();
            for (int j = 1; j < i; j++) a[j] = previous[j] + reflection * previous[i - j];
            a[i] = reflection;
            error *= 1 - reflection * reflection;
            if (error < 1e-12) return null;
        }
        // Grid-search the LPC spectral envelope for broad resonant peaks.
        var envelope = new double[191]; // 100..3900 Hz, 20 Hz step
        for (int i = 0; i < envelope.Length; i++)
        {
            double omega = 2 * Math.PI * (100 + 20 * i) / PitchRate;
            double real = 1, imag = 0;
            for (int k = 1; k <= order; k++)
            { real += a[k] * Math.Cos(omega * k); imag -= a[k] * Math.Sin(omega * k); }
            envelope[i] = -10 * Math.Log10(Math.Max(1e-12, real * real + imag * imag));
        }
        var peaks = new List<double>();
        for (int i = 2; i < envelope.Length - 2; i++)
        {
            if (envelope[i] <= envelope[i - 1] || envelope[i] < envelope[i + 1]) continue;
            double left = envelope.Skip(Math.Max(0, i - 10)).Take(Math.Min(i, 10)).Min();
            double right = envelope.Skip(i + 1).Take(Math.Min(10, envelope.Length - i - 1)).Min();
            if (envelope[i] - Math.Max(left, right) >= 1.4) peaks.Add(100 + 20 * i);
        }
        if (peaks.Count < 2 || peaks[0] is < 180 or > 1100 || peaks[1] is < 650 or > 3450 || peaks[1] - peaks[0] < 200)
            return null;
        return (peaks[0], peaks[1]);
    }

    internal static double Median(IEnumerable<double> values) => Quantile(values, .5);
    internal static double Quantile(IEnumerable<double> values, double q)
    {
        var v = values.Order().ToArray();
        if (v.Length == 0) return 0;
        double position = Math.Clamp(q, 0, 1) * (v.Length - 1);
        int index = (int)position;
        return index == v.Length - 1 ? v[index] : v[index] + (v[index + 1] - v[index]) * (position - index);
    }
}
