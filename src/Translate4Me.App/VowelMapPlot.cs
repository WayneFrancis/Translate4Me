using System.Drawing.Drawing2D;
using Translate4Me.Core;

namespace Translate4Me.App;

internal sealed class VowelMapPlot : Control
{
    private static readonly Color[] Colors =
    [Color.FromArgb(10, 109, 108), Color.FromArgb(111, 82, 167), Color.FromArgb(177, 110, 22)];
    private static readonly Color Ink = Color.FromArgb(28, 41, 54);
    private IReadOnlyList<VowelContrastPoint> _points = [];
    public VowelMapPlot()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Name = "SoundLabVowelMap";
        AccessibleName = "Personal vowel resonance map";
    }
    public IReadOnlyList<VowelContrastPoint> Points => _points;
    public void ShowPoints(IReadOnlyList<VowelContrastPoint> points)
    {
        _points = points;
        AccessibleDescription = string.Join("; ", points.Select(p => $"{p.Target.Display}: F1 {p.F1Hz:0}, F2 {p.F2Hz:0} hertz, {p.Recordings} recordings"));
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
        using var grid = new Pen(Color.FromArgb(211, 221, 226));
        if (_points.Count == 0)
        {
            g.DrawString("Compare separate recordings in an oral-vowel drill to build your map.", font, ink, 10, 12);
            return;
        }
        if (Width < 190 || Height < 90)
        {
            g.DrawString("See resonance measurements below.", small, ink, 8, 8);
            return;
        }
        float legendX = 64;
        for (int i = 0; i < _points.Count; i++)
        {
            using var color = new SolidBrush(Colors[i % Colors.Length]);
            g.FillEllipse(color, legendX, 6, 9, 9);
            var label = $"{_points[i].Target.Text} (n={_points[i].Recordings})";
            g.DrawString(label, small, ink, legendX + 12, 2);
            legendX += g.MeasureString(label, small).Width + 23;
        }

        var bounds = new RectangleF(62, 25, Width - 76, Height - 52);
        const double f2High = 3500, f2Low = 600, f1Low = 150, f1High = 1150;
        float X(double value) => bounds.Left + (float)((f2High - value) / (f2High - f2Low)) * bounds.Width;
        float Y(double value) => bounds.Top + (float)((value - f1Low) / (f1High - f1Low)) * bounds.Height;
        g.DrawString("F1 Hz", small, ink, 4, 4);
        g.DrawRectangle(grid, bounds.X, bounds.Y, bounds.Width, bounds.Height);
        foreach (int mark in new[] { 250, 550, 850, 1100 })
        {
            float y = Y(mark);
            g.DrawLine(grid, bounds.Left, y, bounds.Right, y);
            g.DrawString(mark.ToString(), small, ink, 7, y - 7);
        }
        foreach (int mark in new[] { 3400, 2500, 1600, 700 })
        {
            float x = X(mark);
            g.DrawLine(grid, x, bounds.Top, x, bounds.Bottom);
            g.DrawString(mark.ToString(), small, ink, x - 14, bounds.Bottom + 1);
        }
        g.DrawString("F2 Hz (higher → lower)", small, ink, bounds.Left + bounds.Width / 2 - 50, Height - 12);
        for (int i = 0; i < _points.Count; i++)
        {
            var point = _points[i];
            using var color = new SolidBrush(Colors[i % Colors.Length]);
            using var outline = new Pen(Color.White, 1);
            float x = X(point.F2Hz), y = Y(point.F1Hz);
            g.FillEllipse(color, x - 5, y - 5, 10, 10);
            g.DrawEllipse(outline, x - 5, y - 5, 10, 10);
        }
    }
}
