using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰 화면을 그릴 때 함께 쓰는 도구.</summary>
internal static class PhoneDraw
{
    /// <summary>픽셀 글꼴에서 보통 크기로 여기는 높이.</summary>
    private const float PixelTextHeight = 25.5f;

    /// <summary>이보다 큰 글씨는 게임의 큰 글꼴로 그려야 흐려지지 않는다.</summary>
    private const float LargeScale = 1.6f;

    /// <summary>게임 글꼴의 줄에서 글자의 가운데가 놓이는 높이. 글자가 조금 위에 있다.</summary>
    private const float GlyphCenter = 0.44f;

    /// <summary>흐르는 글: 이만큼 줄여서 들어가면 흘리지 않는다.</summary>
    private const float MarqueeShrink = 0.9f;

    /// <summary>흐르는 글: 1초에 가는 거리, 처음에 멈춰 있는 시간(초), 뒤따라오는 글과의 사이, 끝에서 흐려지는 폭.</summary>
    private const double MarqueeSpeed = 42;
    private const double MarqueePause = 2;
    private const int MarqueeGap = 56;
    private const int MarqueeFade = 12;

    /// <summary>둥근 모서리의 그림. 반지름마다 한 번만 만든다.</summary>
    private static readonly Dictionary<(int Radius, bool IsMask), Texture2D> Circles = new();

    /// <summary>주민의 그림에서 찾은 얼굴 자리.</summary>
    private static readonly Dictionary<Texture2D, Rectangle> FaceSources = new();

    private static PhoneTheme Theme => PhoneTheme.Current;

    /// <summary>설정 앱에서 고른 글자 크기. 휴대폰의 모든 글에 곱한다.</summary>
    public static float TextScale { get; set; } = 1f;

    /// <summary>글 한 줄의 높이.</summary>
    public static int GetLineHeight(float scale = 1f)
    {
        if (Theme.IsPixel && PixelFont.Find("", PixelTextHeight * scale * TextScale) is { } pixel)
            return pixel.Font.Height * pixel.Scale + 4;
        return (int)(Game1.smallFont.LineSpacing * Theme.LineSpacing * Theme.TextSize * scale * TextScale);
    }

    public static float GetTextWidth(string text, float scale = 1f)
    {
        if (Theme.IsPixel && PixelFont.Find(text, PixelTextHeight * scale * TextScale) is { } pixel)
            return pixel.Font.Measure(text) * pixel.Scale;
        return Game1.smallFont.MeasureString(text).X * scale * Theme.TextSize * TextScale;
    }

    public static void Fill(SpriteBatch b, Rectangle area, Color color)
    {
        b.Draw(Game1.staminaRect, area, color);
    }

    /// <summary>모서리를 깎은 사각형을 채운다. 화면 모양에 따라 둥글거나 픽셀 모양이다.</summary>
    /// <param name="clip">이 밖으로는 그리지 않는다.</param>
    public static void Panel(SpriteBatch b, Rectangle area, Color color, int radius, Rectangle? clip = null)
    {
        radius = GetCorner(area, radius);
        Rectangle limit = clip ?? area;
        Fill(b, Rectangle.Intersect(new Rectangle(area.X + radius, area.Y, area.Width - radius * 2, area.Height), limit), color);
        Fill(b, Rectangle.Intersect(new Rectangle(area.X, area.Y + radius, radius, area.Height - radius * 2), limit), color);
        Fill(b, Rectangle.Intersect(new Rectangle(area.Right - radius, area.Y + radius, radius, area.Height - radius * 2), limit), color);
        if (!Theme.IsPixel)
            DrawCorners(b, area, radius, color, limit, isMask: false);
    }

    /// <summary>네모난 그림의 모서리를 바탕색으로 덮어 깎은 것처럼 보이게 한다.</summary>
    public static void CornerMask(SpriteBatch b, Rectangle area, Color color, int radius, Rectangle? clip = null)
    {
        DrawCorners(b, area, GetCorner(area, radius), color, clip ?? area, isMask: true);
    }

    /// <summary>픽셀 모양은 반지름 대신 작은 네모만큼 깎는다.</summary>
    private static int GetCorner(Rectangle area, int radius)
    {
        return Theme.IsPixel ? (radius > 24 ? 12 : radius > 12 ? 8 : 4) : Math.Min(radius, Math.Min(area.Width, area.Height) / 2);
    }

    private static void DrawCorners(SpriteBatch b, Rectangle area, int radius, Color color, Rectangle clip, bool isMask)
    {
        if (radius <= 0)
            return;
        foreach ((int x, int y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var corner = new Rectangle(x == 0 ? area.X : area.Right - radius, y == 0 ? area.Y : area.Bottom - radius, radius, radius);
            Rectangle visible = Rectangle.Intersect(corner, clip);
            if (visible.Width <= 0 || visible.Height <= 0)
                continue;
            if (Theme.IsPixel)
                Fill(b, visible, color);
            else
                b.Draw(GetCircle(radius, isMask), visible, new Rectangle(x * radius + visible.X - corner.X, y * radius + visible.Y - corner.Y, visible.Width, visible.Height), color);
        }
    }

    /// <param name="isMask">원 대신 원의 바깥쪽을 채울지.</param>
    private static Texture2D GetCircle(int radius, bool isMask)
    {
        if (Circles.TryGetValue((radius, isMask), out Texture2D? circle) && !circle.IsDisposed)
            return circle;

        int size = radius * 2;
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = i % size + 0.5f - radius;
            float y = i / size + 0.5f - radius;
            float alpha = Math.Clamp(radius + 0.5f - MathF.Sqrt(x * x + y * y), 0f, 1f);
            pixels[i] = Color.White * (isMask ? 1f - alpha : alpha);
        }
        circle = new Texture2D(Game1.graphics.GraphicsDevice, size, size);
        circle.SetData(pixels);
        Circles[(radius, isMask)] = circle;
        return circle;
    }

    /// <summary>그림을 정사각형 크기에 맞춰 가운데에 그린다.</summary>
    public static void Sprite(SpriteBatch b, Texture2D texture, Rectangle source, Point center, int size, float opacity = 1f)
    {
        float scale = (float)size / Math.Max(source.Width, source.Height);
        var position = new Vector2(center.X - source.Width * scale / 2, center.Y - source.Height * scale / 2);
        b.Draw(texture, position, source, Color.White * opacity, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
    }

    /// <summary>찾아 둔 얼굴 자리를 잊는다. 계절이 바뀌면 같은 그림의 내용이 달라질 수 있어 휴대폰을 열 때마다 부른다.</summary>
    public static void ResetFaces()
    {
        FaceSources.Clear();
    }

    /// <summary>주민의 그림에서 얼굴을 찾는다. 키와 모자에 따라 머리가 시작하는 높이가 달라서, 그림이 있는 첫 줄부터 정사각형으로 자른다.</summary>
    private static Rectangle GetFaceSource(NPC npc)
    {
        Texture2D texture = npc.Sprite.Texture;
        if (FaceSources.TryGetValue(texture, out Rectangle source))
            return source;

        source = npc.getMugShotSourceRect();
        int size = source.Width;
        var frame = new Rectangle(source.X, 0, size, Math.Min(npc.Sprite.SpriteHeight, texture.Height));
        var pixels = new Color[frame.Width * frame.Height];
        texture.GetData(0, frame, pixels, 0, pixels.Length);
        int top = Math.Max(0, Array.FindIndex(pixels, pixel => pixel.A > 0) / size - 1);
        return FaceSources[texture] = new Rectangle(source.X, Math.Clamp(top, 0, Math.Max(0, frame.Height - size)), size, size);
    }

    /// <summary>주민의 작은 얼굴. 둥근 모양에서는 뒤에 옅은 원을 깐다.</summary>
    public static void Face(SpriteBatch b, NPC npc, Rectangle area, Rectangle? clip = null, Color? background = null)
    {
        if (!Theme.IsPixel)
            Panel(b, area, background ?? Theme.FaceColor, area.Width / 2, clip);
        Sprite(b, npc.Sprite.Texture, GetFaceSource(npc), area.Center, Theme.IsPixel ? 48 : area.Width * 3 / 4);
    }

    /// <summary>앞뒤로 넘기는 화살표. 게임 글꼴의 부등호와 모양이 달라 네모로 그린다.</summary>
    public static void Chevron(SpriteBatch b, Point center, Color color, bool pointsLeft)
    {
        foreach ((int x, int y, int height) in new[] { (2, -11, 4), (-2, -7, 4), (-6, -3, 6), (-2, 3, 4), (2, 7, 4) })
            Fill(b, new Rectangle(center.X + (pointsLeft ? x : -x - 4), center.Y + y, 4, height), color);
    }

    /// <summary>다시 고르기를 뜻하는 둥근 화살표.</summary>
    public static void RefreshIcon(SpriteBatch b, Point center, Color color)
    {
        foreach ((int x, int y, int width, int height) in new[] { (3, 1, 5, 1), (2, 2, 1, 1), (1, 3, 1, 5), (2, 8, 1, 1), (3, 9, 5, 1), (8, 8, 1, 1), (9, 6, 1, 2), (8, 2, 1, 2), (9, 0, 1, 5), (6, 4, 3, 1) })
            Fill(b, new Rectangle(center.X - 11 + x * 2, center.Y - 11 + y * 2, width * 2, height * 2), color);
    }

    /// <summary>저장(받침으로 내려오는 화살표)과 저장됨(체크)을 뜻하는 그림.</summary>
    public static void PillIcon(SpriteBatch b, PillIcon icon, Point center, Color color)
    {
        (int, int, int, int)[] parts = icon == Framework.PillIcon.Save
            ? new[] { (4, 0, 3, 4), (2, 4, 7, 1), (3, 5, 5, 1), (4, 6, 3, 1), (5, 7, 1, 1), (0, 7, 1, 3), (10, 7, 1, 3), (0, 10, 11, 1) }
            : new[] { (0, 5, 1, 2), (1, 5, 1, 3), (2, 6, 1, 3), (3, 7, 1, 3), (4, 7, 1, 3), (5, 6, 1, 3), (6, 5, 1, 3), (7, 4, 1, 3), (8, 3, 1, 3), (9, 2, 1, 3), (10, 2, 1, 2) };
        foreach ((int x, int y, int width, int height) in parts)
            Fill(b, new Rectangle(center.X - 11 + x * 2, center.Y - 11 + y * 2, width * 2, height * 2), color);
    }

    /// <summary>픽셀 그림을 키워 그리되 <paramref name="clip"/>에 걸치는 픽셀만 남긴다.</summary>
    public static void Pixels(SpriteBatch b, Texture2D texture, Rectangle source, int x, int y, float scale, Rectangle clip)
    {
        Rectangle visible = Rectangle.Intersect(new Rectangle(x, y, (int)(source.Width * scale), (int)(source.Height * scale)), clip);
        if (visible.Width <= 0 || visible.Height <= 0)
            return;

        int left = (int)((visible.X - x) / scale);
        int top = (int)((visible.Y - y) / scale);
        int right = Math.Min(source.Width, (int)Math.Ceiling((visible.Right - x) / scale));
        int bottom = Math.Min(source.Height, (int)Math.Ceiling((visible.Bottom - y) / scale));
        var part = new Rectangle(source.X + left, source.Y + top, right - left, bottom - top);
        // 양 끝의 위치를 각각 구해야 이어 붙인 그림 사이에 틈이 생기지 않는다
        (int destLeft, int destTop) = ((int)(left * scale), (int)(top * scale));
        b.Draw(texture, new Rectangle(x + destLeft, y + destTop, (int)(right * scale) - destLeft, (int)(bottom * scale) - destTop), part, Color.White);
    }

    /// <param name="maxWidth">글이 이보다 넓으면 줄여서 그린다.</param>
    public static void Text(SpriteBatch b, string text, int x, int centerY, Color color, bool alignRight = false, float scale = 1f, int maxWidth = int.MaxValue, bool shadow = false, bool isBold = false)
    {
        Draw(b, text, x, centerY, alignRight ? 1f : 0f, color, scale, maxWidth, shadow, isBold);
    }

    /// <param name="maxWidth">글이 이보다 넓으면 줄여서 그린다.</param>
    /// <param name="shadow">배경 그림 위에서도 읽히도록 그림자를 넣는다.</param>
    public static void CenteredText(SpriteBatch b, string text, int centerX, int centerY, Color color, float scale = 1f, int maxWidth = int.MaxValue, bool shadow = false, bool isBold = false)
    {
        Draw(b, text, centerX, centerY, 0.5f, color, scale, maxWidth, shadow, isBold);
    }

    /// <summary>한 줄에 조금 넘치는 글은 줄여 그리고, 많이 넘치는 글은 크기를 지키며 왼쪽으로 흘려 보여준다.</summary>
    /// <param name="time">글이 흐르기 시작한 뒤 지난 시간(초). 처음에는 잠시 멈춰 있다.</param>
    /// <param name="isCentered">자리에 들어가는 글을 가운데에 둘지.</param>
    public static void Marquee(SpriteBatch b, string text, int x, int width, int centerY, Color color, double time, bool isCentered = false, bool isBold = false)
    {
        int textWidth = (int)GetTextWidth(text);
        if (textWidth * MarqueeShrink <= width)
        {
            Draw(b, text, isCentered ? x + width / 2 : x, centerY, isCentered ? 0.5f : 0f, color, 1f, width, shadow: false, isBold);
            return;
        }

        // 끝까지 흐르면 같은 글이 뒤따라 들어와 처음 모습으로 이어진다
        int distance = textWidth + MarqueeGap;
        double elapsed = time % (MarqueePause + distance / MarqueeSpeed);
        int offset = (int)(Math.Max(0, elapsed - MarqueePause) * MarqueeSpeed);
        foreach (int start in new[] { x - offset, x - offset + distance })
        {
            for (int i = 0; i < text.Length; i++)
            {
                string letter = text[i].ToString();
                int left = start + (int)GetTextWidth(text[..i]);
                int right = left + (int)GetTextWidth(letter);
                // 자리 밖으로 나가는 글자는 잘리는 대신 흐려지며 사라진다
                float alpha = Math.Min(1f - (x - left) / (float)MarqueeFade, (x + width + MarqueeFade / 2 - right) / (float)MarqueeFade);
                if (letter != " " && alpha > 0f)
                    Draw(b, letter, left, centerY, 0f, color * Math.Min(1f, alpha), 1f, int.MaxValue, shadow: false, isBold);
            }
        }
    }

    /// <summary>폭에 맞춰 줄을 나눈다. 낱말이 한 줄보다 길거나 띄어쓰기가 없는 언어는 글자에서 나눈다.</summary>
    public static string[] Wrap(string text, int width, float scale = 1f)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.Replace("\r", "").Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' '))
            {
                string longer = line == "" ? word : $"{line} {word}";
                if (GetTextWidth(longer, scale) <= width)
                {
                    line = longer;
                    continue;
                }
                if (line != "")
                    lines.Add(line);
                line = word;
                while (line.Length > 1 && GetTextWidth(line, scale) > width)
                {
                    int length = line.Length - 1;
                    while (length > 1 && GetTextWidth(line[..length], scale) > width)
                        length--;
                    lines.Add(line[..length]);
                    line = line[length..];
                }
            }
            lines.Add(line);
        }
        return lines.ToArray();
    }

    /// <summary>한 줄에 들어가지 않는 글의 뒤를 줄인다.</summary>
    public static string Shorten(string text, int width, float scale = 1f)
    {
        if (GetTextWidth(text, scale) <= width)
            return text;
        while (text.Length > 0 && GetTextWidth(text + "...", scale) > width)
            text = text[..^1];
        return text + "...";
    }

    /// <param name="align">0이면 <paramref name="x"/>에서 시작하고, 0.5면 가운데, 1이면 거기에서 끝난다.</param>
    private static void Draw(SpriteBatch b, string text, int x, int centerY, float align, Color color, float scale, int maxWidth, bool shadow, bool isBold)
    {
        scale *= TextScale;
        if (Theme.IsPixel && PixelFont.Find(text, PixelTextHeight * scale, maxWidth) is { } pixel)
        {
            float pixelScale = Math.Min(pixel.Scale, maxWidth / Math.Max(1f, pixel.Font.Measure(text)));
            int left = (int)(x - pixel.Font.Measure(text) * pixelScale * align);
            int top = (int)(centerY - pixel.Font.Height * pixelScale / 2);
            if (shadow)
                pixel.Font.Draw(b, text, left + pixel.Scale, top + pixel.Scale, Color.Black * 0.4f, pixelScale);
            pixel.Font.Draw(b, text, left, top, color, pixelScale);
            // 굵은 글씨는 한 픽셀 옆에 겹쳐 그린다
            if (isBold)
                pixel.Font.Draw(b, text, left + pixel.Scale, top, color, pixelScale);
            return;
        }

        scale *= Theme.TextSize;
        SpriteFont font = Game1.smallFont;
        if (scale > LargeScale)
        {
            font = Game1.dialogueFont;
            scale *= (float)Game1.smallFont.LineSpacing / font.LineSpacing;
        }
        scale = Math.Min(scale, maxWidth / Math.Max(1f, font.MeasureString(text).X));
        Vector2 size = font.MeasureString(text) * scale;
        var position = new Vector2(x - size.X * align, centerY - size.Y * GlyphCenter);
        if (shadow)
            b.DrawString(font, text, position + new Vector2(0f, 2f), new Color(10, 60, 110) * 0.55f, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
        b.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
    }
}
