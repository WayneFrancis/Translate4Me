using System.Drawing.Drawing2D;
using Translate4Me.Core;

namespace Translate4Me.App;

// An analytical plot, not a waveform-alignment or tone scoring display.
// Each clip is independently normalized in time and in relative pitch.
internal sealed class AcousticPlot : Control
{
    private static readonly Color Learner = Color.FromArgb(10, 109, 108);
    private static readonly Color Reference = Color.FromArgb(111, 82, 167);
    private static readonly Color GridColor = Color.FromArgb(211, 221, 226);
    private static readonly Color Ink = Color.FromArgb(28, 41, 54);
    private AcousticProfile? _learner;
    private AcousticProfile? _reference;

    public AcousticPlot()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        Dock = DockStyle.Fill;
        Name = "SoundLabAcousticPlot";
        AccessibleName = "Relative pitch and normalized energy comparison";
    }
    public AcousticProfile? LearnerProfile => _learner;
    public AcousticProfile? ReferenceProfile => _reference;
    public void ShowProfiles(AcousticProfile? learner, AcousticProfile? reference)
    {
        _learner = learner;
        _reference = reference;
        AccessibleDescription = learner?.HasActiveAudio == true
            ? $"Your active audio {learner.ActiveSeconds:0.00} seconds. " +
              (reference?.HasActiveAudio == true ? $"Reference {reference.ActiveSeconds:0.00} seconds. " : "") +
              "Detailed measurements are below the plot."
            : "No active audio plotted.";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var font = new Font("Segoe UI", 9f);
        using var small = new Font("Segoe UI", 8f);
        using var ink = new SolidBrush(Ink);
        if ((_learner is null && _reference is null) || !(_learner?.HasActiveAudio == true || _reference?.HasActiveAudio == true))
        {
            g.DrawString("Record and compare to see relative pitch and timing.", font, ink, 10, 12);
            return;
        }
        if (Width < 180 || Height < 85)
        {
            g.DrawString("See measurements below.", small, ink, 8, 8);
            return;
        }
        float head = 24, bottom = 21, left = 52, right = 12;
        float available = Height - head - bottom;
        float energyHeight = Math.Min(42, Math.Max(17, available * .24f));
        var pitchRect = new RectangleF(left, head, Math.Max(1, Width - left - right), Math.Max(12, available - energyHeight - 12));
        var energyRect = new RectangleF(left, pitchRect.Bottom + 12, pitchRect.Width, energyHeight);
        using var grid = new Pen(GridColor, 1);
        using var zero = new Pen(GridColor, 1) { DashStyle = DashStyle.Dash };
        using var mine = new Pen(Learner, 2);
        using var theirs = new Pen(Reference, 2) { DashStyle = DashStyle.Dash };
        g.DrawString("Pitch (st)", small, ink, 5, 3);
        g.DrawLine(mine, 85, 10, 104, 10);
        g.DrawString("You", small, ink, 108, 3);
        if (_reference?.HasActiveAudio == true)
        {
            g.DrawLine(theirs, 150, 10, 172, 10);
            g.DrawString("Reference", small, ink, 176, 3);
        }

        double range = 6;
        foreach (var profile in new[] { _learner, _reference })
            if (profile?.MedianPitchHz is > 0)
                foreach (var frame in profile.Frames.Where(f => f.PitchHz.HasValue))
                    range = Math.Max(range, Math.Abs(profile.RelativePitch(frame.PitchHz!.Value)));
        range = Math.Ceiling(range / 3) * 3;
        g.DrawRectangle(grid, pitchRect.X, pitchRect.Y, pitchRect.Width, pitchRect.Height);
        g.DrawLine(zero, pitchRect.Left, pitchRect.Y + pitchRect.Height / 2, pitchRect.Right, pitchRect.Y + pitchRect.Height / 2);
        g.DrawString($"+{range:0}", small, ink, 8, pitchRect.Top);
        g.DrawString("0", small, ink, 8, pitchRect.Top + pitchRect.Height / 2 - 7);
        g.DrawString($"−{range:0}", small, ink, 8, pitchRect.Bottom - 13);
        g.DrawString("Energy", small, ink, 3, energyRect.Top);
        g.DrawRectangle(grid, energyRect.X, energyRect.Y, energyRect.Width, energyRect.Height);
        foreach (float fraction in new[] { .25f, .5f, .75f })
        {
            float x = pitchRect.Left + fraction * pitchRect.Width;
            g.DrawLine(grid, x, pitchRect.Top, x, pitchRect.Bottom);
            g.DrawLine(grid, x, energyRect.Top, x, energyRect.Bottom);
        }
        g.DrawString("0%", small, ink, energyRect.Left - 5, energyRect.Bottom + 2);
        g.DrawString("50%", small, ink, energyRect.Left + energyRect.Width / 2 - 14, energyRect.Bottom + 2);
        g.DrawString("100%", small, ink, energyRect.Right - 29, energyRect.Bottom + 2);

        DrawProfile(_reference, theirs);
        DrawProfile(_learner, mine);
        if (_learner?.MedianPitchHz is null && _reference?.MedianPitchHz is null)
            g.DrawString("No reliable pitch estimate", small, ink, pitchRect.X + 6, pitchRect.Y + 5);

        void DrawProfile(AcousticProfile? p, Pen pen)
        {
            if (p?.HasActiveAudio != true) return;
            PointF? previousPitch = null, previousEnergy = null;
            double previousSeconds = -1;
            foreach (var f in p.Frames)
            {
                if (f.Seconds < p.StartSeconds || f.Seconds > p.EndSeconds) continue;
                float fraction = (float)Math.Clamp((f.Seconds - p.StartSeconds) / p.ActiveSeconds, 0, 1);
                float x = pitchRect.Left + fraction * pitchRect.Width;
                if (previousSeconds >= 0 && f.Seconds - previousSeconds > .016) previousPitch = previousEnergy = null;
                if (f.PitchHz is { } hz && p.MedianPitchHz is > 0)
                {
                    float y = pitchRect.Top + (float)((range - p.RelativePitch(hz)) / (2 * range)) * pitchRect.Height;
                    var point = new PointF(x, Math.Clamp(y, pitchRect.Top, pitchRect.Bottom));
                    if (previousPitch is { } prior) g.DrawLine(pen, prior, point);
                    else g.DrawEllipse(pen, point.X - 1, point.Y - 1, 2, 2);
                    previousPitch = point;
                }
                else previousPitch = null;
                var energy = new PointF(x, energyRect.Bottom - (float)Math.Clamp(f.Rms / Math.Max(.0001, p.PeakRms), 0, 1) * energyRect.Height);
                if (previousEnergy is { } last) g.DrawLine(pen, last, energy);
                previousEnergy = energy;
                previousSeconds = f.Seconds;
            }
        }
    }
}
