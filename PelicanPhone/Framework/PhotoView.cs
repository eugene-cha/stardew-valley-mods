using Microsoft.Xna.Framework;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>하늘이나 먼 풍경 사진. 게임의 이벤트와 화면에 쓰인 그림에서 잘라낸다.</summary>
/// <param name="Texture">게임 그림의 이름.</param>
/// <param name="Area">그림에서 쓸 부분. 사진보다 크면 찍을 때마다 다른 곳이 나온다.</param>
/// <param name="From">찍을 수 있는 첫 시각.</param>
/// <param name="To">이 시각부터는 찍지 않는다.</param>
internal sealed record PhotoView(string Name, string Texture, Rectangle Area, int From, int To)
{
    /// <summary>작은 사진의 배율.</summary>
    public float Zoom { get; init; } = 1f;

    /// <summary>주민이 설 칸의 왼쪽 위. 없으면 풍경만 찍거나 셀카를 찍는다.</summary>
    public Point? Spot { get; init; }

    /// <summary>산이 푸른 봄과 여름에만 찍는지.</summary>
    public bool IsGreen { get; init; }

    /// <summary>따로 정하지 않으면 이 주민만 찍는다.</summary>
    public string? Owner { get; init; }

    private const int Night = 2000;
    private const int Dawn = 600;
    private const int DayEnd = 2600;

    private static readonly PhotoView[] All =
    {
        new("stars", "Maps/nightSceneMaru", new Rectangle(0, 0, 480, 330), Night, DayEnd),
        new("telescope", "Maps/nightSceneMaru", new Rectangle(150, 400, 140, 98), Night, DayEnd) { Zoom = 1.5f, Spot = new Point(192, 466), Owner = "Maru" },
        new("comet", "Minigames/MaruComet", new Rectangle(0, 240, 143, 143), Night, DayEnd) { Owner = "Maru" },
        new("city", "Maps/sebastianMountainTiles", new Rectangle(10, 90, 260, 165), Night, DayEnd),
        new("cliff", "Maps/sebastianMountainTiles", new Rectangle(110, 166, 210, 146), Night, DayEnd) { Spot = new Point(238, 296), Owner = "Sebastian" },
        new("moon", "Maps/sebastianMountainTiles", new Rectangle(400, 0, 240, 170), Night, DayEnd),
        new("moonrise", "Maps/sebastianRideTiles", new Rectangle(100, 30, 265, 180), Night, DayEnd),
        new("night-ocean", "LooseSprites/Cloudy_Ocean_BG_Night", new Rectangle(0, 220, 1500, 190), Night, DayEnd),
        new("ocean", "LooseSprites/Cloudy_Ocean_BG", new Rectangle(0, 220, 1500, 190), Dawn, Night),
        new("sky", "LooseSprites/Cloudy_Ocean_BG", new Rectangle(0, 110, 1500, 190), Dawn, Night),
        new("hills", "LooseSprites/stardewPanorama", new Rectangle(0, 225, 640, 175), Dawn, Night) { IsGreen = true },
        new("mountains", "Maps/HarveyBalloonTiles", new Rectangle(100, 40, 650, 190), Dawn, Night) { IsGreen = true },
        new("valley", "Minigames/Intro", new Rectangle(0, 257, 240, 100), Dawn, Night) { Zoom = 1.5f, IsGreen = true }
    };

    public static PhotoView? Get(string? name)
    {
        return Array.Find(All, view => view.Name == name);
    }

    /// <summary>지금 찍을 수 있는 풍경을 고른다. 날이 궂으면 없다.</summary>
    /// <param name="name">찍을 풍경. 없으면 아무거나.</param>
    public static PhotoPlace? Find(string npcName, int time, string? name = null)
    {
        if (Game1.isRaining || Game1.isSnowing)
            return null;

        PhotoView[] views = All
            .Where(view => name is null ? view.Owner is null || view.Owner == npcName : view.Name == name)
            .Where(view => time >= view.From && time < view.To && (!view.IsGreen || Game1.season is Season.Spring or Season.Summer))
            .ToArray();
        if (views.Length == 0)
            return null;

        PhotoView view = views[Game1.random.Next(views.Length)];
        return new PhotoPlace
        {
            View = view.Name,
            X = view.Area.X + Game1.random.Next(view.Area.Width + 1),
            Y = view.Area.Y + Game1.random.Next(view.Area.Height + 1),
            Time = time,
            Season = Game1.season
        };
    }
}
