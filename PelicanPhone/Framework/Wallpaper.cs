using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰 배경화면. 코드로 그리는 기본 배경이거나 사용자가 넣은 그림이다.</summary>
internal sealed class Wallpaper
{
    private const string Folder = "wallpapers";

    /// <summary>기본 배경에 얹는 무늬.</summary>
    private enum Pattern { Ocean, Hills, Sun, Stars, Petals, Trees, Snow }

    private static readonly Wallpaper[] BuiltIn =
    {
        new("sky", new Color(48, 170, 255), new Color(32, 146, 246), Pattern.Ocean),
        new("day", new Color(92, 158, 206), new Color(176, 216, 162), Pattern.Hills),
        new("sunset", new Color(108, 72, 128), new Color(248, 164, 106), Pattern.Sun),
        new("night", new Color(18, 22, 52), new Color(64, 74, 128), Pattern.Stars),
        new("blossom", new Color(214, 126, 158), new Color(246, 200, 202), Pattern.Petals),
        new("forest", new Color(134, 184, 160), new Color(74, 122, 92), Pattern.Trees),
        new("winter", new Color(108, 144, 184), new Color(206, 224, 238), Pattern.Snow)
    };

    /// <summary>바다 그림의 오른쪽 끝까지 흘러갈 수 있는 거리.</summary>
    private const int MaxDrift = 560;

    private readonly Color Top;
    private readonly Color Bottom;
    private readonly Pattern Decoration;
    private readonly Texture2D? Image;

    /// <summary>설정에 저장하는 이름. 사용자 그림은 파일 이름이다.</summary>
    public string Id { get; }

    /// <summary>날씨에 따라 하늘이 달라지는 배경인지.</summary>
    public bool HasSky => this.Decoration == Pattern.Ocean && !this.IsImage;

    public bool IsImage => this.Image is not null;

    private Wallpaper(string id, Color top, Color bottom, Pattern decoration)
    {
        this.Id = id;
        this.Top = top;
        this.Bottom = bottom;
        this.Decoration = decoration;
    }

    private Wallpaper(string id, Texture2D image)
    {
        this.Id = id;
        this.Image = image;
    }

    /// <summary>기본 배경과 <c>wallpapers</c> 폴더의 PNG 그림을 모두 불러온다.</summary>
    public static List<Wallpaper> LoadAll(IModHelper helper, IMonitor monitor)
    {
        var wallpapers = new List<Wallpaper>(BuiltIn);
        DirectoryInfo folder = Directory.CreateDirectory(Path.Combine(helper.DirectoryPath, Folder));
        foreach (FileInfo file in folder.GetFiles("*.png").OrderBy(file => file.Name))
        {
            try
            {
                wallpapers.Add(new Wallpaper(file.Name, helper.ModContent.Load<Texture2D>($"{Folder}/{file.Name}")));
            }
            catch (Exception ex)
            {
                monitor.Log($"Can't load the wallpaper '{file.Name}'.\n{ex}", LogLevel.Warn);
            }
        }
        return wallpapers;
    }

    /// <summary>기본 배경을 이름으로 가져온다.</summary>
    public static Wallpaper GetBuiltIn(string id)
    {
        return Array.Find(BuiltIn, wallpaper => wallpaper.Id == id)!;
    }

    /// <param name="clip">기본 배경은 이 밖으로 그리지 않는다.</param>
    /// <param name="drift">구름이 흘러간 거리(그림의 픽셀 단위). 오른쪽으로 한 픽셀까지 넘쳐 그릴 수 있다.</param>
    public void Draw(SpriteBatch b, Rectangle area, Rectangle? clip = null, double drift = 0)
    {
        if (this.Image is not null)
        {
            b.Draw(this.Image, area, GetCoverSource(this.Image, area), Color.White);
            return;
        }

        if (this.Decoration == Pattern.Ocean)
        {
            // 게임의 바다 그림에서 뭉게구름이 잘 보이는 곳
            Rectangle source = area.Height > area.Width
                ? new Rectangle(822, 220, 146 * area.Width / area.Height, 146)
                : new Rectangle(761, 258, 210, 210 * area.Height / area.Width);
            if (drift > 0)
            {
                // 픽셀 사이의 움직임도 보이도록 한 줄 더 그리고 왼쪽으로 조금씩 민다
                drift = Math.Min(drift, MaxDrift);
                float scale = (float)area.Width / source.Width;
                area.X -= (int)(drift % 1 * scale);
                area.Width += (int)scale;
                source.X += (int)drift;
                source.Width++;
            }
            b.Draw(Game1.content.Load<Texture2D>("LooseSprites/Cloudy_Ocean_BG"), area, source, Color.White);
            return;
        }

        const int bands = 24;
        for (int i = 0; i < bands; i++)
        {
            int top = area.Height * i / bands;
            int bottom = area.Height * (i + 1) / bands;
            PhoneDraw.Fill(b, Rectangle.Intersect(new Rectangle(area.X, area.Y + top, area.Width, bottom - top), clip ?? area), Color.Lerp(this.Top, this.Bottom, i / (bands - 1f)));
        }
        this.DrawDecoration(b, area, clip ?? area);
    }

    /// <summary>영역을 꽉 채우도록 그림의 가운데를 잘라낸다.</summary>
    private static Rectangle GetCoverSource(Texture2D image, Rectangle area)
    {
        int width = Math.Min(image.Width, image.Height * area.Width / area.Height);
        int height = Math.Min(image.Height, image.Width * area.Height / area.Width);
        return new Rectangle((image.Width - width) / 2, (image.Height - height) / 2, width, height);
    }

    /// <summary>무늬를 그린다. 위치는 가로 60칸, 세로 100칸으로 나눈 자리다.</summary>
    private void DrawDecoration(SpriteBatch b, Rectangle area, Rectangle clip)
    {
        void Block(int x, int y, int width, int height, Color color)
        {
            int left = area.X + area.Width * x / 60;
            int top = area.Y + area.Height * y / 100;
            var block = new Rectangle(left, top, area.X + area.Width * (x + width) / 60 - left, area.Y + area.Height * (y + height) / 100 - top);
            PhoneDraw.Fill(b, Rectangle.Intersect(block, clip), color);
        }

        // 물결치는 땅: 칸마다 높이를 달리한다
        void Ground(int height, double wave, double shift, Color color)
        {
            for (int x = 0; x < 60; x += 2)
            {
                int top = 100 - height - (int)Math.Round(3 * Math.Sin(x * wave + shift));
                Block(x, top, 2, 100 - top, color);
            }
        }

        // 매번 같은 자리에 흩뿌린다
        void Scatter(int count, int maxY, int width, int height, Color color)
        {
            var random = new Random(7);
            for (int i = 0; i < count; i++)
                Block(random.Next(58), random.Next(maxY), width, height, color * (0.5f + random.Next(6) * 0.1f));
        }

        switch (this.Decoration)
        {
            case Pattern.Hills:
                Ground(20, 0.11, 0, new Color(126, 184, 112));
                Ground(11, 0.16, 2, new Color(94, 156, 84));
                break;
            case Pattern.Sun:
                Block(22, 60, 16, 16, new Color(255, 214, 132));
                Block(20, 63, 20, 10, new Color(255, 214, 132));
                Ground(24, 0.09, 1, new Color(94, 62, 96));
                Ground(12, 0.17, 3, new Color(62, 42, 72));
                break;
            case Pattern.Stars:
                Scatter(46, 78, 1, 1, Color.White);
                Block(41, 64, 6, 6, new Color(250, 240, 196));
                Block(40, 65, 8, 4, new Color(250, 240, 196));
                Ground(12, 0.13, 1, new Color(14, 18, 38));
                break;
            case Pattern.Petals:
                Scatter(40, 96, 2, 1, new Color(252, 232, 238));
                break;
            case Pattern.Trees:
                for (int x = 1; x < 60; x += 10)
                {
                    int top = 66 + x * 7 % 9;
                    for (int i = 0; i < 4; i++)
                        Block(x + 3 - i, top + i * 5, 2 + i * 2, 5, new Color(40, 86, 66));
                    Block(x + 3, top + 20, 2, 100 - top - 20, new Color(74, 56, 44));
                }
                Ground(8, 0.14, 0, new Color(48, 92, 62));
                break;
            case Pattern.Snow:
                Scatter(44, 90, 1, 1, Color.White);
                Ground(14, 0.1, 2, new Color(238, 246, 252));
                break;
        }
    }
}
