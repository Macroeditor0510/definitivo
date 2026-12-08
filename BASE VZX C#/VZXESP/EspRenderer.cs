using System.Drawing.Drawing2D;
using System.Numerics;

namespace VZXESP;

internal static class EspRenderer
{
    public static void Draw(Graphics graphics, GameFrame frame, Size viewport, bool boxes, bool lines,
        bool names = false, bool health = false, bool skeleton = false, bool distance = false, Color? espColor = null, EspColors? colors = null)
    {
        graphics.Clear(Color.Transparent);
        if (frame.Match == 0 || Environment.TickCount64 - frame.Stamp > 200)
            return;
        graphics.CompositingMode = CompositingMode.SourceOver;
        graphics.CompositingQuality = CompositingQuality.HighQuality;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var boxPen = new Pen(colors?.Box ?? espColor ?? Color.LimeGreen, 1.4f);
        using var linePen = new Pen(colors?.Line ?? espColor ?? Color.White, 1.15f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var bonePen = new Pen(colors?.Skeleton ?? espColor ?? Color.White, 1.15f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var textFont = new Font("Segoe UI", 12, GraphicsUnit.Pixel);
        foreach (var player in frame.Players)
        {
            if (!GameReader.Project(player.Head + new Vector3(0, .16f, 0), frame.Matrix, viewport, out var head)
                || !GameReader.Project(player.Feet, frame.Matrix, viewport, out var feet))
                continue;
            float height = feet.Y - head.Y, width = height * .48f, center = (feet.X + head.X) * .5f;
            if (height < 4 || height > viewport.Height * 1.5f || center < 0 || center > viewport.Width || head.Y < 0 || feet.Y > viewport.Height)
                continue;
            if (boxes)
                graphics.DrawRectangle(boxPen, center - width / 2, head.Y, width, height);
            if (lines)
                graphics.DrawLine(linePen, viewport.Width / 2f, viewport.Height - 1, feet.X, feet.Y);
            if (skeleton)
                foreach (var segment in player.Skeleton)
                {
                    if (!GameReader.Project(segment.Start, frame.Matrix, viewport, out var start)
                        || !GameReader.Project(segment.End, frame.Matrix, viewport, out var end))
                        continue;
                    if (start.X < 0 || start.Y < 0 || end.X < 0 || end.Y < 0 || start.X > viewport.Width || end.X > viewport.Width || start.Y > viewport.Height || end.Y > viewport.Height)
                        continue;
                    graphics.DrawLine(bonePen, start, end);
                }
            if (names)
                DrawText(graphics, textFont, string.IsNullOrEmpty(player.Name) ? player.IsBot ? "BOT" : "Jogador" : player.Name, center, head.Y - 19, viewport.Width, colors?.Name ?? espColor);
            if (distance)
                DrawText(graphics, textFont, $"{player.Distance:F0} m", center, feet.Y + (health && player.MaxHealth > 0 ? 20 : 3), viewport.Width, colors?.Distance ?? espColor);
            if (health && player.MaxHealth > 0)
            {
                float ratio = Math.Clamp(player.Health / (float)player.MaxHealth, 0, 1), x = center - width / 2 - 7;
                using var background = new SolidBrush(Color.FromArgb(190, 0, 0, 0));
                using var color = new SolidBrush(Color.FromArgb((int)(255 * (1 - ratio)), (int)(230 * ratio), 65));
                graphics.FillRectangle(background, x - 1, head.Y - 1, 5, height + 2);
                graphics.FillRectangle(color, x, feet.Y - height * ratio, 3, height * ratio);
                DrawText(graphics, textFont, $"{player.Health}/{player.MaxHealth}", center, feet.Y + 3, viewport.Width);
            }
        }
    }

    private static void DrawText(Graphics graphics, Font font, string text, float center, float top, int viewportWidth, Color? color = null)
    {
        var measured = graphics.MeasureString(text, font, int.MaxValue, StringFormat.GenericTypographic);
        float left = Math.Clamp(center - measured.Width / 2, 1, Math.Max(1, viewportWidth - measured.Width - 1));
        using var path = new GraphicsPath();
        path.AddString(text, font.FontFamily, (int)FontStyle.Regular, font.Size, new PointF(left, Math.Max(0, top)), StringFormat.GenericTypographic);
        using var outline = new Pen(Color.FromArgb(220, 0, 0, 0), 2.5f) { LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(color ?? Color.White);
        graphics.DrawPath(outline, path);
        graphics.FillPath(fill, path);
    }
}
