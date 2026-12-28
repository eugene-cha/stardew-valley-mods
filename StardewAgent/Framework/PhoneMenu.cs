using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Menus;

namespace EugeneCha.StardewAgent.Framework;

/// <summary>휴대폰 화면. 위쪽 탭으로 할 일, 친구, 답장을 오간다.</summary>
internal sealed class PhoneMenu : IClickableMenu
{
    private const int PhoneWidth = 520;
    private const int Bezel = 20;
    private const int StatusHeight = 44;
    private const int TabHeight = 60;
    private const int FooterHeight = 52;
    private const int RowPadding = 16;
    private const int MinRowHeight = 56;
    private const int IconSize = 40;

    private static readonly Color BodyColor = new(38, 43, 56);
    private static readonly Color ScreenColor = new(250, 244, 228);
    private static readonly Color HeaderColor = new(62, 116, 143);
    private static readonly Color HighlightColor = new(255, 222, 205);
    private static readonly Color DetailColor = new(122, 92, 62);

    private readonly PhonePages Pages;
    private readonly ITranslationHelper Translation;
    private readonly List<ClickableComponent> Tabs = new();
    private readonly List<(PhoneRow Row, string[] Lines, int Y, int Height)> Rows = new();
    private Rectangle Screen;
    private Rectangle List;
    private Rectangle Footer;
    private int CurrentTab;
    private int Scroll;
    private int ContentHeight;
    private string? Notice;

    /// <summary>상세 화면에서 뒤로 갈 때 할 일. 탭의 첫 화면이면 <c>null</c>.</summary>
    private Action? GoBack;

    private int MaxScroll => Math.Max(0, this.ContentHeight - this.List.Height);

    public PhoneMenu(PhonePages pages, ITranslationHelper translation)
    {
        this.Pages = pages;
        this.Translation = translation;
        this.UpdateLayout();
        this.OpenTab(0);
    }

    /// <summary>게임패드에서도 커서를 자유롭게 움직인다.</summary>
    public override bool overrideSnappyMenuCursorMovementBan()
    {
        return true;
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        this.UpdateLayout();
        this.ShowRows(this.Rows.Select(entry => entry.Row).ToList());
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        int tab = this.Tabs.FindIndex(p => p.containsPoint(x, y));
        if (tab >= 0)
        {
            Game1.playSound("smallSelect");
            this.OpenTab(tab);
        }
        else if (this.GoBack is not null && this.Footer.Contains(x, y))
        {
            Game1.playSound("smallSelect");
            this.GoBack();
        }
        else if (this.GetRowAt(x, y)?.OnClick is { } onClick)
        {
            Game1.playSound("smallSelect");
            onClick();
        }
        else
            base.receiveLeftClick(x, y, playSound);
    }

    public override void receiveScrollWheelAction(int direction)
    {
        this.Scroll = Math.Clamp(this.Scroll - Math.Sign(direction) * MinRowHeight * 2, 0, this.MaxScroll);
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.5f);
        drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, BodyColor);
        Fill(b, this.Screen, ScreenColor);

        this.DrawRows(b);
        this.DrawStatusBar(b);
        this.DrawTabs(b);
        this.DrawFooter(b);

        base.draw(b);
        this.drawMouse(b);
    }

    private void OpenTab(int tab)
    {
        this.CurrentTab = tab;
        this.GoBack = null;
        this.Notice = null;
        this.Scroll = 0;
        this.ShowRows(tab switch
        {
            1 => this.Pages.GetFriends(this.OpenGiftChoices),
            2 => this.Pages.GetReplies(this.OpenReply),
            _ => this.Pages.GetTasks()
        });
    }

    private void OpenGiftChoices(NPC npc)
    {
        this.GoBack = () => this.OpenTab(1);
        this.Scroll = 0;
        this.ShowRows(this.Pages.GetGiftChoices(npc, message =>
        {
            this.OpenTab(1);
            this.Notice = message;
        }));
    }

    private void OpenReply(string id)
    {
        this.GoBack = () => this.OpenTab(2);
        this.Scroll = 0;
        this.ShowRows(this.Pages.OpenReply(id));
    }

    /// <summary>줄바꿈을 계산해 각 줄의 위치를 정한다.</summary>
    private void ShowRows(List<PhoneRow> rows)
    {
        this.Rows.Clear();
        int y = 0;
        foreach (PhoneRow row in rows)
        {
            int textWidth = this.List.Width - RowPadding * 2;
            if (row.ItemId is not null || row.Npc is not null)
                textWidth -= IconSize + RowPadding;
            if (row.Detail is not null)
                textWidth -= (int)Game1.smallFont.MeasureString(row.Detail).X + RowPadding;

            string[] lines = Game1.parseText(row.Text, Game1.smallFont, textWidth).Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
            int height = Math.Max(MinRowHeight, lines.Length * Game1.smallFont.LineSpacing + RowPadding);
            this.Rows.Add((row, lines, y, height));
            y += height;
        }
        this.ContentHeight = y;
        this.Scroll = Math.Clamp(this.Scroll, 0, this.MaxScroll);
    }

    private PhoneRow? GetRowAt(int x, int y)
    {
        if (!this.List.Contains(x, y))
            return null;

        int contentY = y - this.List.Y + this.Scroll;
        return this.Rows.Find(entry => contentY >= entry.Y && contentY < entry.Y + entry.Height).Row;
    }

    private void UpdateLayout()
    {
        int phoneHeight = Math.Min(860, Game1.uiViewport.Height - 48);
        Vector2 position = Utility.getTopLeftPositionForCenteringOnScreen(PhoneWidth, phoneHeight);
        this.initialize((int)position.X, (int)position.Y, PhoneWidth, phoneHeight, showUpperRightCloseButton: true);

        this.Screen = new Rectangle(this.xPositionOnScreen + Bezel, this.yPositionOnScreen + Bezel, this.width - Bezel * 2, this.height - Bezel * 2);
        this.Footer = new Rectangle(this.Screen.X, this.Screen.Bottom - FooterHeight, this.Screen.Width, FooterHeight);
        int listY = this.Screen.Y + StatusHeight + TabHeight;
        this.List = new Rectangle(this.Screen.X, listY, this.Screen.Width, this.Footer.Y - listY);

        // 답장 탭은 Gift Delivery가 있을 때만 보여준다
        this.Tabs.Clear();
        int tabCount = this.Pages.HasGifts ? 3 : 2;
        for (int i = 0; i < tabCount; i++)
        {
            int left = this.Screen.Width * i / tabCount;
            int right = this.Screen.Width * (i + 1) / tabCount;
            this.Tabs.Add(new ClickableComponent(new Rectangle(this.Screen.X + left, this.Screen.Y + StatusHeight, right - left, TabHeight), $"tab{i}"));
        }
    }

    private void DrawStatusBar(SpriteBatch b)
    {
        var bar = new Rectangle(this.Screen.X, this.Screen.Y, this.Screen.Width, StatusHeight);
        Fill(b, bar, BodyColor);
        DrawText(b, "Stardew Agent", bar.X + RowPadding, bar.Center.Y, Color.White);
        DrawText(b, Game1.getTimeOfDayString(Game1.timeOfDay), bar.Right - RowPadding, bar.Center.Y, Color.White, alignRight: true);
    }

    private void DrawTabs(SpriteBatch b)
    {
        int unread = this.Pages.CountUnreadReplies();
        for (int i = 0; i < this.Tabs.Count; i++)
        {
            Rectangle bounds = this.Tabs[i].bounds;
            bool selected = i == this.CurrentTab;
            Fill(b, bounds, selected ? HeaderColor : Color.Lerp(HeaderColor, Color.Black, 0.35f));

            string label = this.Translation.Get($"tab.{i}");
            if (i == 2 && unread > 0)
                label += $" {unread}";
            Vector2 size = Game1.smallFont.MeasureString(label);
            DrawText(b, label, bounds.Center.X - (int)size.X / 2, bounds.Center.Y, selected ? Color.White : Color.White * 0.75f);
        }
    }

    /// <summary>목록을 그린다. 위아래로 넘친 줄은 상태 표시줄과 아래쪽 막대가 덮는다.</summary>
    private void DrawRows(SpriteBatch b)
    {
        PhoneRow? hovered = this.GetRowAt(Game1.getMouseX(), Game1.getMouseY());
        foreach ((PhoneRow row, string[] lines, int offset, int height) in this.Rows)
        {
            int y = this.List.Y + offset - this.Scroll;
            if (y + height <= this.List.Y || y >= this.List.Bottom)
                continue;

            var bounds = new Rectangle(this.List.X, y, this.List.Width, height);
            int top = Math.Max(bounds.Y, this.List.Y);
            var visible = new Rectangle(bounds.X, top, bounds.Width, Math.Min(bounds.Bottom, this.List.Bottom) - top);
            if (row.IsHeader)
                Fill(b, visible, Color.Lerp(HeaderColor, Color.White, 0.72f));
            else if (row.IsHighlighted)
                Fill(b, visible, HighlightColor);
            if (row.OnClick is not null && row == hovered)
                Fill(b, visible, Color.Wheat * 0.7f);

            int textX = bounds.X + RowPadding;
            if (DrawIcon(b, row, textX, bounds.Center.Y))
                textX += IconSize + RowPadding;

            int lineHeight = Game1.smallFont.LineSpacing;
            int lineY = bounds.Center.Y - lines.Length * lineHeight / 2 + lineHeight / 2;
            foreach (string line in lines)
            {
                // 긴 글이 휴대폰 밖으로 나가지 않게 목록 안의 줄만 그린다
                if (lineY > this.List.Y - lineHeight / 2 && lineY < this.List.Bottom + lineHeight / 2)
                    DrawText(b, line, textX, lineY, Game1.textColor);
                lineY += lineHeight;
            }
            if (row.Detail is not null)
                DrawText(b, row.Detail, bounds.Right - RowPadding, bounds.Center.Y, DetailColor, alignRight: true);
        }

        // 스크롤 위치
        if (this.MaxScroll > 0)
        {
            int barHeight = Math.Max(32, this.List.Height * this.List.Height / this.ContentHeight);
            int barY = this.List.Y + (this.List.Height - barHeight) * this.Scroll / this.MaxScroll;
            Fill(b, new Rectangle(this.List.Right - 6, barY, 6, barHeight), HeaderColor * 0.8f);
        }
    }

    private void DrawFooter(SpriteBatch b)
    {
        Fill(b, this.Footer, BodyColor);
        string? text = this.GoBack is not null ? this.Translation.Get("back").ToString() : this.Notice;
        if (text is null)
            return;

        Vector2 size = Game1.smallFont.MeasureString(text);
        float scale = Math.Min(1f, (this.Footer.Width - RowPadding * 2) / size.X);
        var position = new Vector2(this.Footer.Center.X - size.X * scale / 2, this.Footer.Center.Y - size.Y * scale / 2);
        b.DrawString(Game1.smallFont, text, position, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
    }

    /// <summary>주민 얼굴이나 물건 그림을 그린다.</summary>
    /// <returns>아이콘 자리를 썼는지 여부.</returns>
    private static bool DrawIcon(SpriteBatch b, PhoneRow row, int x, int centerY)
    {
        Texture2D texture;
        Rectangle source;
        if (row.Npc is not null)
        {
            texture = row.Npc.Sprite.Texture;
            source = row.Npc.getMugShotSourceRect();
            source.Height = Math.Min(source.Height, source.Width);
        }
        else if (row.ItemId is not null)
        {
            ParsedItemData data = ItemRegistry.GetDataOrErrorItem(row.ItemId);
            texture = data.GetTexture();
            source = data.GetSourceRect();
        }
        else
            return false;

        float scale = (float)IconSize / Math.Max(source.Width, source.Height);
        var position = new Vector2(x + (IconSize - source.Width * scale) / 2, centerY - source.Height * scale / 2);
        b.Draw(texture, position, source, Color.White, 0f, Vector2.Zero, scale, SpriteEffects.None, 1f);
        return true;
    }

    private static void DrawText(SpriteBatch b, string text, int x, int centerY, Color color, bool alignRight = false)
    {
        Vector2 size = Game1.smallFont.MeasureString(text);
        var position = new Vector2(alignRight ? x - size.X : x, centerY - size.Y / 2);
        b.DrawString(Game1.smallFont, text, position, color, 0f, Vector2.Zero, 1f, SpriteEffects.None, 1f);
    }

    private static void Fill(SpriteBatch b, Rectangle area, Color color)
    {
        b.Draw(Game1.staminaRect, area, color);
    }
}
