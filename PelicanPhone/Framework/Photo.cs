using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.ItemTypeDefinitions;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>주민이 보낸 사진. 게임에 있는 그림을 조합해 그리므로 무엇을 찍었는지만 저장한다.</summary>
public sealed class Photo
{
    public enum Scene
    {
        /// <summary>계절과 시간에 맞는 풍경 앞의 셀카.</summary>
        Selfie,

        /// <summary>집에서 찍은 모습. 선물이 있으면 탁자에 올려둔다.</summary>
        Home,

        /// <summary>선물만 가까이 찍은 사진.</summary>
        Gift,

        /// <summary>플레이어가 카메라로 찍은 게임 화면.</summary>
        Camera
    }

    /// <summary>작은 사진의 크기. 큰 사진은 두 배다.</summary>
    public const int Width = 224;
    public const int Height = 160;

    private const int Border = 7;
    private const int WallHeight = 28;

    /// <summary>카메라 사진에서 보여줄 범위 (게임 그림의 픽셀 단위).</summary>
    private const int FrameWidth = 140;
    private const int FrameHeight = 98;

    /// <summary>게임의 벽지와 바닥 중 어느 주민의 집에나 어울리는 것.</summary>
    private static readonly int[] Walls = { 0, 7, 8, 11, 18, 52, 97, 98, 99, 100 };
    private static readonly int[] Floors = { 0, 1, 5, 9, 11, 17, 18, 20 };

    private static readonly JsonSerializerOptions JsonOptions = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

    private NPC? CachedNpc;

    public Scene Kind { get; set; }
    public string NpcName { get; set; } = "";

    /// <summary>함께 찍은 선물. 셀카에는 없을 수 있다.</summary>
    public string? ItemId { get; set; }

    public bool IsHappy { get; set; }

    /// <summary>찍을 때의 풍경 (기본 배경화면 이름).</summary>
    public string Scenery { get; set; } = "day";

    /// <summary>카메라로 찍은 그림의 파일 이름 (<see cref="PhotoFiles"/>).</summary>
    public string? File { get; set; }

    /// <summary>카메라로 찍은 그림에서 가운데에 둘 곳.</summary>
    public int FocusX { get; set; }
    public int FocusY { get; set; }

    /// <summary>카메라에 찍힌 주민.</summary>
    public List<string> People { get; set; } = new();

    [JsonIgnore]
    public NPC? Npc => this.CachedNpc ??= Game1.getCharacterFromName(this.NpcName);

    /// <summary>선물에 대한 답장에 붙일 사진을 찍는다. 선물이 마음에 들수록 자주 찍는다.</summary>
    /// <param name="mood">선물에 대한 기분 (<see cref="IGiftDeliveryApi.TryGetReplyGift"/>).</param>
    public static Photo? TryTakeWithGift(string npcName, string itemId, string mood)
    {
        int chance = mood switch
        {
            "love" or "birthday" => 60,
            "like" => 35,
            "neutral" => 15,
            _ => 0
        };
        if (Game1.random.Next(100) >= chance)
            return null;

        var kind = (Scene)Game1.random.Next(3);
        if (kind == Scene.Selfie && Game1.isRaining)
            kind = Scene.Home;
        return new Photo { Kind = kind, NpcName = npcName, ItemId = itemId, IsHappy = mood != "neutral", Scenery = GetScenery(Game1.timeOfDay) };
    }

    public static Photo TakeSelfie(string npcName)
    {
        return TakeSelfie(npcName, Game1.timeOfDay);
    }

    /// <param name="time">찍는 시각. 풍경의 하늘이 달라진다.</param>
    public static Photo TakeSelfie(string npcName, int time)
    {
        return new Photo { Kind = Scene.Selfie, NpcName = npcName, IsHappy = true, Scenery = GetScenery(time) };
    }

    /// <summary>다른 모드에 넘겨줄 글로 바꾼다.</summary>
    public string Serialize()
    {
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    public static Photo Parse(string text)
    {
        return JsonSerializer.Deserialize<Photo>(text, JsonOptions)!;
    }

    /// <summary>같은 모습의 사진인지. 세이브를 불러오면 같은 사진도 다른 객체가 된다.</summary>
    public bool IsSame(Photo other)
    {
        return (this.Kind, this.NpcName, this.ItemId, this.IsHappy, this.Scenery, this.File) == (other.Kind, other.NpcName, other.ItemId, other.IsHappy, other.Scenery, other.File);
    }

    /// <summary>흰 테두리가 있는 사진을 그린다.</summary>
    /// <param name="unit">1이면 작은 사진, 2면 큰 사진.</param>
    /// <param name="clip">이 밖으로는 그리지 않는다. 테두리의 한두 픽셀은 넘칠 수 있다.</param>
    public void Draw(SpriteBatch b, int x, int y, int unit, Rectangle clip)
    {
        int border = Border * unit;
        var frame = new Rectangle(x, y, Width * unit, Height * unit);
        var area = new Rectangle(x + border, y + border, frame.Width - border * 2, frame.Height - border * 2);
        Rectangle visible = Rectangle.Intersect(area, clip);
        if (visible.Height > 0)
            this.DrawScene(b, area, unit, visible);

        // 테두리를 나중에 그려 사진 밖으로 넘친 그림을 덮는다
        foreach (Rectangle side in new[]
        {
            new Rectangle(x, y, frame.Width, border),
            new Rectangle(x, area.Bottom, frame.Width, border),
            new Rectangle(x, y, border, frame.Height),
            new Rectangle(area.Right, y, border, frame.Height)
        })
            PhoneDraw.Fill(b, Rectangle.Intersect(side, clip), Color.White);
    }

    /// <summary>배경화면으로 쓸 수 있게 세로로 긴 화면을 채워 그린다.</summary>
    public void DrawWallpaper(SpriteBatch b, Rectangle area)
    {
        this.DrawScene(b, area, 2, area);
    }

    private static string GetScenery(int time)
    {
        if (time >= 2000)
            return "night";
        if (time >= 1800)
            return "sunset";
        return Game1.season switch
        {
            Season.Spring => "blossom",
            Season.Fall => "forest",
            Season.Winter => "winter",
            _ => "day"
        };
    }

    private void DrawScene(SpriteBatch b, Rectangle area, int unit, Rectangle clip)
    {
        if (this.Kind == Scene.Camera)
        {
            this.DrawCamera(b, area, unit, clip);
            return;
        }

        // 모드가 지워져 주민이 없으면 풍경이나 선물만 보여준다
        if (this.Kind == Scene.Selfie)
            this.DrawSelfie(b, area, unit, clip);
        else if (this.Kind == Scene.Home && this.Npc is not null)
            this.DrawHome(b, area, unit, clip, this.Npc);
        else
            this.DrawGift(b, area, unit, clip);
    }

    /// <summary>그림 안에서 한 곳을 가운데로 하는 사진 범위. 그림 밖으로 나가지 않게 옮긴다.</summary>
    public static Rectangle GetFrame(Point focus, Point imageSize)
    {
        int width = Math.Min(FrameWidth, imageSize.X);
        int height = Math.Min(FrameHeight, imageSize.Y);
        int x = Math.Clamp(focus.X - width / 2, 0, imageSize.X - width);
        int y = Math.Clamp(focus.Y - height / 2, 0, imageSize.Y - height);
        return new Rectangle(x, y, width, height);
    }

    private void DrawCamera(SpriteBatch b, Rectangle area, int unit, Rectangle clip)
    {
        Texture2D? image = this.File is null ? null : PhotoFiles.Load(this.File);
        if (image is null)
        {
            Wallpaper.GetBuiltIn("day").Draw(b, area, clip);
            return;
        }

        if (area.Height > area.Width)
        {
            // 화면을 빈틈없이 채우도록 키우고, 찍은 대상이 가로로 가운데에 오게 한다
            int scale = (int)Math.Ceiling(Math.Max((area.Width - 2f) / image.Width, (area.Height - 2f) / image.Height));
            int x = Math.Clamp(area.Center.X - this.FocusX * scale, area.Right - image.Width * scale, area.X);
            PhoneDraw.Pixels(b, image, image.Bounds, x, area.Y, scale, clip);
        }
        else
            PhoneDraw.Pixels(b, image, GetFrame(new Point(this.FocusX, this.FocusY), new Point(image.Width, image.Height)), area.X, area.Y, 1.5f * unit, clip);
    }

    private void DrawSelfie(SpriteBatch b, Rectangle area, int unit, Rectangle clip)
    {
        Wallpaper.GetBuiltIn(this.Scenery).Draw(b, area, clip);
        if (this.Npc is not null)
        {
            // 세로 화면에서는 얼굴을 조금 더 크게, 가운데에 둔다. 선물이 없을 때도 가운데가 어울린다.
            bool isTall = area.Height > area.Width;
            int scale = isTall ? 5 : 2 * unit;
            int x = isTall || this.ItemId is null ? area.Center.X - 32 * scale : area.X + 12 * unit;
            Rectangle face = Game1.getSourceRectForStandardTileSheet(this.Npc.Portrait, this.IsHappy ? 1 : 0, 64, 64);
            PhoneDraw.Pixels(b, this.Npc.Portrait, face, x, area.Bottom - 64 * scale, scale, clip);
        }
        this.DrawItem(b, area.Right - 60 * unit, area.Bottom - 54 * unit, 3 * unit, clip);
    }

    private void DrawHome(SpriteBatch b, Rectangle area, int unit, Rectangle clip, NPC npc)
    {
        // 같은 주민의 집은 늘 같은 모습이다
        int scale = 3 * unit;
        int wall = Pick(Walls);
        Texture2D rooms = Game1.content.Load<Texture2D>("Maps/walls_and_floors");
        int floorY = area.Bottom - (area.Height > area.Width ? 62 * unit : area.Height - WallHeight * scale);
        for (int x = area.X; x < area.Right; x += 16 * scale)
        {
            // 벽지 한 장보다 벽이 높으면 위쪽 무늬를 이어 붙인다
            int y = floorY - 48 * scale;
            PhoneDraw.Pixels(b, rooms, new Rectangle(wall % 16 * 16, wall / 16 * 48, 16, 48), x, y, scale, clip);
            for (y -= 16 * scale; y > area.Y - 16 * scale; y -= 16 * scale)
                PhoneDraw.Pixels(b, rooms, new Rectangle(wall % 16 * 16, wall / 16 * 48, 16, 16), x, y, scale, clip);
        }
        this.DrawFloor(b, rooms, new Rectangle(area.X, floorY, area.Width, area.Bottom - floorY), scale, clip);

        // 주민과, 선물을 올려둔 탁자
        var body = new Rectangle(0, 0, npc.Sprite.SpriteWidth, npc.Sprite.SpriteHeight);
        int feetY = area.Bottom - 20 * unit;
        PhoneDraw.Pixels(b, npc.Sprite.Texture, body, area.Center.X - 63 * unit, feetY - body.Height * scale, scale, clip);

        if (this.ItemId is null)
            return;
        ParsedItemData table = ItemRegistry.GetDataOrErrorItem("(F)1391");
        Rectangle tableSource = table.GetSourceRect();
        int tableX = area.Center.X + 13 * unit;
        int tableY = feetY - tableSource.Height * scale;
        PhoneDraw.Pixels(b, table.GetTexture(), tableSource, tableX, tableY, scale, clip);
        this.DrawItem(b, tableX, tableY - 6 * scale, scale, clip);
    }

    private void DrawGift(SpriteBatch b, Rectangle area, int unit, Rectangle clip)
    {
        int centerY = area.Height > area.Width ? area.Bottom - 80 * unit : area.Center.Y;
        this.DrawFloor(b, Game1.content.Load<Texture2D>("Maps/walls_and_floors"), area, 3 * unit, clip);
        var shadow = new Rectangle(area.Center.X - 36 * unit, centerY + 36 * unit, 72 * unit, 12 * unit);
        PhoneDraw.Fill(b, Rectangle.Intersect(shadow, clip), Color.Black * 0.25f);
        this.DrawItem(b, area.Center.X - 48 * unit, centerY - 48 * unit, 6 * unit, clip);
    }

    private void DrawFloor(SpriteBatch b, Texture2D rooms, Rectangle area, int scale, Rectangle clip)
    {
        int floor = Pick(Floors);
        var source = new Rectangle(floor % 8 * 32, 336 + floor / 8 * 32, 32, 32);
        for (int y = area.Y; y < area.Bottom; y += 32 * scale)
        {
            for (int x = area.X; x < area.Right; x += 32 * scale)
                PhoneDraw.Pixels(b, rooms, source, x, y, scale, clip);
        }
    }

    private void DrawItem(SpriteBatch b, int x, int y, int scale, Rectangle clip)
    {
        if (this.ItemId is null)
            return;

        ParsedItemData data = ItemRegistry.GetDataOrErrorItem(this.ItemId);
        PhoneDraw.Pixels(b, data.GetTexture(), data.GetSourceRect(), x, y, scale, clip);
    }

    /// <summary>주민마다 늘 같은 것을 고른다.</summary>
    private int Pick(int[] options)
    {
        return options[(uint)Game1.hash.GetDeterministicHashCode(this.NpcName) % options.Length];
    }
}
