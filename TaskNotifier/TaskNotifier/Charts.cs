using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TaskNotifier;

/// <summary>Conteggio di un giorno: task aperti e chiusi.</summary>
public sealed record DayCount(string Label, int Opened, int Closed);

/// <summary>Grafico ad area con linea: andamento dei task aperti nel tempo.</summary>
public sealed class LineChart : Control
{
    private static readonly Color LineColor = Color.Parse("#4C8DFF");
    private static readonly IBrush TextBrush = new SolidColorBrush(Color.Parse("#8A93A8"));
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.Parse("#2A3350")), 1);
    private static readonly IPen LinePen = new Pen(new SolidColorBrush(LineColor), 2);

    private double[] _values = Array.Empty<double>();
    private string[] _labels = Array.Empty<string>();

    public void SetData(double[] values, string[] labels)
    {
        _values = values;
        _labels = labels;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        const double left = 34, top = 8, bottom = 22;
        var plot = new Rect(left, top, Math.Max(0, Bounds.Width - left - 6), Math.Max(0, Bounds.Height - top - bottom));
        if (plot.Width <= 0 || plot.Height <= 0) return;

        var max = _values.Length == 0 ? 1 : Math.Max(1, _values.Max());
        var yMax = Math.Ceiling(max * 1.2);

        for (var g = 0; g <= 4; g++)
        {
            var y = plot.Top + plot.Height * g / 4.0;
            context.DrawLine(GridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            DrawText(context, Math.Round(yMax * (4 - g) / 4.0).ToString(CultureInfo.InvariantCulture), new Point(0, y - 7));
        }

        if (_values.Length == 0)
        {
            DrawText(context, Loc.T("chart.noData"), new Point(plot.Left + 8, plot.Center.Y - 7));
            return;
        }

        var points = new Point[_values.Length];
        for (var i = 0; i < _values.Length; i++)
        {
            var x = _values.Length == 1 ? plot.Center.X : plot.Left + plot.Width * i / (_values.Length - 1);
            var y = plot.Bottom - plot.Height * (_values[i] / yMax);
            points[i] = new Point(x, y);
        }

        // Area sotto la linea, con sfumatura.
        var area = new StreamGeometry();
        using (var ac = area.Open())
        {
            ac.BeginFigure(new Point(points[0].X, plot.Bottom), true);
            foreach (var p in points) ac.LineTo(p);
            ac.LineTo(new Point(points[^1].X, plot.Bottom));
            ac.EndFigure(true);
        }

        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = new GradientStops
            {
                new GradientStop(Color.FromArgb(110, LineColor.R, LineColor.G, LineColor.B), 0),
                new GradientStop(Color.FromArgb(0, LineColor.R, LineColor.G, LineColor.B), 1),
            },
        };
        context.DrawGeometry(fill, null, area);

        var line = new StreamGeometry();
        using (var lc = line.Open())
        {
            lc.BeginFigure(points[0], false);
            for (var i = 1; i < points.Length; i++) lc.LineTo(points[i]);
            lc.EndFigure(false);
        }
        context.DrawGeometry(null, LinePen, line);

        // Etichette sull'asse X: primo, centro e ultimo punto.
        if (_labels.Length == _values.Length)
        {
            foreach (var i in new[] { 0, _values.Length / 2, _values.Length - 1 }.Distinct())
                DrawText(context, _labels[i], new Point(Math.Clamp(points[i].X - 24, plot.Left, plot.Right - 70), plot.Bottom + 4));
        }
    }

    private void DrawText(DrawingContext context, string text, Point origin)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 11, TextBrush);
        context.DrawText(ft, origin);
    }
}

/// <summary>Grafico a barre: per ogni giorno, task aperti (blu) e chiusi (verde).</summary>
public sealed class BarChart : Control
{
    private static readonly IBrush TextBrush = new SolidColorBrush(Color.Parse("#8A93A8"));
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.Parse("#2A3350")), 1);
    private static readonly IBrush OpenedBrush = new SolidColorBrush(Color.Parse("#4C8DFF"));
    private static readonly IBrush ClosedBrush = new SolidColorBrush(Color.Parse("#3DD68C"));

    private IReadOnlyList<DayCount> _data = Array.Empty<DayCount>();

    public void SetData(IReadOnlyList<DayCount> data)
    {
        _data = data;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        const double left = 12, top = 8, bottom = 22;
        var plot = new Rect(left, top, Math.Max(0, Bounds.Width - left - 6), Math.Max(0, Bounds.Height - top - bottom));
        if (plot.Width <= 0 || plot.Height <= 0) return;

        for (var g = 0; g <= 4; g++)
        {
            var y = plot.Top + plot.Height * g / 4.0;
            context.DrawLine(GridPen, new Point(plot.Left, y), new Point(plot.Right, y));
        }

        if (_data.Count == 0) return;

        var max = Math.Max(1, _data.Max(d => Math.Max(d.Opened, d.Closed)));
        var slot = plot.Width / _data.Count;
        var barWidth = Math.Clamp(slot * 0.3, 2, 14);
        var labelStep = Math.Max(1, (int)Math.Ceiling(_data.Count / 7.0));

        for (var i = 0; i < _data.Count; i++)
        {
            var d = _data[i];
            var cx = plot.Left + slot * (i + 0.5);
            DrawBar(context, cx - barWidth - 1, plot, d.Opened, max, OpenedBrush, barWidth);
            DrawBar(context, cx + 1, plot, d.Closed, max, ClosedBrush, barWidth);

            if (i % labelStep == 0)
                DrawText(context, d.Label, new Point(cx - 14, plot.Bottom + 4));
        }
    }

    private static void DrawBar(DrawingContext context, double x, Rect plot, int value, int max, IBrush brush, double width)
    {
        if (value <= 0) return;
        var height = plot.Height * value / max;
        var rect = new Rect(x, plot.Bottom - height, width, height);
        context.DrawRectangle(brush, null, new RoundedRect(rect, 3));
    }

    private void DrawText(DrawingContext context, string text, Point origin)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 11, TextBrush);
        context.DrawText(ft, origin);
    }
}
