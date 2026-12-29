using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Menus;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰 화면. 홈 화면에서 앱을 고르면 목록이 열린다.</summary>
internal sealed class PhoneMenu : IClickableMenu
{
    private const int PhoneWidth = 520;
    private const int Bezel = 20;
    private const int StatusHeight = 44;
    private const int TitleHeight = 60;
    private const int FooterHeight = 40;
    private const int RowPadding = 16;
    private const int MinRowHeight = 56;
    private const int IconSize = 40;
    private const int AppSize = 96;
    private const int AppIconSize = 64;
    private const int AppsPerRow = 3;
    private const int AppRowHeight = 160;
    private const int ClockHeight = 220;
    private const int ThumbnailWidth = 120;
    private const int ThumbnailHeight = 172;
    private const int ThumbnailRowHeight = 224;

    private static readonly Color BodyColor = new(38, 43, 56);
    private static readonly Color ScreenColor = new(250, 244, 228);
    private static readonly Color HeaderColor = new(62, 116, 143);
    private static readonly Color HighlightColor = new(255, 222, 205);
    private static readonly Color BadgeColor = new(214, 60, 52);
    private static readonly Color DetailColor = new(122, 92, 62);

    private readonly PhonePages Pages;
    private readonly ITranslationHelper Translation;
    private readonly List<Wallpaper> Wallpapers;
    private readonly Action<Wallpaper> OnWallpaperChanged;
    private Wallpaper CurrentWallpaper;
    private readonly List<(PhoneApp App, Rectangle Bounds)> Apps = new();
    private readonly List<(PhoneRow Row, string[] Lines, int Y, int Height)> Rows = new();
    private Rectangle Screen;
    private Rectangle TitleBar;
    private Rectangle List;
    private Rectangle Footer;

    /// <summary>열려 있는 앱. 홈 화면이면 <c>null</c>.</summary>
    private PhoneApp? CurrentApp;

    private int Scroll;
    private int ContentHeight;
    private string? Notice;

    /// <summary>뒤로 갈 때 할 일. 홈 화면이면 <c>null</c>.</summary>
    private Action? GoBack;

    private int MaxScroll => Math.Max(0, this.ContentHeight - this.List.Height);

    /// <summary>배경화면 앱에서 한 번에 보이는 줄 수.</summary>
    private int VisibleThumbnailRows => Math.Max(1, this.List.Height / ThumbnailRowHeight);

    /// <param name="onWallpaperChanged">배경화면을 새로 고르면 저장하도록 호출된다.</param>
    public PhoneMenu(PhonePages pages, ITranslationHelper translation, List<Wallpaper> wallpapers, Wallpaper currentWallpaper, Action<Wallpaper> onWallpaperChanged)
    {
        this.Wallpapers = wallpapers;
        this.CurrentWallpaper = currentWallpaper;
        this.OnWallpaperChanged = onWallpaperChanged;
        this.Pages = pages;
        this.Translation = translation;
        this.UpdateLayout();
        this.OpenHome();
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
        if (this.CurrentApp is null)
        {
            if (this.Apps.Find(entry => entry.Bounds.Contains(x, y)).App is { } app)
            {
                Game1.playSound("smallSelect");
                this.OpenApp(app);
            }
            else
                base.receiveLeftClick(x, y, playSound);
        }
        else if (this.Footer.Contains(x, y))
        {
            Game1.playSound("smallSelect");
            this.OpenHome();
        }
        else if (this.TitleBar.Contains(x, y))
        {
            Game1.playSound("smallSelect");
            this.GoBack?.Invoke();
        }
        else if (this.CurrentApp == PhoneApp.Wallpapers && this.GetThumbnails().FirstOrDefault(entry => entry.Bounds.Contains(x, y)).Wallpaper is { } wallpaper)
        {
            Game1.playSound("coin");
            this.CurrentWallpaper = wallpaper;
            this.OnWallpaperChanged(wallpaper);
        }
        else if (this.GetRowAt(x, y)?.OnClick is { } onClick)
        {
            Game1.playSound("smallSelect");
            onClick();
        }
        else
            base.receiveLeftClick(x, y, playSound);
    }

    /// <summary>Esc는 한 단계 뒤로 가고, 홈 화면에서는 휴대폰을 닫는다.</summary>
    public override void receiveKeyPress(Keys key)
    {
        if (key == Keys.Escape)
        {
            if (this.GoBack is not null)
            {
                Game1.playSound("smallSelect");
                this.GoBack();
            }
            else
                this.exitThisMenu();
        }
        else
            base.receiveKeyPress(key);
    }

    public override void receiveScrollWheelAction(int direction)
    {
        // 배경화면 앱은 한 줄씩 넘긴다. 이때 Scroll은 맨 위에 보이는 줄 번호다.
        if (this.CurrentApp == PhoneApp.Wallpapers)
        {
            int rows = (this.Wallpapers.Count + AppsPerRow - 1) / AppsPerRow;
            this.Scroll = Math.Clamp(this.Scroll - Math.Sign(direction), 0, Math.Max(0, rows - this.VisibleThumbnailRows));
        }
        else
            this.Scroll = Math.Clamp(this.Scroll - Math.Sign(direction) * MinRowHeight * 2, 0, this.MaxScroll);
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.5f);
        drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, BodyColor);

        if (this.CurrentApp is null)
            this.DrawHome(b);
        else
            this.DrawApp(b, this.CurrentApp);

        base.draw(b);
        this.drawMouse(b);
    }

    private void OpenHome()
    {
        this.CurrentApp = null;
        this.GoBack = null;
        this.Notice = null;
        this.Rows.Clear();
    }

    private void OpenApp(PhoneApp app)
    {
        this.CurrentApp = app;
        this.GoBack = this.OpenHome;
        this.Notice = null;
        this.Scroll = 0;
        if (app == PhoneApp.Friends)
            this.ShowRows(this.Pages.GetFriends(this.OpenGiftChoices));
        else if (app == PhoneApp.Replies)
            this.ShowRows(this.Pages.GetReplies(this.OpenReply));
        else if (app == PhoneApp.Wallpapers)
            this.ShowRows(new List<PhoneRow>());
        else
            this.ShowRows(this.Pages.GetTasks());
    }

    private void OpenGiftChoices(NPC npc)
    {
        this.GoBack = () => this.OpenApp(PhoneApp.Friends);
        this.Notice = null;
        this.Scroll = 0;
        this.ShowRows(this.Pages.GetGiftChoices(npc, message =>
        {
            this.OpenApp(PhoneApp.Friends);
            this.Notice = message;
        }));
    }

    private void OpenReply(string id)
    {
        this.GoBack = () => this.OpenApp(PhoneApp.Replies);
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
            if (row.Photo is not null)
            {
                this.Rows.Add((row, Array.Empty<string>(), y, Photo.Height + RowPadding));
                y += Photo.Height + RowPadding;
                continue;
            }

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
        this.TitleBar = new Rectangle(this.Screen.X, this.Screen.Y + StatusHeight, this.Screen.Width, TitleHeight);
        int listY = this.TitleBar.Bottom;
        this.List = new Rectangle(this.Screen.X, listY, this.Screen.Width, this.Footer.Y - listY);

        // 답장 앱은 Gift Delivery가 있을 때만 보여준다
        this.Apps.Clear();
        PhoneApp[] apps = this.Pages.HasGifts
            ? new[] { PhoneApp.Tasks, PhoneApp.Friends, PhoneApp.Replies, PhoneApp.Wallpapers }
            : new[] { PhoneApp.Tasks, PhoneApp.Friends, PhoneApp.Wallpapers };
        int columnWidth = this.Screen.Width / AppsPerRow;
        for (int i = 0; i < apps.Length; i++)
        {
            int x = this.Screen.X + columnWidth * (i % AppsPerRow) + (columnWidth - AppSize) / 2;
            int y = this.Screen.Y + ClockHeight + AppRowHeight * (i / AppsPerRow);
            this.Apps.Add((apps[i], new Rectangle(x, y, AppSize, AppSize)));
        }
    }

    /// <summary>시계와 앱 아이콘이 있는 첫 화면을 그린다.</summary>
    private void DrawHome(SpriteBatch b)
    {
        this.CurrentWallpaper.Draw(b, this.Screen);
        PhoneDraw.CenteredText(b, Game1.dialogueFont, Game1.getTimeOfDayString(Game1.timeOfDay), this.Screen.Center.X, this.Screen.Y + 84, Color.White, 1.5f, shadow: true);
        PhoneDraw.CenteredText(b, Game1.smallFont, Utility.getDateString(), this.Screen.Center.X, this.Screen.Y + 150, Color.White, shadow: true);

        int unread = this.Pages.CountUnreadReplies();
        foreach ((PhoneApp app, Rectangle bounds) in this.Apps)
        {
            bool hovered = bounds.Contains(Game1.getMouseX(), Game1.getMouseY());
            PhoneDraw.FillRounded(b, new Rectangle(bounds.X, bounds.Y + 6, bounds.Width, bounds.Height), Color.Black * 0.25f);
            PhoneDraw.FillRounded(b, bounds, hovered ? Color.Lerp(app.Color, Color.White, 0.25f) : app.Color);

            (Texture2D texture, Rectangle source) = app.GetIcon();
            PhoneDraw.Sprite(b, texture, source, bounds.Center, AppIconSize);
            PhoneDraw.CenteredText(b, Game1.smallFont, this.Translation.Get($"app.{app.Id}"), bounds.Center.X, bounds.Bottom + 28, Color.White, shadow: true);

            if (app == PhoneApp.Replies && unread > 0)
            {
                var badge = new Rectangle(bounds.Right - 28, bounds.Y - 12, 40, 40);
                PhoneDraw.FillRounded(b, badge, BadgeColor);
                PhoneDraw.CenteredText(b, Game1.smallFont, unread > 9 ? "9+" : unread.ToString(), badge.Center.X, badge.Center.Y, Color.White);
            }
        }
    }

    private void DrawApp(SpriteBatch b, PhoneApp app)
    {
        PhoneDraw.Fill(b, this.Screen, ScreenColor);
        if (app == PhoneApp.Wallpapers)
            this.DrawThumbnails(b);
        else
            this.DrawRows(b);
        this.DrawStatusBar(b);

        PhoneDraw.Fill(b, this.TitleBar, app.Color);
        PhoneDraw.Text(b, "<", this.TitleBar.X + RowPadding, this.TitleBar.Center.Y, Color.White);
        PhoneDraw.CenteredText(b, Game1.smallFont, this.Translation.Get($"app.{app.Id}"), this.TitleBar.Center.X, this.TitleBar.Center.Y, Color.White);

        this.DrawNotice(b);

        // 홈 버튼
        PhoneDraw.Fill(b, this.Footer, BodyColor);
        bool hovered = this.Footer.Contains(Game1.getMouseX(), Game1.getMouseY());
        PhoneDraw.Fill(b, new Rectangle(this.Footer.Center.X - 64, this.Footer.Center.Y - 3, 128, 6), hovered ? Color.White : Color.White * 0.6f);
    }

    /// <summary>지금 화면에 보이는 배경화면 미리보기와 그 위치.</summary>
    private IEnumerable<(Wallpaper Wallpaper, Rectangle Bounds)> GetThumbnails()
    {
        int columnWidth = this.List.Width / AppsPerRow;
        int first = this.Scroll * AppsPerRow;
        int last = Math.Min(this.Wallpapers.Count, first + this.VisibleThumbnailRows * AppsPerRow);
        for (int i = first; i < last; i++)
        {
            int x = this.List.X + columnWidth * (i % AppsPerRow) + (columnWidth - ThumbnailWidth) / 2;
            int y = this.List.Y + RowPadding + ThumbnailRowHeight * (i / AppsPerRow - this.Scroll);
            yield return (this.Wallpapers[i], new Rectangle(x, y, ThumbnailWidth, ThumbnailHeight));
        }
    }

    private void DrawThumbnails(SpriteBatch b)
    {
        foreach ((Wallpaper wallpaper, Rectangle bounds) in this.GetThumbnails())
        {
            // 고른 배경은 굵은 테두리로 보여준다
            bool selected = wallpaper == this.CurrentWallpaper;
            bool hovered = bounds.Contains(Game1.getMouseX(), Game1.getMouseY());
            int border = selected ? 6 : 3;
            PhoneDraw.Fill(b, new Rectangle(bounds.X - border, bounds.Y - border, bounds.Width + border * 2, bounds.Height + border * 2), selected || hovered ? PhoneApp.Wallpapers.Color : BodyColor * 0.4f);
            wallpaper.Draw(b, bounds);

            string name = wallpaper.IsImage ? Path.GetFileNameWithoutExtension(wallpaper.Id) : this.Translation.Get($"wallpaper.{wallpaper.Id}");
            PhoneDraw.CenteredText(b, Game1.smallFont, name, bounds.Center.X, bounds.Bottom + 24, Game1.textColor, maxWidth: ThumbnailWidth + RowPadding);
        }
    }

    private void DrawStatusBar(SpriteBatch b)
    {
        var bar = new Rectangle(this.Screen.X, this.Screen.Y, this.Screen.Width, StatusHeight);
        PhoneDraw.Fill(b, bar, BodyColor);
        PhoneDraw.Text(b, Utility.getDateString(), bar.X + RowPadding, bar.Center.Y, Color.White);
        PhoneDraw.Text(b, Game1.getTimeOfDayString(Game1.timeOfDay), bar.Right - RowPadding, bar.Center.Y, Color.White, alignRight: true);
    }

    /// <summary>목록을 그린다. 위아래로 넘친 줄은 제목 막대와 홈 버튼이 덮는다.</summary>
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
                PhoneDraw.Fill(b, visible, Color.Lerp(HeaderColor, Color.White, 0.72f));
            else if (row.IsHighlighted)
                PhoneDraw.Fill(b, visible, HighlightColor);
            if (row.OnClick is not null && row == hovered)
                PhoneDraw.Fill(b, visible, Color.Wheat * 0.7f);

            row.Photo?.Draw(b, bounds.Center.X - Photo.Width / 2, bounds.Y + RowPadding, this.List);

            int textX = bounds.X + RowPadding;
            if (DrawIcon(b, row, textX, bounds.Center.Y))
                textX += IconSize + RowPadding;

            int lineHeight = Game1.smallFont.LineSpacing;
            int lineY = bounds.Center.Y - lines.Length * lineHeight / 2 + lineHeight / 2;
            foreach (string line in lines)
            {
                // 긴 글이 휴대폰 밖으로 나가지 않게 목록 안의 줄만 그린다
                if (lineY > this.List.Y - lineHeight / 2 && lineY < this.List.Bottom + lineHeight / 2)
                    PhoneDraw.Text(b, line, textX, lineY, Game1.textColor);
                lineY += lineHeight;
            }
            if (row.Detail is not null)
                PhoneDraw.Text(b, row.Detail, bounds.Right - RowPadding, bounds.Center.Y, DetailColor, alignRight: true);
        }

        // 스크롤 위치
        if (this.MaxScroll > 0)
        {
            int barHeight = Math.Max(32, this.List.Height * this.List.Height / this.ContentHeight);
            int barY = this.List.Y + (this.List.Height - barHeight) * this.Scroll / this.MaxScroll;
            PhoneDraw.Fill(b, new Rectangle(this.List.Right - 6, barY, 6, barHeight), HeaderColor * 0.8f);
        }
    }

    /// <summary>선물을 보낸 뒤의 안내를 목록 아래쪽에 띄운다.</summary>
    private void DrawNotice(SpriteBatch b)
    {
        if (this.Notice is null)
            return;

        var bar = new Rectangle(this.List.X, this.List.Bottom - MinRowHeight, this.List.Width, MinRowHeight);
        PhoneDraw.Fill(b, bar, HeaderColor);
        PhoneDraw.CenteredText(b, Game1.smallFont, this.Notice, bar.Center.X, bar.Center.Y, Color.White, maxWidth: bar.Width - RowPadding * 2);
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

        PhoneDraw.Sprite(b, texture, source, new Point(x + IconSize / 2, centerY), IconSize);
        return true;
    }
}
