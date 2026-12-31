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
    public static readonly PhoneApp Settings = new() { Id = "settings", Color = new Color(128, 132, 142) };

    /// <summary>설정 앱에서 여는 배경화면 화면.</summary>
    public static readonly PhoneApp Wallpapers = new() { Id = "wallpapers", Color = new Color(150, 112, 176) };

    /// <summary>번역 키에 쓰는 이름.</summary>
    public string Id { get; init; } = "";

    public Color Color { get; init; }

    /// <summary>아이콘으로 쓸 아이템. 없으면 <see cref="CursorIcon"/>을 쓴다.</summary>
    private string? IconItemId { get; init; }

    /// <summary>게임 커서 그림 안의 아이콘 위치.</summary>
    public Rectangle CursorIcon { get; init; }

    /// <summary>다른 모드가 더한 앱이면 그 내용.</summary>
    public AppExtension? Extension { get; init; }

    /// <param name="opacity">로딩 화면의 바탕에 흐리게 그릴 때의 진하기.</param>
    public void DrawIcon(SpriteBatch b, Point center, int size, float opacity = 1f)
    {
        int unit = size / 16;
        // 게임에 카메라와 톱니바퀴 그림이 없어 네모로 그린다. 네모가 겹친 곳이 진해지지 않게 바탕색과 섞는다.
        void Block(int x, int y, int width, int height, Color color) => PhoneDraw.Fill(b, new Rectangle(center.X + x * unit, center.Y + y * unit, width * unit, height * unit), Color.Lerp(PhoneTheme.Current.GetAppColor(this), color, opacity));

        if (this == Settings)
        {
            var metal = PhoneTheme.Current.IsPixel ? new Color(76, 95, 90) : new Color(106, 117, 128);
            Block(-2, -8, 4, 16, metal);
            Block(-8, -2, 16, 4, metal);
            Block(-6, -6, 3, 3, metal);
            Block(3, -6, 3, 3, metal);
            Block(-6, 3, 3, 3, metal);
            Block(3, 3, 3, 3, metal);
            Block(-5, -4, 10, 8, metal);
            Block(-4, -5, 8, 10, metal);
            Block(-2, -2, 4, 4, PhoneTheme.Current.GetAppColor(this));
        }
        else if (this == Camera)
        {
            var body = new Color(74, 86, 112);
            Block(-3, -6, 6, 2, body);
            Block(-8, -4, 16, 10, body);
            Block(-3, -2, 6, 6, Color.White);
            Block(-2, -1, 4, 4, new Color(95, 168, 216));
        }
        else if (this.IconItemId is null)
            {
            // 픽셀이 뭉개지지 않게 정수 배로 키운다
            int scale = Math.Max(1, Math.Min((size + 4) / this.CursorIcon.Width, (size + 8) / this.CursorIcon.Height));
            PhoneDraw.Sprite(b, Game1.mouseCursors, this.CursorIcon, center, Math.Max(this.CursorIcon.Width, this.CursorIcon.Height) * scale, opacity);
        }
        else
        {
            ParsedItemData data = ItemRegistry.GetDataOrErrorItem(this.IconItemId);
            PhoneDraw.Sprite(b, data.GetTexture(), data.GetSourceRect(), center, size, opacity);
        }
    }
}
