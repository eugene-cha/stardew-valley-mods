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
    public static readonly PhoneApp Album = new() { Id = "album", Color = new Color(96, 158, 158), IconItemId = "(O)102" }; // 책
    public static readonly PhoneApp Wallpapers = new() { Id = "wallpapers", Color = new Color(150, 112, 176), IconItemId = "(F)1557" }; // 그림

    /// <summary>번역 키에 쓰는 이름.</summary>
    public string Id { get; private init; } = "";

    public Color Color { get; private init; }

    /// <summary>아이콘으로 쓸 아이템. 없으면 <see cref="CursorIcon"/>을 쓴다.</summary>
    private string? IconItemId { get; init; }

    /// <summary>게임 커서 그림 안의 아이콘 위치.</summary>
    private Rectangle CursorIcon { get; init; }

    public (Texture2D Texture, Rectangle Source) GetIcon()
    {
        if (this.IconItemId is null)
            return (Game1.mouseCursors, this.CursorIcon);

        ParsedItemData data = ItemRegistry.GetDataOrErrorItem(this.IconItemId);
        return (data.GetTexture(), data.GetSourceRect());
    }
}
