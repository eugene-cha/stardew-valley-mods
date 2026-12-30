using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>파스텔 위젯 모양에서 쓰는 픽셀 글꼴(Galmuri). 게임 글꼴과 달리 정수 배로만 키워 또렷하게 그린다.</summary>
internal sealed class PixelFont
{
    private sealed record FontData(int CellWidth, int CellHeight, string Chars, string Widths);

    /// <summary>글꼴 크기별로 쓰는 배율. 화면에서의 크기는 둘을 곱한 값이다.</summary>
    private static readonly (int Size, int Scale)[] Steps = { (10, 2), (12, 2), (15, 2), (12, 3), (12, 4), (12, 5), (12, 6) };

    private static readonly Dictionary<int, PixelFont> Fonts = new();
    private static IModHelper Helper = null!;

    private readonly Texture2D Texture;
    private readonly FontData Data;
    private readonly Dictionary<char, int> Indexes = new();

    public int Height => this.Data.CellHeight;

    private PixelFont(int size)
    {
        // 파일 이름은 글꼴의 이름을 따른다 (Galmuri9의 글자 크기는 10이다)
        string path = $"assets/fonts/galmuri{size - 1}";
        this.Texture = Helper.ModContent.Load<Texture2D>($"{path}.png");
        this.Data = JsonSerializer.Deserialize<FontData>(File.ReadAllText(Path.Combine(Helper.DirectoryPath, $"{path}.json")))!;
        for (int i = 0; i < this.Data.Chars.Length; i++)
            this.Indexes[this.Data.Chars[i]] = i;
    }

    public static void Initialize(IModHelper helper)
    {
        Helper = helper;
    }

    /// <summary>원하는 크기에 가장 가까운 글꼴을 고른다. 폭이 넘치면 더 작은 것을 고른다.</summary>
    /// <returns>이 글꼴에 없는 글자가 있으면 <c>null</c>.</returns>
    public static (PixelFont Font, int Scale)? Find(string text, float height, float maxWidth = float.MaxValue)
    {
        int step = 0;
        for (int i = 1; i < Steps.Length; i++)
        {
            if (Math.Abs(Steps[i].Size * Steps[i].Scale - height) < Math.Abs(Steps[step].Size * Steps[step].Scale - height))
                step = i;
        }
        while (true)
        {
            (int size, int scale) = Steps[step];
            if (!Fonts.TryGetValue(size, out PixelFont? font))
                Fonts[size] = font = new PixelFont(size);
            if (!text.All(font.Indexes.ContainsKey))
                return null;
            if (step == 0 || font.Measure(text) * scale <= maxWidth)
                return (font, scale);
            step--;
        }
    }

    public int Measure(string text)
    {
        return text.Sum(letter => this.Data.Widths[this.Indexes[letter]] - '0');
    }

    public void Draw(SpriteBatch b, string text, int x, int y, Color color, float scale)
    {
        int columns = this.Texture.Width / this.Data.CellWidth;
        float left = x;
        foreach (char letter in text)
        {
            int index = this.Indexes[letter];
            if (letter != ' ')
            {
                var source = new Rectangle(index % columns * this.Data.CellWidth, index / columns * this.Data.CellHeight, this.Data.CellWidth, this.Data.CellHeight);
                b.Draw(this.Texture, new Vector2(left, y), source, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
            }
            left += (this.Data.Widths[index] - '0') * scale;
        }
    }
}
