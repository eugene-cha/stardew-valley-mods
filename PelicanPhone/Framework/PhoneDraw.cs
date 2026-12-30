using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰 화면을 그릴 때 함께 쓰는 도구.</summary>
internal static class PhoneDraw
{
    /// <summary>설정 앱에서 고른 글자 크기. 휴대폰의 모든 글에 곱한다.</summary>
    public static float TextScale { get; set; } = 1f;

    /// <summary>글 한 줄의 높이.</summary>
    public static int GetLineHeight(float scale = 1f)
    {
        return (int)(Game1.smallFont.LineSpacing * scale * TextScale);
    }

    public static float GetTextWidth(string text, float scale = 1f)
    {
        return Game1.smallFont.MeasureString(text).X * scale * TextScale;
    }

    public static void Fill(SpriteBatch b, Rectangle area, Color color)
    {
        b.Draw(Game1.staminaRect, area, color);
    }

    /// <summary>모서리를 픽셀 모양으로 깎은 사각형을 채운다.</summary>
    /// <param name="clip">이 밖으로는 그리지 않는다.</param>
    public static void FillRounded(SpriteBatch b, Rectangle area, Color color, Rectangle? clip = null)
    {
        const int corner = 8;
        foreach (Rectangle part in new[]
        {
            new Rectangle(area.X + corner, area.Y, area.Width - corner * 2, corner),
            new Rectangle(area.X, area.Y + corner, area.Width, area.Height - corner * 2),
            new Rectangle(area.X + corner, area.Bottom - corner, area.Width - corner * 2, corner)
        })
            Fill(b, Rectangle.Intersect(part, clip ?? area), color);
    }

    /// <summary>그림을 정사각형 크기에 맞춰 가운데에 그린다.</summary>
    public static void Sprite(SpriteBatch b, Texture2D texture, Rectangle source, Point center, int size)
    {
        float scale = (float)size / Math.Max(source.Width, source.Height);
        var position = new Vector2(center.X - source.Width * scale / 2, center.Y - source.Height * scale / 2);
        b.Draw(texture, position, source, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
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

    public static void Text(SpriteBatch b, string text, int x, int centerY, Color color, bool alignRight = false, float scale = 1f)
    {
        scale *= TextScale;
        Vector2 size = Game1.smallFont.MeasureString(text) * scale;
        var position = new Vector2(alignRight ? x - size.X : x, centerY - size.Y / 2);
        b.DrawString(Game1.smallFont, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
    }

    /// <param name="maxWidth">글이 이보다 넓으면 줄여서 그린다.</param>
    /// <param name="shadow">배경 그림 위에서도 읽히도록 그림자를 넣는다.</param>
    public static void CenteredText(SpriteBatch b, SpriteFont font, string text, int centerX, int centerY, Color color, float scale = 1f, int maxWidth = int.MaxValue, bool shadow = false)
    {
        scale = Math.Min(scale * TextScale, maxWidth / Math.Max(1f, font.MeasureString(text).X));
        Vector2 size = font.MeasureString(text) * scale;
        var position = new Vector2(centerX - size.X / 2, centerY - size.Y / 2);
        if (shadow)
        {
            // 밝은 배경에서도 읽히도록 두 겹으로 진하게 넣는다
            b.DrawString(font, text, position + new Vector2(3f, 3f), Color.Black * 0.45f, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
            b.DrawString(font, text, position + new Vector2(1f, 2f), Color.Black * 0.6f, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
        }
        b.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
    }
}
