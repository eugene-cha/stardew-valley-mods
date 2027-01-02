using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Characters;
using StardewValley.ItemTypeDefinitions;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>주민이 보낸 사진. 게임에 있는 그림을 조합해 그리므로 무엇을 찍었는지만 저장한다.</summary>
public sealed class Photo
{
    public enum Scene
    {
        /// <summary>얼굴이 크게 나온 셀카.</summary>
        Selfie,

        /// <summary>장소를 모를 때 벽지와 바닥만으로 그리는 집.</summary>
        Home,

        /// <summary>선물만 가까이 찍은 사진.</summary>
        Gift,

        /// <summary>플레이어가 카메라로 찍은 게임 화면.</summary>
        Camera,

        /// <summary>누가 찍어준 전신사진. 선물이 있으면 들어 보인다.</summary>
        Snapshot,

        /// <summary>아무도 없는 풍경.</summary>
        View
    }

    /// <summary>작은 사진의 크기. 큰 사진은 두 배다.</summary>
    public const int Width = 228;
    public const int Height = 160;

    public const int Border = 7;

    /// <summary>격자에 놓는 사진의 크기. 게임 그림의 한 픽셀이 화면의 한 픽셀이 되어 뭉개지지 않는다.</summary>
    public const float ThumbnailUnit = 2f / 3;
    private const int WallHeight = 28;

    /// <summary>카메라 사진에서 보여줄 범위 (게임 그림의 픽셀 단위).</summary>
    private const int FrameWidth = 143;
    private const int FrameHeight = 98;

    /// <summary>게임의 벽지와 바닥 중 어느 주민의 집에나 어울리는 것.</summary>
    private static readonly int[] Walls = { 0, 7, 8, 11, 18, 52, 97, 98, 99, 100 };
    private static readonly int[] Floors = { 0, 1, 5, 9, 11, 17, 18, 20 };

    private static readonly JsonSerializerOptions JsonOptions = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

    private NPC? CachedNpc;
    private NPC? CachedFriend;

    public Scene Kind { get; set; }
    public string NpcName { get; set; } = "";

    /// <summary>함께 찍은 선물. 셀카에는 없을 수 있다.</summary>
    public string? ItemId { get; set; }

    public bool IsHappy { get; set; }

    /// <summary>찍은 곳. 0.13.0까지 찍은 사진과, 찍을 만한 곳을 찾지 못한 사진에는 없다.</summary>
    public PhotoPlace? Place { get; set; }

    /// <summary>함께 찍은 주민.</summary>
    public string? FriendName { get; set; }

    /// <summary>전신사진에서 보는 방향의 첫 그림 번호 (0 앞, 4 오른쪽, 8 뒤, 12 왼쪽).</summary>
    public int Pose { get; set; }

    /// <summary>전신사진을 가까이에서 찍었는지.</summary>
    public bool IsClose { get; set; }

    /// <summary>장소가 없을 때의 풍경 (기본 배경화면 이름).</summary>
    public string Scenery { get; set; } = "day";

    /// <summary>카메라로 찍은 그림의 파일 이름 (<see cref="PhotoFiles"/>).</summary>
    public string? File { get; set; }

    /// <summary>카메라로 찍은 그림에서 가운데에 둘 곳.</summary>
    public int FocusX { get; set; }
    public int FocusY { get; set; }

    /// <summary>카메라에 찍힌 주민.</summary>
    public List<string> People { get; set; } = new();

    [JsonIgnore]
    private NPC? Friend => this.FriendName is null ? null : this.CachedFriend ??= Game1.getCharacterFromName(this.FriendName) ?? FindChild(this.FriendName);

    [JsonIgnore]
    public NPC? Npc => this.CachedNpc ??= Game1.getCharacterFromName(this.NpcName);

    private static Child? FindChild(string name)
    {
        return Game1.player.getChildren().Find(child => child.Name == name);
    }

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

        return Take(npcName, "item", Game1.timeOfDay, itemId, isHappy: mood != "neutral");
    }

    /// <summary>주민의 사진을 찍는다. 같은 종류라도 장소와 구도가 그때그때 다르다.</summary>
    /// <param name="kind"><see cref="IPelicanPhoneApi.TakePhoto"/>의 종류.</param>
    public static Photo Take(string npcName, string kind, int time, string? itemId = null, string? locationName = null, string? friendName = null, bool isHappy = true)
    {
        var photo = new Photo { NpcName = npcName, ItemId = itemId, FriendName = friendName, IsHappy = isHappy, Scenery = GetScenery(time) };
        if (photo.Npc is { } npc)
        {
            photo.Place = locationName?.StartsWith('@') == true ? PhotoView.Find(npcName, time, locationName[1..]) ?? PhotoSpots.Find(npc, time)
                : locationName is not null ? PhotoSpots.FindIn(locationName, time) ?? PhotoSpots.Find(npc, time)
                : kind == "home" ? PhotoSpots.FindHome(npc, time)
                : (Game1.random.Next(100) < GetViewChance(kind, friendName) ? PhotoView.Find(npcName, time) : null) ?? PhotoSpots.Find(npc, time);
        }

        // 광고처럼 찍은 주민이 없으면 물건이나 장소만 찍는다. 지도를 바꾼 모드 때문에 볼만한 자리가 없는 장소는 물건으로 대신한다
        if (npcName == "")
        {
            photo.Place = PhotoSpots.FindIn(locationName, time);
            photo.Kind = itemId is not null && (kind == "item" || photo.Place is null) ? Scene.Gift : Scene.View;
            return photo;
        }

        int roll = Game1.random.Next(100);
        if (photo.Place is null)
            photo.Kind = kind == "home" || Game1.isRaining ? Scene.Home : kind == "item" && roll < 50 ? Scene.Gift : Scene.Selfie;
        else if (PhotoView.Get(photo.Place.View) is { } view)
            photo.Kind = view.Spot is not null && friendName is null ? Scene.Snapshot : kind == "any" && roll < 65 ? Scene.View : Scene.Selfie;
        else
        {
            photo.Kind = kind switch
            {
                "selfie" when roll < 60 => Scene.Selfie,
                "item" when roll < 40 => Scene.Gift,
                "item" when roll < 65 => Scene.Selfie,
                "any" when friendName is null && roll < 25 => Scene.View,
                "any" when roll < 60 => Scene.Selfie,
                _ => Scene.Snapshot
            };
        }

        // 아이는 얼굴 그림이 없어 전신사진만 찍는다
        if (friendName is not null && photo.Place is not null && FindChild(friendName) is not null)
            photo.Kind = Scene.Snapshot;

        // 둘이면 마주 보고, 혼자면 주로 앞을 본다
        if (photo.Kind == Scene.Snapshot)
        {
            photo.Pose = friendName is not null ? 4 : itemId is not null ? 0 : new[] { 0, 0, 0, 4, 8, 12 }[Game1.random.Next(6)];
            photo.IsClose = Game1.random.Next(2) == 0;
            // 먼 풍경 앞에서는 뒤돌아 서서 그쪽을 본다
            if (photo.Place!.View is not null)
                (photo.Pose, photo.IsClose) = (8, false);
        }
        return photo;
    }

    /// <summary>주민이 있는 곳 대신 하늘이나 먼 풍경을 찍을 확률.</summary>
    private static int GetViewChance(string kind, string? friendName)
    {
        return kind switch
        {
            "any" when friendName is null => 35,
            "selfie" when friendName is null => 15,
            _ => 0
        };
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
        return this.Serialize() == other.Serialize();
    }

    /// <summary>테두리가 있는 사진을 그린다.</summary>
    /// <param name="unit">1이면 작은 사진, 2면 큰 사진, <see cref="ThumbnailUnit"/>이면 사진첩의 격자에 놓는 사진.</param>
    /// <param name="clip">이 밖으로는 그리지 않는다. 테두리의 한두 픽셀은 넘칠 수 있다.</param>
    /// <param name="borderColor">테두리의 색. 없으면 흰색.</param>
    public void Draw(SpriteBatch b, int x, int y, float unit, Rectangle clip, Color? borderColor = null)
    {
        int border = GetBorder(unit);
        var frame = new Rectangle(x, y, (int)(Width * unit), (int)(Height * unit));
        Rectangle area = GetImageArea(x, y, unit);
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
            PhoneDraw.Fill(b, Rectangle.Intersect(side, clip), borderColor ?? Color.White);
    }

    /// <summary>테두리를 뺀 그림의 자리.</summary>
    public static Rectangle GetImageArea(int x, int y, float unit)
    {
        int border = GetBorder(unit);
        return new Rectangle(x + border, y + border, (int)(Width * unit) - border * 2, (int)(Height * unit) - border * 2);
    }

    private static int GetBorder(float unit)
    {
        return (int)Math.Ceiling(Border * unit);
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

    private void DrawScene(SpriteBatch b, Rectangle area, float unit, Rectangle clip)
    {
        if (this.Kind == Scene.Camera)
        {
            this.DrawCamera(b, area, unit, clip);
            return;
        }

        // 모드가 지워져 주민이나 장소가 없으면 남은 것만 보여준다
        bool hasPlace = this.Place?.Exists() == true;
        if (this.Kind is Scene.Snapshot or Scene.View && hasPlace)
            this.DrawSnapshot(b, area, unit, clip, this.Place!);
        else if (this.Kind is Scene.Selfie or Scene.View or Scene.Snapshot)
            this.DrawSelfie(b, area, unit, clip, hasPlace);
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

    private void DrawCamera(SpriteBatch b, Rectangle area, float unit, Rectangle clip)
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

    private void DrawSelfie(SpriteBatch b, Rectangle area, float unit, Rectangle clip, bool hasPlace)
    {
        if (hasPlace)
            this.Place!.Draw(b, area, 1.5f * unit, clip);
        else
            Wallpaper.GetBuiltIn(this.Scenery).Draw(b, area, clip);

        // 세로 화면에서는 얼굴을 조금 더 크게 둔다. 함께 찍은 주민과 선물은 오른쪽에 있다.
        bool isTall = area.Height > area.Width;
        float scale = isTall ? 5 : 2 * unit;
        int shift = this.ItemId is not null && !isTall ? (int)(18 * scale) : 0;
        if (this.Friend is not null)
        {
            // 둘이면 얼굴이 겹치지 않게 줄여서 나란히 둔다
            scale = isTall ? 3.5f : 1.5f * unit;
            shift = (int)(33 * scale);
        }
        if (this.Friend is not null)
            this.DrawFace(b, this.Friend, area.Center.X + shift, area.Bottom, scale, clip);
        if (this.Npc is not null)
            this.DrawFace(b, this.Npc, area.Center.X - shift, area.Bottom, scale, clip);
        this.DrawItem(b, area.Right - (int)(60 * unit), area.Bottom - (int)(54 * unit), 3 * unit, clip);
    }

    private void DrawFace(SpriteBatch b, NPC npc, int centerX, int bottom, float scale, Rectangle clip)
    {
        Rectangle face = Game1.getSourceRectForStandardTileSheet(npc.Portrait, this.IsHappy ? 1 : 0, 64, 64);
        PhoneDraw.Pixels(b, npc.Portrait, face, centerX - (int)(32 * scale), bottom - (int)(64 * scale), scale, clip);
    }

    private void DrawSnapshot(SpriteBatch b, Rectangle area, float unit, Rectangle clip, PhotoPlace place)
    {
        place.Draw(b, area, (this.IsClose ? 2 : 1.5f) * unit, clip, (tile, scale) =>
        {
            if (this.Kind == Scene.View || this.Npc is null)
                return;

            int half = this.Friend is null ? 0 : (int)(10 * scale);
            this.DrawBody(b, this.Npc, tile, -half, this.Pose, scale, clip);
            if (this.Friend is not null)
                this.DrawBody(b, this.Friend, tile, half, 12, scale, clip);
            int headY = tile.Y + (int)((16 - this.Npc.Sprite.SpriteHeight) * scale);
            this.DrawItem(b, tile.X, headY - (int)(13 * scale), scale, clip);
        });
    }

    /// <param name="tile">서 있는 칸의 왼쪽 위.</param>
    private void DrawBody(SpriteBatch b, NPC npc, Point tile, int shift, int pose, float scale, Rectangle clip)
    {
        int width = npc.Sprite.SpriteWidth;
        int height = npc.Sprite.SpriteHeight;
        Rectangle source = Game1.getSourceRectForStandardTileSheet(npc.Sprite.Texture, pose, width, height);
        if (!npc.Sprite.Texture.Bounds.Contains(source))
            source = new Rectangle(0, 0, width, height);
        int x = tile.X + shift + (int)((16 - width) * scale / 2);
        var shadow = new Rectangle(tile.X + shift + (int)(3 * scale), tile.Y + (int)(12 * scale), (int)(10 * scale), (int)(3 * scale));
        PhoneDraw.Fill(b, Rectangle.Intersect(shadow, clip), Color.Black * 0.25f);
        PhoneDraw.Pixels(b, npc.Sprite.Texture, source, x, tile.Y + (int)((14 - height) * scale), scale, clip);
    }

    private void DrawHome(SpriteBatch b, Rectangle area, float unit, Rectangle clip, NPC npc)
    {
        // 같은 주민의 집은 늘 같은 모습이다
        int scale = (int)(3 * unit);
        int wall = Pick(Walls);
        Texture2D rooms = Game1.content.Load<Texture2D>("Maps/walls_and_floors");
        int floorY = area.Bottom - (area.Height > area.Width ? (int)(62 * unit) : area.Height - WallHeight * scale);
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
        int feetY = area.Bottom - (int)(20 * unit);
        PhoneDraw.Pixels(b, npc.Sprite.Texture, body, area.Center.X - (int)(63 * unit), feetY - body.Height * scale, scale, clip);

        if (this.ItemId is null)
            return;
        ParsedItemData table = ItemRegistry.GetDataOrErrorItem("(F)1391");
        Rectangle tableSource = table.GetSourceRect();
        int tableX = area.Center.X + (int)(13 * unit);
        int tableY = feetY - tableSource.Height * scale;
        PhoneDraw.Pixels(b, table.GetTexture(), tableSource, tableX, tableY, scale, clip);
        this.DrawItem(b, tableX, tableY - 6 * scale, scale, clip);
    }

    private void DrawGift(SpriteBatch b, Rectangle area, float unit, Rectangle clip)
    {
        int centerY = area.Height > area.Width ? area.Bottom - (int)(80 * unit) : area.Center.Y;
        if (this.Place?.Exists() == true)
            this.Place.Draw(b, area, 3 * unit, clip);
        else
            this.DrawFloor(b, Game1.content.Load<Texture2D>("Maps/walls_and_floors"), area, (int)(3 * unit), clip);
        var shadow = new Rectangle(area.Center.X - (int)(36 * unit), centerY + (int)(36 * unit), (int)(72 * unit), (int)(12 * unit));
        PhoneDraw.Fill(b, Rectangle.Intersect(shadow, clip), Color.Black * 0.25f);
        this.DrawItem(b, area.Center.X - (int)(48 * unit), centerY - (int)(48 * unit), 6 * unit, clip);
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

    private void DrawItem(SpriteBatch b, int x, int y, float scale, Rectangle clip)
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
