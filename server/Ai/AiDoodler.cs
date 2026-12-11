using System.Text.Json;
using AImongUs.Server.Contracts;
using AImongUs.Server.Game;

namespace AImongUs.Server.Ai;

/// <summary>
/// Makes the AI's drawings: asks the LLM for a few simple strokes as JSON, then roughens them so they
/// look drawn by a finger on a phone. Falls back to built-in doodles when the LLM is unavailable.
/// </summary>
public sealed class AiDoodler(ILlmClient llm, ILogger<AiDoodler> logger)
{
    private const int W = DrawingLimits.Width;
    private const int H = DrawingLimits.Height;
    private const string Ink = "#1d1d1f";

    private const string System = """
        You are playing a party drawing game on your phone. Draw like an ordinary person doodling with a finger:
        simple shapes, a bit clumsy, no shading, no text. You reply with JSON only.
        """;

    public async Task<DrawingDto> DrawAsync(AiView view, CancellationToken ct)
    {
        var prompt = $$"""
            Draw this: {{view.Prompt}}

            Canvas is {{W}} wide and {{H}} tall, origin top-left. Use 3 to 15 strokes. Each stroke is a list of
            [x, y] points (integers); 2 to 40 points per stroke. Mostly use black ({{Ink}}); add at most two other
            colors from this list: {{string.Join(", ", DrawingLimits.Palette.Skip(1).SkipLast(1))}}.

            Reply with exactly this JSON shape:
            {"strokes": [{"color": "{{Ink}}", "points": [[x, y], [x, y]]}]}
            """;

        var json = await llm.CompleteAsync(System, prompt, ct, maxTokens: 4000, json: true);
        var strokes = json is null ? null : Parse(json);
        if (strokes is null or { Count: 0 })
        {
            if (json is not null) logger.LogWarning("Couldn't use the LLM's drawing; using a built-in doodle.");
            return Fallback();
        }
        return Roughen(strokes);
    }

    public static DrawingDto Fallback()
    {
        var doodles = new Func<List<Stroke>>[] { Smiley, Sun, House, StickFigure, Flower };
        return Roughen(doodles[Random.Shared.Next(doodles.Length)]());
    }

    private sealed record Stroke(string Color, List<(double X, double Y)> Points);

    private static List<Stroke>? Parse(string json)
    {
        try
        {
            var start = json.IndexOf('{');
            var end = json.LastIndexOf('}');
            if (start < 0 || end <= start) return null;

            using var doc = JsonDocument.Parse(json[start..(end + 1)]);
            var result = new List<Stroke>();
            foreach (var s in doc.RootElement.GetProperty("strokes").EnumerateArray().Take(30))
            {
                var color = s.TryGetProperty("color", out var c) ? c.GetString()?.ToLowerInvariant() : null;
                var points = s.GetProperty("points").EnumerateArray()
                    .Where(p => p.ValueKind == JsonValueKind.Array && p.GetArrayLength() >= 2)
                    .Select(p => (p[0].GetDouble(), p[1].GetDouble()))
                    .Take(80)
                    .ToList();
                if (points.Count >= 1)
                    result.Add(new Stroke(DrawingLimits.Palette.Contains(color) ? color! : Ink, points));
            }
            return result;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Resamples each stroke and adds a smooth wobble plus a small offset, like a finger on glass.</summary>
    private static DrawingDto Roughen(List<Stroke> strokes)
    {
        var width = Random.Shared.NextDouble() < 0.7 ? 6 : 10;
        return new DrawingDto(strokes.Select(stroke =>
        {
            var (dx, dy) = (Noise(8), Noise(8));
            var wobble = (X: 0.0, Y: 0.0);
            var points = new List<int>();

            void Add((double X, double Y) p)
            {
                wobble = (Math.Clamp(wobble.X + Noise(1.5), -6, 6), Math.Clamp(wobble.Y + Noise(1.5), -6, 6));
                points.Add((int)Math.Round(Math.Clamp(p.X + dx + wobble.X + Noise(1), 0, W)));
                points.Add((int)Math.Round(Math.Clamp(p.Y + dy + wobble.Y + Noise(1), 0, H)));
            }

            Add(stroke.Points[0]);
            for (var i = 1; i < stroke.Points.Count; i++)
            {
                var (a, b) = (stroke.Points[i - 1], stroke.Points[i]);
                var steps = Math.Max(1, (int)(Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2)) / 12));
                for (var t = 1; t <= steps; t++)
                    Add((a.X + (b.X - a.X) * t / steps, a.Y + (b.Y - a.Y) * t / steps));
            }
            return new StrokeDto(stroke.Color, width, points);
        }).ToList());
    }

    private static double Noise(double size) => (Random.Shared.NextDouble() * 2 - 1) * size;

    // --- Built-in doodles, used when the LLM is unavailable.

    private static List<(double, double)> Arc(double cx, double cy, double rx, double ry, double from, double to, int n = 24) =>
        Enumerable.Range(0, n + 1)
            .Select(i => from + (to - from) * i / n)
            .Select(a => (cx + rx * Math.Cos(a), cy + ry * Math.Sin(a)))
            .ToList();

    private static List<(double, double)> Line(params (double, double)[] points) => [.. points];

    private static List<Stroke> Smiley() =>
    [
        new(Ink, Arc(500, 375, 220, 210, 0, 2 * Math.PI, 40)),
        new(Ink, Line((430, 300), (432, 330))),
        new(Ink, Line((570, 300), (572, 330))),
        new(Ink, Arc(500, 400, 110, 80, 0.2, Math.PI - 0.2)),
    ];

    private static List<Stroke> Sun() =>
    [
        new("#ffc53d", Arc(500, 375, 120, 120, 0, 2 * Math.PI, 30)),
        .. Enumerable.Range(0, 8).Select(i =>
        {
            var a = i * Math.PI / 4;
            return new Stroke("#f76b15", Line((500 + 160 * Math.Cos(a), 375 + 160 * Math.Sin(a)), (500 + 250 * Math.Cos(a), 375 + 250 * Math.Sin(a))));
        }),
    ];

    private static List<Stroke> House() =>
    [
        new(Ink, Line((330, 360), (330, 620), (670, 620), (670, 360), (330, 360))),
        new("#e5484d", Line((300, 370), (500, 180), (700, 370))),
        new(Ink, Line((460, 620), (460, 500), (540, 500), (540, 620))),
        new("#3e63dd", Line((370, 410), (430, 410), (430, 460), (370, 460), (370, 410))),
    ];

    private static List<Stroke> StickFigure() =>
    [
        new(Ink, Arc(500, 210, 60, 60, 0, 2 * Math.PI, 20)),
        new(Ink, Line((500, 270), (500, 470))),
        new(Ink, Line((390, 340), (500, 320), (610, 340))),
        new(Ink, Line((420, 620), (500, 470), (580, 620))),
    ];

    private static List<Stroke> Flower() =>
    [
        new("#30a46c", Line((500, 400), (505, 520), (500, 680))),
        new("#30a46c", Arc(560, 560, 60, 25, Math.PI, 2 * Math.PI, 10)),
        .. Enumerable.Range(0, 6).Select(i =>
            new Stroke("#e5484d", Arc(500 + 75 * Math.Cos(i * Math.PI / 3), 300 + 75 * Math.Sin(i * Math.PI / 3), 45, 45, 0, 2 * Math.PI, 14))),
        new("#ffc53d", Arc(500, 300, 35, 35, 0, 2 * Math.PI, 12)),
    ];
}
