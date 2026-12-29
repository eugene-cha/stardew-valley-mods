using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.ItemTypeDefinitions;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>홈 화면에 놓이는 앱.</summary>
internal sealed class PhoneApp
{
    public static readonly PhoneApp Tasks = new() { Id = "tasks", Color = new Color(104, 159, 78), IconItemId = "(O)24" }; // 파스닙
    public static readonly PhoneApp Today = new() { Id = "today", Color = new Color(224, 164, 74), CursorIcon = new Rectangle(341, 421, 12, 8) }; // 맑은 날씨
    public static readonly PhoneApp Friends = new() { Id = "friends", Color = new Color(222, 122, 134), IconItemId = "(O)458" }; // 꽃다발
    public static readonly PhoneApp Messages = new() { Id = "messages", Color = new Color(78, 134, 176), CursorIcon = new Rectangle(189, 423, 15, 13) }; // 우편함 편지
    public static readonly PhoneApp Camera = new() { Id = "camera", Color = new Color(92, 104, 128) };
    public static readonly PhoneApp Album = new() { Id = "album", Color = new Color(96, 158, 158), IconItemId = "(O)102" }; // 책
    public static readonly PhoneApp Errands = new() { Id = "errands", Color = new Color(168, 118, 74), CursorIcon = new Rectangle(403, 496, 5, 14) }; // 게시판 느낌표
    public static readonly PhoneApp News = new() { Id = "news", Color = new Color(118, 116, 190), CursorIcon = new Rectangle(211, 428, 7, 6) }; // 하트
    public static readonly PhoneApp Wallpapers = new() { Id = "wallpapers", Color = new Color(150, 112, 176), IconItemId = "(F)1557" }; // 그림

    /// <summary>번역 키에 쓰는 이름.</summary>
    public string Id { get; private init; } = "";

    public Color Color { get; private init; }

    /// <summary>아이콘으로 쓸 아이템. 없으면 <see cref="CursorIcon"/>을 쓴다.</summary>
    private string? IconItemId { get; init; }

    /// <summary>게임 커서 그림 안의 아이콘 위치.</summary>
    private Rectangle CursorIcon { get; init; }

    public void DrawIcon(SpriteBatch b, Point center, int size)
    {
        if (this == Camera)
        {
            // 게임에 카메라 그림이 없어 네모로 그린다
            void Block(int x, int y, int width, int height, Color color) => PhoneDraw.Fill(b, new Rectangle(center.X + x * 4, center.Y + y * 4, width * 4, height * 4), color);
            Block(-3, -6, 6, 2, new Color(214, 220, 230));
            Block(-8, -4, 16, 10, new Color(238, 241, 246));
            Block(-4, -3, 8, 8, new Color(52, 60, 78));
            Block(-2, -1, 4, 4, new Color(120, 178, 214));
            Block(-2, -1, 2, 2, Color.White);
            Block(5, -3, 2, 1, new Color(214, 60, 52));
        }
        else if (this.IconItemId is null)
            PhoneDraw.Sprite(b, Game1.mouseCursors, this.CursorIcon, center, size);
        else
        {
            ParsedItemData data = ItemRegistry.GetDataOrErrorItem(this.IconItemId);
            PhoneDraw.Sprite(b, data.GetTexture(), data.GetSourceRect(), center, size);
        }
    }
}
