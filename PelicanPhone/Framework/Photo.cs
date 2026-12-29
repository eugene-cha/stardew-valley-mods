using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.ItemTypeDefinitions;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>답장에 붙은 사진. 게임에 있는 그림을 조합해 그리므로 모드로 추가된 주민도 사진을 보낼 수 있다.</summary>
internal sealed class Photo
{
    public enum Scene
    {
        /// <summary>계절과 시간에 맞는 풍경 앞의 셀카.</summary>
        Selfie,

        /// <summary>집에서 선물 옆에 선 모습.</summary>
        Home,

        /// <summary>선물만 가까이 찍은 사진.</summary>
        Gift
    }

    public const int Width = 448;
    public const int Height = 320;

    private const int Border = 14;
    private const int PortraitScale = 4;
    private const int PixelScale = 6;
    private const int WallHeight = 28;

    /// <summary>게임의 벽지와 바닥 중 어느 주민의 집에나 어울리는 것.</summary>
    private static readonly int[] Walls = { 0, 7, 8, 11, 18, 52, 97, 98, 99, 100 };
    private static readonly int[] Floors = { 0, 1, 5, 9, 11, 17, 18, 20 };

    private readonly Scene Kind;
    private readonly NPC Npc;
    private readonly string ItemId;
    private readonly bool IsHappy;
    private readonly Wallpaper Scenery;
    private readonly int Wall;
    private readonly int Floor;

    public Photo(Scene kind, NPC npc, string itemId, bool isHappy)
    {
        this.Kind = kind;
        this.Npc = npc;
        this.ItemId = itemId;
        this.IsHappy = isHappy;
        this.Scenery = Wallpaper.GetBuiltIn(GetSceneryId());

        // 같은 주민의 집은 늘 같은 모습이다
        var random = new Random(Game1.hash.GetDeterministicHashCode(npc.Name));
        this.Wall = Walls[random.Next(Walls.Length)];
        this.Floor = Floors[random.Next(Floors.Length)];
    }

    /// <summary>답장에 사진이 있으면 만든다. 선물이 마음에 들수록 사진이 자주 온다.</summary>
    /// <param name="replyId">같은 답장은 언제 봐도 결과가 같다.</param>
    /// <param name="mood">선물에 대한 기분 (<see cref="IGiftDeliveryApi.TryGetReplyGift"/>).</param>
    public static Photo? TryCreate(string replyId, NPC npc, string itemId, string mood)
    {
        int chance = mood switch
        {
            "love" or "birthday" => 60,
            "like" => 35,
            "neutral" => 15,
            _ => 0
        };
        var random = new Random(Game1.hash.GetDeterministicHashCode(replyId));
        if (random.Next(100) >= chance)
            return null;

        var kind = (Scene)random.Next(3);
        if (kind == Scene.Selfie && Game1.isRaining)
            kind = Scene.Home;
        return new Photo(kind, npc, itemId, isHappy: mood != "neutral");
    }

    /// <param name="clip">이 밖으로는 그리지 않는다. 테두리의 한두 픽셀은 넘칠 수 있다.</param>
    public void Draw(SpriteBatch b, int x, int y, Rectangle clip)
    {
        var area = new Rectangle(x + Border, y + Border, Width - Border * 2, Height - Border * 2);
        Rectangle visible = Rectangle.Intersect(area, clip);
        if (visible.Height > 0)
        {
            switch (this.Kind)
            {
                case Scene.Selfie:
                    this.DrawSelfie(b, area, visible);
                    break;
                case Scene.Home:
                    this.DrawHome(b, area, visible);
                    break;
                case Scene.Gift:
                    this.DrawGift(b, area, visible);
                    break;
            }
        }

        // 흰 테두리를 나중에 그려 사진 밖으로 넘친 그림을 덮는다
        foreach (Rectangle side in new[]
        {
            new Rectangle(x, y, Width, Border),
            new Rectangle(x, area.Bottom, Width, Border),
            new Rectangle(x, y, Border, Height),
            new Rectangle(area.Right, y, Border, Height)
        })
            PhoneDraw.Fill(b, Rectangle.Intersect(side, clip), Color.White);
    }

    private static string GetSceneryId()
    {
        if (Game1.timeOfDay >= 2000)
            return "night";
        if (Game1.timeOfDay >= 1800)
            return "sunset";
        return Game1.season switch
        {
            Season.Spring => "blossom",
            Season.Fall => "forest",
            Season.Winter => "winter",
            _ => "day"
        };
    }

    private void DrawSelfie(SpriteBatch b, Rectangle area, Rectangle clip)
    {
        this.Scenery.Draw(b, area, clip);
        Rectangle face = Game1.getSourceRectForStandardTileSheet(this.Npc.Portrait, this.IsHappy ? 1 : 0, 64, 64);
        PhoneDraw.Pixels(b, this.Npc.Portrait, face, area.X + 24, area.Bottom - 64 * PortraitScale, PortraitScale, clip);
        this.DrawItem(b, area.Right - 120, area.Bottom - 108, PixelScale, clip);
    }

    private void DrawHome(SpriteBatch b, Rectangle area, Rectangle clip)
    {
        Texture2D rooms = Game1.content.Load<Texture2D>("Maps/walls_and_floors");
        int floorY = area.Y + WallHeight * PixelScale;
        var wall = new Rectangle(this.Wall % 16 * 16, this.Wall / 16 * 48 + 48 - WallHeight, 16, WallHeight);
        for (int x = area.X; x < area.Right; x += 16 * PixelScale)
            PhoneDraw.Pixels(b, rooms, wall, x, area.Y, PixelScale, clip);
        this.DrawFloor(b, rooms, new Rectangle(area.X, floorY, area.Width, area.Bottom - floorY), clip);

        // 주민과, 선물을 올려둔 탁자
        var body = new Rectangle(0, 0, this.Npc.Sprite.SpriteWidth, this.Npc.Sprite.SpriteHeight);
        int feetY = area.Bottom - 40;
        PhoneDraw.Pixels(b, this.Npc.Sprite.Texture, body, area.X + 84, feetY - body.Height * PixelScale, PixelScale, clip);

        ParsedItemData table = ItemRegistry.GetDataOrErrorItem("(F)1391");
        Rectangle tableSource = table.GetSourceRect();
        int tableX = area.X + 236;
        int tableY = feetY - tableSource.Height * PixelScale;
        PhoneDraw.Pixels(b, table.GetTexture(), tableSource, tableX, tableY, PixelScale, clip);
        this.DrawItem(b, tableX, tableY - 6 * PixelScale, PixelScale, clip);
    }

    private void DrawGift(SpriteBatch b, Rectangle area, Rectangle clip)
    {
        const int scale = 12;
        this.DrawFloor(b, Game1.content.Load<Texture2D>("Maps/walls_and_floors"), area, clip);
        var shadow = new Rectangle(area.Center.X - 72, area.Center.Y + 72, 144, 24);
        PhoneDraw.Fill(b, Rectangle.Intersect(shadow, clip), Color.Black * 0.25f);
        this.DrawItem(b, area.Center.X - 8 * scale, area.Center.Y - 8 * scale, scale, clip);
    }

    private void DrawFloor(SpriteBatch b, Texture2D rooms, Rectangle area, Rectangle clip)
    {
        var floor = new Rectangle(this.Floor % 8 * 32, 336 + this.Floor / 8 * 32, 32, 32);
        for (int y = area.Y; y < area.Bottom; y += 32 * PixelScale)
        {
            for (int x = area.X; x < area.Right; x += 32 * PixelScale)
                PhoneDraw.Pixels(b, rooms, floor, x, y, PixelScale, clip);
        }
    }

    private void DrawItem(SpriteBatch b, int x, int y, int scale, Rectangle clip)
    {
        ParsedItemData data = ItemRegistry.GetDataOrErrorItem(this.ItemId);
        PhoneDraw.Pixels(b, data.GetTexture(), data.GetSourceRect(), x, y, scale, clip);
    }
}
