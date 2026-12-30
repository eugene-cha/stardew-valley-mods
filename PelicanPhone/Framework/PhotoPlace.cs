using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using xTile.Layers;
using xTile.Tiles;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>사진을 찍은 곳. 게임 지도의 그림 조각을 그대로 그려서, 마을을 바꾸는 모드가 있으면 바뀐 모습이 나온다.</summary>
public sealed class PhotoPlace
{
    private const int TileSize = 16;

    /// <summary>아래에 깔리는 것부터 그린다. 이름 뒤에 숫자가 붙은 층도 있다.</summary>
    private static readonly string[] Ground = { "Back", "Buildings" };

    private static readonly Dictionary<string, bool> KnownTextures = new();

    public string Location { get; set; } = "";

    /// <summary>지도 대신 쓰는 먼 풍경 (<see cref="PhotoView"/>).</summary>
    public string? View { get; set; }

    /// <summary>사진 가운데의 칸. 주민이 여기에 선다. 먼 풍경이면 가운데에 둘 그림의 픽셀이다.</summary>
    public int X { get; set; }
    public int Y { get; set; }

    public int Time { get; set; }
    public Season Season { get; set; }
    public bool IsRaining { get; set; }
    public bool IsSnowing { get; set; }

    /// <summary>지도가 있는지. 장소를 더한 모드가 지워지면 없다.</summary>
    public bool Exists()
    {
        if (this.View is not null)
            return PhotoView.Get(this.View) is { } view && HasTexture(view.Texture);
        return Game1.getLocationFromName(this.Location)?.Map is not null;
    }

    /// <param name="scale">지도 그림의 픽셀 하나를 그릴 크기.</param>
    /// <param name="drawPeople">서 있는 칸의 위치를 배율과 함께 받아 주민을 그린다. 앞쪽의 물건에는 가려진다.</param>
    public void Draw(SpriteBatch b, Rectangle area, float scale, Rectangle clip, Action<Point, float>? drawPeople = null)
    {
        if (this.View is not null)
        {
            this.DrawView(b, area, scale / 1.5f, clip, PhotoView.Get(this.View)!, drawPeople);
            return;
        }

        GameLocation location = Game1.getLocationFromName(this.Location);
        var layers = location.Map.Layers.OrderBy(GetOrder).ToList();
        int size = (int)(TileSize * scale);

        // 사진이 지도 밖으로 나가지 않게 하고, 지도가 더 작으면 가운데에 둔다
        int Place(int tile, int mapTiles, int start, int length)
        {
            int position = start + length / 2 - tile * size - size / 2;
            int end = start + length - mapTiles * size;
            return end > start ? (start + end) / 2 : Math.Clamp(position, end, start);
        }
        int left = Place(this.X, layers[0].LayerWidth, area.X, area.Width);
        int top = Place(this.Y, layers[0].LayerHeight, area.Y, area.Height);

        var textures = new Dictionary<TileSheet, Texture2D?>();
        void DrawRows(Func<string, bool> isIncluded, int firstRow, int lastRow)
        {
            firstRow = Math.Max(firstRow, (clip.Y - top) / size);
            lastRow = Math.Min(lastRow, (clip.Bottom - 1 - top) / size);
            foreach (Layer layer in layers.Where(layer => isIncluded(GetName(layer))))
            {
                for (int y = firstRow; y <= Math.Min(lastRow, layer.LayerHeight - 1); y++)
                {
                    for (int x = Math.Max(0, (clip.X - left) / size); x <= Math.Min((clip.Right - 1 - left) / size, layer.LayerWidth - 1); x++)
                    {
                        if (layer.Tiles[x, y] is not { } tile)
                            continue;
                        if (!textures.TryGetValue(tile.TileSheet, out Texture2D? texture))
                            textures[tile.TileSheet] = texture = this.LoadTexture(location, tile.TileSheet);
                        if (texture is null)
                            continue;
                        xTile.Dimensions.Rectangle source = tile.TileSheet.GetTileImageBounds(tile.TileIndex);
                        PhoneDraw.Pixels(b, texture, new Rectangle(source.X, source.Y, source.Width, source.Height), left + x * size, top + y * size, scale, clip);
                    }
                }
            }
        }

        PhoneDraw.Fill(b, clip, Color.Black);
        DrawRows(name => Ground.Contains(name), 0, int.MaxValue);
        DrawRows(name => name == "Front", 0, this.Y - 1);
        drawPeople?.Invoke(new Point(left + this.X * size, top + this.Y * size), scale);
        DrawRows(name => name == "Front", this.Y, int.MaxValue);
        DrawRows(name => name == "AlwaysFront", 0, int.MaxValue);
        if (location.IsOutdoors)
            this.DrawWeather(b, area, scale, clip);
    }

    /// <summary>먼 풍경을 사진에 빈틈없이 채운다. 그림이 사진보다 작으면 망원경으로 본 것처럼 둘레가 검다.</summary>
    /// <param name="scale">큰 사진이면 2.</param>
    private void DrawView(SpriteBatch b, Rectangle area, float scale, Rectangle clip, PhotoView view, Action<Point, float>? drawPeople)
    {
        scale *= view.Zoom;
        // 세로로 긴 배경화면에서는 그림을 더 키운다
        if (area.Height > area.Width)
            scale = Math.Max(scale, (float)area.Height / view.Area.Height);
        int Place(int focus, int first, int length, int start, int areaLength)
        {
            int position = (int)(start + areaLength / 2 - (focus - first) * scale);
            int end = (int)(start + areaLength - length * scale);
            return end >= start ? (start + end) / 2 : Math.Clamp(position, end, start);
        }
        Point focus = view.Spot ?? new Point(this.X, this.Y);
        int left = Place(focus.X, view.Area.X, view.Area.Width, area.X, area.Width);
        int top = Place(focus.Y, view.Area.Y, view.Area.Height, area.Y, area.Height);

        PhoneDraw.Fill(b, clip, Color.Black);
        PhoneDraw.Pixels(b, Game1.content.Load<Texture2D>(view.Texture), view.Area, left, top, scale, clip);
        if (view.Spot is { } spot)
            drawPeople?.Invoke(new Point(left + (int)((spot.X - view.Area.X) * scale), top + (int)((spot.Y - view.Area.Y) * scale)), scale);
        if (this.Time is >= 1800 and < 2000)
            PhoneDraw.Fill(b, clip, new Color(255, 96, 40) * 0.38f);
    }

    private void DrawWeather(SpriteBatch b, Rectangle area, float scale, Rectangle clip)
    {
        // 눈은 겨울에만, 비는 겨울이 아닐 때만 내린다
        bool isSnowing = this.IsSnowing && this.Season == Season.Winter;
        bool isRaining = this.IsRaining && this.Season != Season.Winter;
        if (this.Time >= 2000)
            PhoneDraw.Fill(b, clip, new Color(12, 14, 62) * 0.5f);
        else if (this.Time >= 1800)
            PhoneDraw.Fill(b, clip, new Color(236, 108, 40) * 0.2f);
        else if (isRaining)
            PhoneDraw.Fill(b, clip, new Color(24, 44, 92) * 0.3f);
        if (!isRaining && !isSnowing)
            return;

        int pixel = (int)Math.Max(1, scale);
        var random = new Random(7);
        for (int i = 0; i < 60; i++)
        {
            int x = area.X + random.Next(area.Width);
            int y = area.Y + random.Next(area.Height);
            var drop = isRaining ? new Rectangle(x, y, pixel, pixel * 6) : new Rectangle(x, y, pixel * 2, pixel * 2);
            PhoneDraw.Fill(b, Rectangle.Intersect(drop, clip), isRaining ? new Color(170, 205, 240) * 0.6f : Color.White * 0.9f);
        }
    }

    /// <summary>찍은 계절의 그림을 가져온다. 그 계절의 그림이 없으면 지금 쓰는 그림을 쓴다.</summary>
    private Texture2D? LoadTexture(GameLocation location, TileSheet sheet)
    {
        string source = sheet.ImageSource;
        if (location.IsOutdoors && location.Name != "Desert")
        {
            string seasonal = GameLocation.GetSeasonalTilesheetName(source, this.Season.ToString().ToLowerInvariant());
            if (HasTexture(seasonal))
                source = seasonal;
        }
        return HasTexture(source) ? Game1.content.Load<Texture2D>(source) : null;
    }

    /// <summary>그림이 있는지 한 번만 찾아본다.</summary>
    private static bool HasTexture(string name)
    {
        if (!KnownTextures.TryGetValue(name, out bool exists))
            KnownTextures[name] = exists = Game1.content.DoesAssetExist<Texture2D>(name);
        return exists;
    }

    /// <summary>층 이름에서 뒤의 숫자를 뗀다 (<c>Back2</c>, <c>Front-1</c>).</summary>
    internal static string GetName(Layer layer)
    {
        return layer.Id.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd('-');
    }

    /// <summary>이름이 같은 층은 뒤의 숫자 순서로 그린다.</summary>
    private static int GetOrder(Layer layer)
    {
        string name = GetName(layer);
        int.TryParse(layer.Id[name.Length..], out int order);
        return Array.IndexOf(Ground, name) * 1000 + order;
    }
}
