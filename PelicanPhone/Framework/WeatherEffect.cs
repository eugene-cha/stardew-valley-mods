using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>홈 화면에 내리는 비와 눈, 바람. 위치를 저장하지 않고 시각에서 바로 계산하므로 홈 화면을 그릴 때만 일한다.</summary>
internal static class WeatherEffect
{
    /// <summary>알갱이 하나가 차지하는 넓이. 좁은 자리에는 적게 그린다.</summary>
    private const int AreaPerPiece = 4500;
    private const int AreaPerPieceOnTile = 2400;

    /// <summary>번개가 치는 간격과 밝아지는 시간(초). 눈이 부시지 않게 드물고 은은하게 한다.</summary>
    private const double FlashInterval = 11;
    private const double FlashTime = 1.2;

    /// <summary>설정 앱에서 켜고 끈다.</summary>
    public static bool IsEnabled { get; set; } = true;

    /// <summary>날씨에 맞는 하늘색을 바다 배경에 덮는다.</summary>
    public static void DrawSky(SpriteBatch b, Rectangle area, string weather)
    {
        Color? color = weather switch
        {
            "Rain" => new Color(74, 92, 122) * 0.5f,
            "Storm" => new Color(48, 58, 88) * 0.62f,
            "Snow" => new Color(128, 146, 176) * 0.5f,
            "GreenRain" => new Color(54, 110, 78) * 0.5f,
            _ => null
        };
        if (color is not null)
            PhoneDraw.Fill(b, area, color.Value);
    }

    /// <summary>비, 눈, 꽃잎을 그린다.</summary>
    /// <param name="time">움직임을 정하는 시각(초).</param>
    /// <param name="isOnTile">밝은 조각 위라서 진한 색이 필요한지.</param>
    public static void Draw(SpriteBatch b, Rectangle area, string weather, double time, bool isOnTile = false)
    {
        int count = area.Width * area.Height / (isOnTile ? AreaPerPieceOnTile : AreaPerPiece);
        if (weather is "Rain" or "Storm" or "GreenRain")
        {
            Color color = weather == "GreenRain" ? new Color(176, 236, 150) : new Color(206, 228, 255);
            if (isOnTile)
                color = weather == "GreenRain" ? new Color(96, 160, 70) : new Color(92, 146, 214);
            DrawRain(b, area, time, count, color * 0.65f, isOnTile);
            double flash = time % FlashInterval;
            if (weather == "Storm" && flash < FlashTime)
                PhoneDraw.Fill(b, area, Color.White * (0.22f * (float)Math.Sin(flash / FlashTime * Math.PI)));
        }
        else if (weather == "Snow")
            DrawSnow(b, area, time, count);
        else if (weather == "Wind")
            DrawPetals(b, area, time, count / 2, Game1.season == Season.Fall ? new Color(214, 118, 48) : new Color(255, 158, 188));
    }

    private static void DrawRain(SpriteBatch b, Rectangle area, double time, int count, Color color, bool isOnTile)
    {
        const int length = 24;
        for (int i = 0; i < count; i++)
        {
            double speed = 520 + Spread(i, 3) * 240;
            int y = Wrap(Spread(i, 2) * 5000 + time * speed, area.Height + length) - length;
            int x = Wrap(Spread(i, 1) * 5000 - time * speed * 0.15, area.Width);
            if (isOnTile)
            {
                // 픽셀 모양에 맞춰 짧고 굵게 그린다
                Piece(b, area, x / 4 * 4, y / 4 * 4, 4, 12, color);
                continue;
            }
            // 비스듬한 빗줄기를 세 토막으로 그린다
            for (int part = 0; part < 3; part++)
                Piece(b, area, x - part * 2, y + part * 8, 2, 8, color);
        }
    }

    private static void DrawSnow(SpriteBatch b, Rectangle area, double time, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int size = Spread(i, 4) > 0.6 ? 6 : 4;
            double sway = Math.Sin(time * (0.5 + Spread(i, 5)) + i) * 14;
            int x = Wrap(Spread(i, 1) * 5000 + sway, area.Width);
            int y = Wrap(Spread(i, 2) * 5000 + time * (26 + size * 5), area.Height + size) - size;
            Piece(b, area, x, y, size, size, Color.White * 0.9f);
        }
    }

    private static void DrawPetals(SpriteBatch b, Rectangle area, double time, int count, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            double sway = Math.Sin(time * (0.8 + Spread(i, 5)) + i) * 22;
            int x = Wrap(Spread(i, 1) * 5000 - time * (60 + Spread(i, 3) * 60), area.Width + 12) - 12;
            int y = Wrap(Spread(i, 2) * 5000 + time * 22 + sway, area.Height);
            // 날리면서 뒤집히는 것처럼 가로와 세로를 번갈아 그린다
            bool isFlat = Math.Sin(time * 3 + i * 2) > 0;
            Piece(b, area, x, y, isFlat ? 12 : 8, isFlat ? 8 : 12, color * 0.9f);
            Piece(b, area, x + 2, y + 2, 4, 4, Color.White * 0.5f);
        }
    }

    private static void Piece(SpriteBatch b, Rectangle area, int x, int y, int width, int height, Color color)
    {
        Rectangle visible = Rectangle.Intersect(new Rectangle(area.X + x, area.Y + y, width, height), area);
        if (visible.Width > 0 && visible.Height > 0)
            PhoneDraw.Fill(b, visible, color);
    }

    private static int Wrap(double value, int length)
    {
        return (int)((value % length + length) % length);
    }

    /// <summary>알갱이마다 늘 같은, 고르게 흩어진 0~1 사이의 수.</summary>
    private static double Spread(int index, int channel)
    {
        double value = Math.Sin(index * 127.1 + channel * 311.7) * 43758.5453;
        return value - Math.Floor(value);
    }
}
