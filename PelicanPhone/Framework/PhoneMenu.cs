using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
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
    private const int Padding = 16;
    private const int ScrollStep = 112;
    private const int AppSize = 96;
    private const int AppIconSize = 64;
    private const int AppsPerRow = 3;
    private const int AppRowHeight = 160;
    private const int MinAppRowHeight = 136;
    private const int ClockHeight = 220;
    private const int ThumbnailWidth = 120;
    private const int ThumbnailHeight = 172;
    private const int ThumbnailRowHeight = 224;

    private static readonly Color BodyColor = new(38, 43, 56);
    private static readonly Color ScreenColor = new(250, 244, 228);
    private static readonly Color BadgeColor = new(214, 60, 52);

    private readonly PhonePages Pages;
    private readonly ChatLog Chats;
    private readonly Camera Camera;
    private readonly Extensions Extensions;
    private readonly ITranslationHelper Translation;
    private readonly List<Wallpaper> Wallpapers;
    private readonly Action<Wallpaper> OnWallpaperChanged;
    private readonly Action<float> OnTextScaleChanged;
    private Wallpaper CurrentWallpaper;
    private readonly List<(PhoneApp App, Rectangle Bounds)> Apps = new();
    private readonly PhoneList List = new();
    private Rectangle Screen;
    private Rectangle TitleBar;
    private Rectangle Footer;

    /// <summary>카메라 앱의 미리보기와 찍기 버튼.</summary>
    private Rectangle Preview;
    private Rectangle Shutter;

    /// <summary>열려 있는 앱. 홈 화면이면 <c>null</c>.</summary>
    private PhoneApp? CurrentApp;

    /// <summary>앱 아이콘에 붙일 수. 그릴 때마다 세지 않고 모아 둔다.</summary>
    private Dictionary<PhoneApp, int> Badges = new();

    /// <summary>제목 막대의 글.</summary>
    private string Title = "";

    /// <summary>배경화면 앱에서 맨 위에 보이는 줄 번호.</summary>
    private int ThumbnailScroll;

    /// <summary>카메라 앱에서 찍기 전 화면인지.</summary>
    private bool IsShooting;

    /// <summary>뒤로 갈 때 할 일. 홈 화면이면 <c>null</c>.</summary>
    public Action? GoBack { get; private set; }

    /// <summary>배경화면 앱에서 한 번에 보이는 줄 수.</summary>
    private int VisibleThumbnailRows => Math.Max(1, this.List.Bounds.Height / ThumbnailRowHeight);

    /// <param name="onWallpaperChanged">배경화면을 새로 고르면 저장하도록 호출된다.</param>
    /// <param name="onTextScaleChanged">글자 크기를 바꾸면 저장하도록 호출된다.</param>
    public PhoneMenu(PhonePages pages, ChatLog chats, Camera camera, Extensions extensions, ITranslationHelper translation, List<Wallpaper> wallpapers, Wallpaper currentWallpaper, Action<Wallpaper> onWallpaperChanged, Action<float> onTextScaleChanged)
    {
        this.OnTextScaleChanged = onTextScaleChanged;
        this.Wallpapers = wallpapers;
        this.CurrentWallpaper = currentWallpaper;
        this.OnWallpaperChanged = onWallpaperChanged;
        this.Pages = pages;
        this.Chats = chats;
        this.Camera = camera;
        this.Extensions = extensions;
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
            this.Chats.Wallpaper = null;
            this.CurrentWallpaper = wallpaper;
            this.OnWallpaperChanged(wallpaper);
        }
        else if (this.CurrentApp == PhoneApp.Camera && this.IsShooting)
        {
            if (!this.Camera.IsReady)
                return;

            // 창이 낮으면 찍기 버튼이 미리보기 위에 겹치므로 버튼을 먼저 확인한다
            if (this.Shutter.Contains(x, y))
            {
                Game1.playSound("cameraNoise");
                this.OpenMyPhoto(this.Chats.AddMyPhoto(Game1.currentLocation.DisplayName ?? Game1.currentLocation.Name, this.Camera.Take()), () => this.OpenApp(PhoneApp.Camera));
            }
            else if (this.Preview.Contains(x, y))
                this.Camera.MoveFocus((x - this.Preview.Center.X) / 3, (y - this.Preview.Center.Y) / 3);
        }
        else if (this.List.GetRowAt(x, y)?.OnClick is { } onClick)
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
        // 배경화면 앱은 한 줄씩 넘긴다
        if (this.CurrentApp == PhoneApp.Wallpapers)
        {
            int rows = (this.Wallpapers.Count + AppsPerRow - 1) / AppsPerRow;
            this.ThumbnailScroll = Math.Clamp(this.ThumbnailScroll - Math.Sign(direction), 0, Math.Max(0, rows - this.VisibleThumbnailRows));
        }
        else
            this.List.ScrollBy(-Math.Sign(direction) * ScrollStep);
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
        this.UpdateBadges();
    }

    /// <summary>앱 아이콘에 붙일 수를 다시 센다.</summary>
    public void UpdateBadges()
    {
        this.Badges = this.Extensions.Apps.ToDictionary(app => app, app => app.Extension!.GetBadge());
        this.Badges[PhoneApp.Messages] = this.Chats.CountUnread();
    }

    public void OpenApp(string id)
    {
        this.OpenApp(this.Apps.Find(entry => entry.App.Id == id).App);
    }

    private void OpenApp(PhoneApp app)
    {
        this.CurrentApp = app;
        this.ThumbnailScroll = 0;
        List<PhoneRow> rows = new();
        if (app == PhoneApp.Tasks)
            rows = this.Pages.GetTasks(this.BuildRows(() => this.OpenApp(app), this.Extensions.Tasks));
        else if (app == PhoneApp.Today)
            rows = DayPlanner.GetRows(this.Translation);
        else if (app == PhoneApp.Friends)
            rows = this.Pages.GetFriends(npc => this.OpenGiftChoices(npc, () => this.OpenApp(app), () => this.OpenApp(app)));
        else if (app == PhoneApp.Messages)
            rows = this.Pages.GetChats(npcName => this.OpenChat(npcName, () => this.OpenApp(app)));
        else if (app == PhoneApp.Album)
            rows = this.Pages.GetAlbum(this.OpenPhoto);
        else if (app == PhoneApp.Camera)
            this.Camera.Start();
        else if (app == PhoneApp.Settings)
            rows = this.Pages.GetSettings(this.SetTextScale, () => this.OpenApp(PhoneApp.Wallpapers));
        else if (app.Extension is not null)
            rows = this.BuildRows(() => this.OpenApp(app), app.Extension.Build);
        this.Show(this.GetName(app), rows, app == PhoneApp.Wallpapers ? () => this.OpenApp(PhoneApp.Settings) : this.OpenHome);
        this.IsShooting = app == PhoneApp.Camera;
    }

    private void SetTextScale(float scale)
    {
        PhoneDraw.TextScale = scale;
        this.OnTextScaleChanged(scale);
        this.OpenApp(PhoneApp.Settings);
    }

    /// <param name="goBack">대화방에서 뒤로 갈 때 할 일.</param>
    public void OpenChat(string npcName, Action goBack)
    {
        void Reopen() => this.OpenChat(npcName, goBack);

        string name = Game1.getCharacterFromName(npcName)?.displayName ?? npcName;
        this.Show(name, this.Pages.OpenChat(npcName, this.BuildRows(Reopen, this.Extensions.ChatRows.Select(build => (Action<IPhoneScreen>)(screen => build(screen, npcName)))), npc => this.OpenGiftChoices(npc, Reopen, goBack), Reopen), goBack, scrollToEnd: true);
    }

    /// <summary>보낼 선물을 고른다. 보내면 대화방으로 간다.</summary>
    /// <param name="goBackFromChat">그 대화방에서 뒤로 갈 때 할 일.</param>
    private void OpenGiftChoices(NPC npc, Action goBack, Action goBackFromChat)
    {
        this.Show(this.Title, this.Pages.GetGiftChoices(npc, () => this.OpenChat(npc.Name, goBackFromChat)), goBack);
    }

    /// <summary>다른 모드의 화면을 연다.</summary>
    public void OpenScreen(string title, Action<IPhoneScreen> build, Action goBack)
    {
        this.Show(title, this.BuildRows(() => this.OpenScreen(title, build, goBack), build), goBack);
    }

    /// <param name="reopen">내용이 들어갈 화면을 다시 여는 일.</param>
    private List<PhoneRow> BuildRows(Action reopen, IEnumerable<Action<IPhoneScreen>> builders)
    {
        var screen = new PhoneScreen(this, reopen);
        foreach (Action<IPhoneScreen> build in builders)
            build(screen);
        return screen.Rows;
    }

    private List<PhoneRow> BuildRows(Action reopen, Action<IPhoneScreen> build)
    {
        return this.BuildRows(reopen, new[] { build });
    }

    private void OpenPhoto(string npcName, ChatMessage message)
    {
        if (message.FromMe)
        {
            this.OpenMyPhoto(message, () => this.OpenApp(PhoneApp.Album));
            return;
        }

        void Reopen() => this.OpenPhoto(npcName, message);

        this.Show(this.Translation.Get("app.album"), this.Pages.GetPhoto(npcName, message, Reopen, () => this.OpenChat(npcName, Reopen)), () => this.OpenApp(PhoneApp.Album));
    }

    private void OpenMyPhoto(ChatMessage entry, Action goBack)
    {
        void Reopen() => this.OpenMyPhoto(entry, goBack);
        void ChooseReceiver() => this.Show(this.Translation.Get("album.send"), this.Pages.GetPhotoReceivers(entry.Photo!, npcName => this.OpenChat(npcName, Reopen)), Reopen);

        string photo = entry.Photo!.Serialize();
        List<PhoneRow> extraRows = this.BuildRows(Reopen, this.Extensions.PhotoActions
            .Where(action => action.IsAvailable(photo))
            .Select(action => (Action<IPhoneScreen>)(screen => screen.AddButton(action.GetText(), () => action.OnClick(screen, photo, entry.Text)))));
        this.Show(this.GetName(this.CurrentApp!), this.Pages.GetMyPhoto(entry, extraRows, Reopen, ChooseReceiver, goBack), goBack);
    }

    private string GetName(PhoneApp app)
    {
        return app.Extension is not null ? app.Extension.GetName() : this.Translation.Get($"app.{app.Id}");
    }

    private void Show(string title, List<PhoneRow> rows, Action goBack, bool scrollToEnd = false)
    {
        this.Title = title;
        this.GoBack = goBack;
        this.IsShooting = false;
        this.List.SetRows(rows, scrollToEnd);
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
        this.List.SetBounds(new Rectangle(this.Screen.X, listY, this.Screen.Width, this.Footer.Y - listY));

        this.Preview = new Rectangle(this.Screen.Center.X - 210, listY + Padding * 2, 420, 292);
        this.Shutter = new Rectangle(this.Screen.Center.X - 40, Math.Min(this.Preview.Bottom + 72, this.Footer.Y - 88), 80, 80);

        this.Apps.Clear();
        PhoneApp[] apps = new[] { PhoneApp.Tasks, PhoneApp.Today, PhoneApp.Friends, PhoneApp.Messages, PhoneApp.Camera, PhoneApp.Album }
            .Concat(this.Extensions.Apps)
            .Append(PhoneApp.Settings)
            .ToArray();
        int rowCount = (apps.Length + AppsPerRow - 1) / AppsPerRow;
        // 창이 낮으면 시계 자리와 줄 간격을 줄인다
        int top = Math.Clamp(this.Screen.Height - rowCount * MinAppRowHeight, 100, ClockHeight);
        int rowHeight = Math.Min(AppRowHeight, (this.Screen.Height - top) / rowCount);
        int columnWidth = this.Screen.Width / AppsPerRow;
        for (int i = 0; i < apps.Length; i++)
        {
            int x = this.Screen.X + columnWidth * (i % AppsPerRow) + (columnWidth - AppSize) / 2;
            int y = this.Screen.Y + top + rowHeight * (i / AppsPerRow);
            this.Apps.Add((apps[i], new Rectangle(x, y, AppSize, AppSize)));
        }
    }

    /// <summary>시계와 앱 아이콘이 있는 첫 화면을 그린다.</summary>
    private void DrawHome(SpriteBatch b)
    {
        if (this.Chats.Wallpaper is { } photo)
        {
            photo.DrawWallpaper(b, this.Screen);
            // 어떤 사진 위에서도 시계와 앱 이름이 읽히도록 조금 어둡게 한다
            PhoneDraw.Fill(b, this.Screen, Color.Black * 0.2f);
            // 사진의 픽셀이 화면 위아래로 조금 넘친 것을 덮는다
            PhoneDraw.Fill(b, new Rectangle(this.Screen.X, this.Screen.Y - 8, this.Screen.Width, 8), BodyColor);
            PhoneDraw.Fill(b, new Rectangle(this.Screen.X, this.Screen.Bottom, this.Screen.Width, 8), BodyColor);
        }
        else
            this.CurrentWallpaper.Draw(b, this.Screen);
        PhoneDraw.CenteredText(b, Game1.dialogueFont, Game1.getTimeOfDayString(Game1.timeOfDay), this.Screen.Center.X, Math.Min(this.Screen.Y + 84, this.Apps[0].Bounds.Y - 36), Color.White, 1.5f, shadow: true);
        if (this.Apps[0].Bounds.Y >= this.Screen.Y + 180)
            PhoneDraw.CenteredText(b, Game1.smallFont, Utility.getDateString(), this.Screen.Center.X, this.Screen.Y + 150, Color.White, shadow: true);

        foreach ((PhoneApp app, Rectangle bounds) in this.Apps)
        {
            bool hovered = bounds.Contains(Game1.getMouseX(), Game1.getMouseY());
            PhoneDraw.FillRounded(b, new Rectangle(bounds.X, bounds.Y + 6, bounds.Width, bounds.Height), Color.Black * 0.25f);
            PhoneDraw.FillRounded(b, bounds, hovered ? Color.Lerp(app.Color, Color.White, 0.25f) : app.Color);

            app.DrawIcon(b, bounds.Center, AppIconSize);
            PhoneDraw.CenteredText(b, Game1.smallFont, this.GetName(app), bounds.Center.X, bounds.Bottom + 28, Color.White, maxWidth: this.Screen.Width / AppsPerRow - 8, shadow: true);

            if (this.Badges.TryGetValue(app, out int count) && count > 0)
            {
                var badge = new Rectangle(bounds.Right - 28, bounds.Y - 12, 40, 40);
                PhoneDraw.FillRounded(b, badge, BadgeColor);
                PhoneDraw.CenteredText(b, Game1.smallFont, count > 9 ? "9+" : count.ToString(), badge.Center.X, badge.Center.Y, Color.White);
            }
        }
    }

    private void DrawApp(SpriteBatch b, PhoneApp app)
    {
        PhoneDraw.Fill(b, this.Screen, ScreenColor);
        if (app == PhoneApp.Wallpapers)
            this.DrawThumbnails(b);
        else if (this.IsShooting)
            this.DrawCamera(b);
        else
            this.List.Draw(b);
        this.DrawStatusBar(b);

        PhoneDraw.Fill(b, this.TitleBar, app.Color);
        PhoneDraw.Text(b, "<", this.TitleBar.X + Padding, this.TitleBar.Center.Y, Color.White);
        PhoneDraw.CenteredText(b, Game1.smallFont, this.Title, this.TitleBar.Center.X, this.TitleBar.Center.Y, Color.White);

        // 홈 버튼
        PhoneDraw.Fill(b, this.Footer, BodyColor);
        bool hovered = this.Footer.Contains(Game1.getMouseX(), Game1.getMouseY());
        PhoneDraw.Fill(b, new Rectangle(this.Footer.Center.X - 64, this.Footer.Center.Y - 3, 128, 6), hovered ? Color.White : Color.White * 0.6f);
    }

    /// <summary>지금 화면에 보이는 배경화면 미리보기와 그 위치.</summary>
    private IEnumerable<(Wallpaper Wallpaper, Rectangle Bounds)> GetThumbnails()
    {
        int columnWidth = this.List.Bounds.Width / AppsPerRow;
        int first = this.ThumbnailScroll * AppsPerRow;
        int last = Math.Min(this.Wallpapers.Count, first + this.VisibleThumbnailRows * AppsPerRow);
        for (int i = first; i < last; i++)
        {
            int x = this.List.Bounds.X + columnWidth * (i % AppsPerRow) + (columnWidth - ThumbnailWidth) / 2;
            int y = this.List.Bounds.Y + Padding + ThumbnailRowHeight * (i / AppsPerRow - this.ThumbnailScroll);
            yield return (this.Wallpapers[i], new Rectangle(x, y, ThumbnailWidth, ThumbnailHeight));
        }
    }

    private void DrawThumbnails(SpriteBatch b)
    {
        foreach ((Wallpaper wallpaper, Rectangle bounds) in this.GetThumbnails())
        {
            // 고른 배경은 굵은 테두리로 보여준다
            bool selected = wallpaper == this.CurrentWallpaper && this.Chats.Wallpaper is null;
            bool hovered = bounds.Contains(Game1.getMouseX(), Game1.getMouseY());
            int border = selected ? 6 : 3;
            PhoneDraw.Fill(b, new Rectangle(bounds.X - border, bounds.Y - border, bounds.Width + border * 2, bounds.Height + border * 2), selected || hovered ? PhoneApp.Wallpapers.Color : BodyColor * 0.4f);
            wallpaper.Draw(b, bounds);

            string name = wallpaper.IsImage ? Path.GetFileNameWithoutExtension(wallpaper.Id) : this.Translation.Get($"wallpaper.{wallpaper.Id}");
            PhoneDraw.CenteredText(b, Game1.smallFont, name, bounds.Center.X, bounds.Bottom + 24, Game1.textColor, maxWidth: ThumbnailWidth + Padding);
        }
    }

    private void DrawCamera(SpriteBatch b)
    {
        // 사진이 넘친 만큼은 나중에 그리는 테두리가 덮는다
        PhoneDraw.Fill(b, this.List.Bounds, BodyColor);
        this.Camera.DrawPreview(b, this.Preview);
        PhoneDraw.Fill(b, new Rectangle(this.Preview.X, this.Preview.Bottom, this.Preview.Width, 3), BodyColor);
        PhoneDraw.CenteredText(b, Game1.smallFont, this.Translation.Get("camera.hint"), this.Screen.Center.X, this.Preview.Bottom + 32, Color.White, scale: 0.8f, maxWidth: this.Screen.Width - Padding);

        bool hovered = this.Shutter.Contains(Game1.getMouseX(), Game1.getMouseY());
        PhoneDraw.FillRounded(b, this.Shutter, Color.White * 0.5f);
        PhoneDraw.FillRounded(b, new Rectangle(this.Shutter.X + 8, this.Shutter.Y + 8, this.Shutter.Width - 16, this.Shutter.Height - 16), hovered ? Color.Wheat : Color.White);
    }

    private void DrawStatusBar(SpriteBatch b)
    {
        var bar = new Rectangle(this.Screen.X, this.Screen.Y, this.Screen.Width, StatusHeight);
        PhoneDraw.Fill(b, bar, BodyColor);
        // 날짜와 시각이 겹치지 않을 만큼만 키운다
        float scale = Math.Min(1f, 1.15f / PhoneDraw.TextScale);
        PhoneDraw.Text(b, Utility.getDateString(), bar.X + Padding, bar.Center.Y, Color.White, scale: scale);
        PhoneDraw.Text(b, Game1.getTimeOfDayString(Game1.timeOfDay), bar.Right - Padding, bar.Center.Y, Color.White, alignRight: true, scale);
    }
}
