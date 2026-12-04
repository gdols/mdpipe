using System.Windows;
using System.Windows.Media;

namespace MdPipe.Wpf;

/// <summary>
/// Small flags for the language list. Windows has no flag emoji (it shows the letters instead), so
/// they are drawn here, simplified to what reads at 20 pixels wide: stripes and shapes, no coats of
/// arms. All are drawn on a 30 by 20 grid.
/// </summary>
public static class Flags
{
    private const double W = 30, H = 20;

    public static ImageSource For(string code)
    {
        var group = new DrawingGroup();
        using (var g = group.Open())
        {
            g.PushClip(new RectangleGeometry(new Rect(0, 0, W, H), 2, 2));
            Draw(g, code);
            g.Pop();
        }
        group.Freeze();
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static void Draw(DrawingContext g, string code)
    {
        switch (code)
        {
            case "en":   // Union Jack
                Fill(g, "#012169", 0, 0, W, H);
                Line(g, "#FFFFFF", 0, 0, W, H, 4);
                Line(g, "#FFFFFF", 0, H, W, 0, 4);
                Line(g, "#C8102E", 0, 0, W, H, 1.4);
                Line(g, "#C8102E", 0, H, W, 0, 1.4);
                Fill(g, "#FFFFFF", 12, 0, 6, H);
                Fill(g, "#FFFFFF", 0, 7, W, 6);
                Fill(g, "#C8102E", 13.2, 0, 3.6, H);
                Fill(g, "#C8102E", 0, 8.2, W, 3.6);
                break;
            case "es":
                Rows(g, "#AA151B", "#F1BF00", "#F1BF00", "#AA151B");
                break;
            case "ca":   // Senyera: four red bars on gold
                Fill(g, "#FCDD09", 0, 0, W, H);
                for (var i = 0; i < 4; i++) Fill(g, "#DA121A", 0, H / 9 * (2 * i + 1), W, H / 9);
                break;
            case "gl":   // White with a blue diagonal band
                Fill(g, "#FFFFFF", 0, 0, W, H);
                Line(g, "#0099CC", 0, 0, W, H, 5);
                break;
            case "eu":   // Ikurriña
                Fill(g, "#D52B1E", 0, 0, W, H);
                Line(g, "#009B48", 0, 0, W, H, 3);
                Line(g, "#009B48", 0, H, W, 0, 3);
                Fill(g, "#FFFFFF", 13.5, 0, 3, H);
                Fill(g, "#FFFFFF", 0, 8.5, W, 3);
                break;
            case "fr":
                Columns(g, "#002395", "#FFFFFF", "#ED2939");
                break;
            case "de":
                Rows(g, "#000000", "#DD0000", "#FFCE00");
                break;
            case "it":
                Columns(g, "#009246", "#FFFFFF", "#CE2B37");
                break;
            case "pt-BR":
                Fill(g, "#009C3B", 0, 0, W, H);
                Shape(g, "#FFDF00", Polygon((15, 2.5), (27.5, 10), (15, 17.5), (2.5, 10)));
                g.DrawEllipse(Brush("#002776"), null, new Point(15, 10), 4.6, 4.6);
                break;
            case "nl":
                Rows(g, "#AE1C28", "#FFFFFF", "#21468B");
                break;
            case "pl":
                Rows(g, "#FFFFFF", "#DC143C");
                break;
            case "ja":
                Fill(g, "#FFFFFF", 0, 0, W, H);
                g.DrawEllipse(Brush("#BC002D"), null, new Point(15, 10), 6, 6);
                break;
            case "zh-Hans":
                Fill(g, "#DE2910", 0, 0, W, H);
                Shape(g, "#FFDE00", Star(5.5, 5.5, 3.2));
                Shape(g, "#FFDE00", Star(10.5, 2.4, 1.1));
                Shape(g, "#FFDE00", Star(12.5, 4.6, 1.1));
                Shape(g, "#FFDE00", Star(12.5, 7.6, 1.1));
                Shape(g, "#FFDE00", Star(10.5, 9.6, 1.1));
                break;
            default:
                Fill(g, "#E2E8F0", 0, 0, W, H);
                break;
        }

        // A hairline edge, so white flags don't melt into a white window.
        g.DrawRoundedRectangle(null, new Pen(Brush("#33000000"), 0.6), new Rect(0.3, 0.3, W - 0.6, H - 0.6), 2, 2);
    }

    private static SolidColorBrush Brush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static void Fill(DrawingContext g, string color, double x, double y, double w, double h) =>
        g.DrawRectangle(Brush(color), null, new Rect(x, y, w, h));

    private static void Line(DrawingContext g, string color, double x1, double y1, double x2, double y2, double thickness) =>
        g.DrawLine(new Pen(Brush(color), thickness), new Point(x1, y1), new Point(x2, y2));

    private static void Rows(DrawingContext g, params string[] colors)
    {
        for (var i = 0; i < colors.Length; i++) Fill(g, colors[i], 0, H / colors.Length * i, W, H / colors.Length + 0.1);
    }

    private static void Columns(DrawingContext g, params string[] colors)
    {
        for (var i = 0; i < colors.Length; i++) Fill(g, colors[i], W / colors.Length * i, 0, W / colors.Length + 0.1, H);
    }

    private static void Shape(DrawingContext g, string color, Geometry geometry) => g.DrawGeometry(Brush(color), null, geometry);

    private static Geometry Polygon(params (double X, double Y)[] points)
    {
        var figure = new PathFigure { StartPoint = new Point(points[0].X, points[0].Y), IsClosed = true };
        foreach (var (x, y) in points.Skip(1)) figure.Segments.Add(new LineSegment(new Point(x, y), false));
        return new PathGeometry([figure]);
    }

    private static Geometry Star(double cx, double cy, double r)
    {
        var points = Enumerable.Range(0, 10).Select(i =>
        {
            var radius = i % 2 == 0 ? r : r * 0.4;
            var angle = -Math.PI / 2 + i * Math.PI / 5;
            return (cx + radius * Math.Cos(angle), cy + radius * Math.Sin(angle));
        }).ToArray();
        return Polygon(points);
    }
}
