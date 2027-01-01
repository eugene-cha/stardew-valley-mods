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
    private const int Bezel = 14;
    private const int TitleHeight = 76;
    private const int FooterHeight = 30;
    private const int Padding = 16;
    private const int ReplyBottomPadding = 20;

    /// <summary>답 고르기를 고정하려면 대화가 적어도 이만큼 보여야 한다.</summary>
    private const int MinChatHeight = 170;
    private const int ScrollStep = 112;
    /// <summary>구름이 1초에 흘러가는 거리(그림의 픽셀 단위).</summary>
    private const double CloudSpeed = 0.7;

    private const int ThumbnailsPerRow = 3;

    /// <summary>대화방 위쪽에 크게 보여주는 초상화 자리. 창이 낮으면 쓰지 않는다.</summary>
    private const int BannerHeight = 204;
    private const int PortraitSize = 192;

    private const int ThumbnailWidth = 120;
    private const int ThumbnailHeight = 172;
    private const int ThumbnailRowHeight = 224;

    private readonly PhonePages Pages;
    private readonly ChatLog Chats;
    private readonly Camera Camera;
    private readonly Extensions Extensions;
    private readonly ITranslationHelper Translation;
    private readonly List<Wallpaper> Wallpapers;
    private readonly Action<Wallpaper> OnWallpaperChanged;
    private readonly Action OnSettingsChanged;
    private Wallpaper CurrentWallpaper;
    private readonly HomeScreen Home;
    private readonly PhoneList List = new() { BottomPadding = FooterHeight };

    /// <summary>대화방 아래에 고정한 답 고르기.</summary>
    private readonly PhoneList Replies = new() { BottomPadding = ReplyBottomPadding };

    /// <summary>답 고르기가 아래에 고정됐는지. 창이 낮으면 대화와 함께 스크롤된다.</summary>
    private bool AreRepliesFixed;

    /// <summary>보고 있는 화면의 줄. 창 크기가 바뀌면 다시 배치한다.</summary>
    private List<PhoneRow> Rows = new();
    private List<PhoneRow> ReplyRows = new();
    private Rectangle Screen;
    private Rectangle TitleBar;
    private Rectangle Footer;

    /// <summary>카메라 앱의 미리보기와 찍기 버튼.</summary>
    private Rectangle Preview;
    private Rectangle PreviousPose;
    private Rectangle NextPose;
    private Rectangle Shutter;

    /// <summary>열려 있는 앱. 홈 화면이면 <c>null</c>.</summary>
    private PhoneApp? CurrentApp;

    /// <summary>제목 막대의 글.</summary>
    private string Title = "";

    /// <summary>대화방이면 대화하는 주민.</summary>
    private NPC? TitleNpc;

    /// <summary>배경화면 앱에서 맨 위에 보이는 줄 번호.</summary>
    private int ThumbnailScroll;

    /// <summary>카메라 앱에서 찍기 전 화면인지.</summary>
    private bool IsShooting;

    /// <summary>찍은 사진을 저장하지 못했는지.</summary>
    private bool HasShutterFailed;

    private readonly SplashScreen Splash = new();
    private readonly PhoneKeyboard Keyboard = new();

    /// <summary>글을 쓰는 중이라 글자 키를 단축키로 쓰면 안 되는지.</summary>
    public bool IsTyping => this.Keyboard.IsTyping;

    private bool IsSplashing => this.CurrentApp is not null && this.Splash.IsShowing;

    /// <summary>메시지가 왔을 때 보고 있는 화면을 바꾸는 일. 그 대화방을 보고 있었으면 참을 돌려준다.</summary>
    private Func<string, bool>? ReceiveMessage;

    /// <summary>뒤로 갈 때 할 일. 홈 화면이면 <c>null</c>.</summary>
    public Action? GoBack { get; private set; }

    /// <summary>배경화면 앱에서 한 번에 보이는 줄 수.</summary>
    private int VisibleThumbnailRows => Math.Max(1, (this.List.Bounds.Height - FooterHeight) / ThumbnailRowHeight);

    /// <param name="onWallpaperChanged">배경화면을 새로 고르면 저장하도록 호출된다.</param>
    /// <param name="onSettingsChanged">설정 앱에서 값을 바꾸면 저장하도록 호출된다.</param>
    public PhoneMenu(PhonePages pages, ChatLog chats, Camera camera, Extensions extensions, ITranslationHelper translation, List<Wallpaper> wallpapers, Wallpaper currentWallpaper, Action<Wallpaper> onWallpaperChanged, Action onSettingsChanged)
    {
        this.OnSettingsChanged = onSettingsChanged;
        this.Wallpapers = wallpapers;
        this.CurrentWallpaper = currentWallpaper;
        this.OnWallpaperChanged = onWallpaperChanged;
        this.Pages = pages;
        this.Chats = chats;
        this.Camera = camera;
        this.Extensions = extensions;
        this.Translation = translation;
        PhoneDraw.ResetFaces();
        this.Home = new HomeScreen(translation, chats, extensions);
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
            if (this.Home.GetAppAt(x, y) is { } app)
            {
                Game1.playSound("smallSelect");
                this.OpenApp(app);
                if (this.Pages.HasSplash)
                    this.Splash.Start(this.Home.Apps.Find(entry => entry.App == app).Bounds);
            }
            else
                base.receiveLeftClick(x, y, playSound);
        }
        else if (this.IsSplashing)
            this.Splash.Skip(); // 누르면 기다리지 않고 바로 연다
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
                Photo? photo = this.Camera.Take();
                this.HasShutterFailed = photo is null;
                Game1.playSound(photo is null ? "cancel" : "cameraNoise");
                if (photo is not null)
                    this.OpenMyPhoto(this.Chats.AddMyPhoto(Game1.currentLocation.DisplayName ?? Game1.currentLocation.Name, photo), () => this.OpenApp(PhoneApp.Camera));
            }
            else if (Camera.CanPose && (this.PreviousPose.Contains(x, y) || this.NextPose.Contains(x, y)))
            {
                Game1.playSound("smallSelect");
                this.Camera.ChangePose(this.PreviousPose.Contains(x, y) ? -1 : 1);
            }
            else if (this.Preview.Contains(x, y))
                this.Camera.MoveFocus((x - this.Preview.Center.X) / 3, (y - this.Preview.Center.Y) / 3);
        }
        else if ((this.AreRepliesFixed && this.Replies.Bounds.Contains(x, y) ? this.Replies : this.List).GetActionAt(x, y) is { } onClick)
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
        else if (!this.IsTyping)
            base.receiveKeyPress(key);
    }

    public override void update(GameTime time)
    {
        base.update(time);
        this.Keyboard.Update();
    }

    /// <summary>글을 쓰는 줄을 눌렀다.</summary>
    public void SelectKeyboard()
    {
        this.Keyboard.Select();
    }

    protected override void cleanupBeforeExit()
    {
        this.Keyboard.Follow(null);
        base.cleanupBeforeExit();
    }

    public override void receiveScrollWheelAction(int direction)
    {
        // 배경화면 앱은 한 줄씩 넘긴다
        if (this.CurrentApp == PhoneApp.Wallpapers)
        {
            int rows = (this.Wallpapers.Count + ThumbnailsPerRow - 1) / ThumbnailsPerRow;
            this.ThumbnailScroll = Math.Clamp(this.ThumbnailScroll - Math.Sign(direction), 0, Math.Max(0, rows - this.VisibleThumbnailRows));
        }
        else
        {
            // 휠은 한 칸에 120씩, 빨리 굴리면 여러 칸을 한 번에 알려준다. 게임패드는 1씩 알려준다.
            float notches = Math.Abs(direction) > 1 ? direction / 120f : direction;
            this.List.ScrollBy((int)(-notches * ScrollStep));
        }
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.5f);

        PhoneDraw.Panel(b, new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height), PhoneTheme.Current.Body, 44);
        bool isSplashing = this.IsSplashing;
        if (this.CurrentApp is null || (isSplashing && this.Splash.IsOpening))
            this.Home.Draw(b, area => this.DrawWallpaper(b, area));
        if (isSplashing)
            this.Splash.Draw(b, this.Screen, this.CurrentApp!, this.Title);
        else if (this.CurrentApp is not null)
            this.DrawApp(b, this.CurrentApp);
        // 화면의 모서리를 몸체 색으로 덮어 둥글게 만든다
        PhoneDraw.CornerMask(b, this.Screen, PhoneTheme.Current.Body, 32);

        base.draw(b);
        this.drawMouse(b);
    }

    private void OpenHome()
    {
        this.CurrentApp = null;
        this.Home.OpenedAt = Environment.TickCount64;
        this.GoBack = null;
        this.ReceiveMessage = null;
        this.Keyboard.Follow(null);
        this.RefreshHome();
    }

    /// <summary>홈 화면의 날씨, 생일, 메시지와 앱에 붙일 수를 다시 구한다.</summary>
    public void RefreshHome()
    {
        this.Home.Refresh(this.Pages.Summarize);
    }

    public void OpenApp(string id)
    {
        this.OpenApp(this.Home.Apps.Find(entry => entry.App.Id == id).App);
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
            rows = this.Pages.GetFriends(npc => this.OpenGiftChoices(npc, () => this.OpenApp(app), () => this.OpenApp(app)), () => this.KeepScroll(() => this.OpenApp(app)));
        else if (app == PhoneApp.Messages)
            rows = this.Pages.GetChats(npcName => this.OpenChat(npcName, () => this.OpenApp(app)));
        else if (app == PhoneApp.Album)
            rows = this.Pages.GetAlbum((_, message) => this.OpenAlbumPhoto(message, this.ReturnHere(() => this.OpenApp(app))), () => this.OpenApp(app), selected => this.KeepScroll(() => this.SelectPhotos(selected)));
        else if (app == PhoneApp.Camera)
        {
            this.Camera.Start();
            this.HasShutterFailed = false;
        }
        else if (app == PhoneApp.Settings)
            rows = this.Pages.GetSettings(this.ApplySettings, () => this.OpenApp(PhoneApp.Wallpapers), this.OpenBirthdayPicker);
        else if (app.Extension is not null)
            rows = this.BuildRows(() => this.OpenApp(app), app.Extension.Build);
        this.Show(this.Home.GetName(app), rows, app == PhoneApp.Wallpapers ? () => this.OpenApp(PhoneApp.Settings) : this.OpenHome);
        this.IsShooting = app == PhoneApp.Camera;
        if (app == PhoneApp.Messages)
        {
            this.ReceiveMessage = _ =>
            {
                this.KeepScroll(() => this.OpenApp(app));
                return false;
            };
        }
    }

    /// <summary>멀티플레이에서는 휴대폰을 보는 동안에도 메시지가 온다. 보고 있는 대화방이나 목록에 바로 보여준다.</summary>
    /// <returns>그 주민의 대화방을 보고 있어서 따로 알리지 않아도 되는지.</returns>
    public bool OnMessageReceived(string npcName)
    {
        return this.ReceiveMessage?.Invoke(npcName) == true;
    }

    /// <summary>바뀐 설정으로 화면을 다시 배치하고 저장한다.</summary>
    private void ApplySettings()
    {
        this.OnSettingsChanged();
        this.UpdateLayout();
        this.OpenApp(PhoneApp.Settings);
    }

    private void OpenBirthdayPicker()
    {
        this.Show(this.Translation.Get("settings.birthday"), this.Pages.GetBirthdayPicker(() => this.KeepScroll(this.OpenBirthdayPicker)), () => this.OpenApp(PhoneApp.Settings));
    }

    /// <param name="goBack">대화방에서 뒤로 갈 때 할 일.</param>
    public void OpenChat(string npcName, Action goBack)
    {
        void Reopen() => this.OpenChat(npcName, goBack);

        NPC? npc = Game1.getCharacterFromName(npcName);
        List<PhoneRow> rows = this.Pages.OpenChat(npcName, () => this.KeepScroll(Reopen), message => this.OpenChatPhoto(npcName, message, this.ReturnHere(Reopen)), this.BuildRows(Reopen, this.Extensions.ChatRows.Select(build => (Action<IPhoneScreen>)(screen => build(screen, npcName)))));
        List<PhoneRow> replies = npc is null ? new() : this.Pages.GetReplies(npc, receiver => this.OpenGiftChoices(receiver, Reopen, goBack), Reopen);
        this.Show(npc?.displayName ?? npcName, rows, goBack, npc, replies);
        this.ReceiveMessage = sender =>
        {
            if (sender != npcName)
                return false;
            // 옛 대화를 보고 있었으면 그 자리에 둔다
            if (this.List.IsAtEnd)
                Reopen();
            else
                this.KeepScroll(Reopen);
            return true;
        };
    }

    private void OpenChatPhoto(string npcName, ChatMessage message, Action goBack)
    {
        this.Show(this.Translation.Get("chat.photo"), this.Pages.GetChatPhoto(npcName, message, () => this.OpenChatPhoto(npcName, message, goBack)), goBack);
    }

    /// <summary>받은 사진을 사진첩에 저장하는 버튼.</summary>
    internal PhoneRow GetSaveButton(ChatMessage message, Action onChanged)
    {
        return this.Pages.GetSaveButton(message, onChanged);
    }

    /// <summary>보낼 선물을 고른다. 보내면 대화방으로 간다.</summary>
    /// <param name="goBackFromChat">그 대화방에서 뒤로 갈 때 할 일.</param>
    private void OpenGiftChoices(NPC npc, Action goBack, Action goBackFromChat)
    {
        void Reopen() => this.OpenGiftChoices(npc, goBack, goBackFromChat);
        void Confirm(Item item) => this.Show(this.Title, this.Pages.GetGiftConfirmation(npc, item, () => this.OpenChat(npc.Name, goBackFromChat), Reopen), Reopen);

        this.Show(this.Title, this.Pages.GetGiftChoices(npc, Confirm), goBack);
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

    /// <summary>사진첩의 사진 한 장을 연다. 앞뒤 사진으로 넘길 수 있다.</summary>
    /// <param name="openAlbum">사진첩을 보던 자리로 돌아가는 일.</param>
    private void OpenAlbumPhoto(ChatMessage message, Action openAlbum)
    {
        List<(string NpcName, ChatMessage Message)> photos = this.Pages.GetAlbumPhotos();
        int index = photos.FindIndex(entry => entry.Message == message);
        Action? Step(int newIndex) => index >= 0 && newIndex >= 0 && newIndex < photos.Count ? () => this.OpenAlbumPhoto(photos[newIndex].Message, openAlbum) : null;
        void GoBack()
        {
            openAlbum();
            this.List.ShowPhoto(message.Photo!);
        }

        (Action?, Action?) steps = (Step(index - 1), Step(index + 1));
        if (message.FromMe)
            this.OpenMyPhoto(message, GoBack, steps);
        else
            this.OpenPhoto(message.Photo!.NpcName, message, GoBack, steps);
    }

    /// <summary>사진첩에서 지울 사진을 고른다. 나눠 보는 방법을 바꾸면, 보이지 않는 사진을 지우지 않게 처음부터 다시 고른다.</summary>
    private void SelectPhotos(HashSet<ChatMessage> selected)
    {
        void Reopen() => this.SelectPhotos(selected);
        void Toggle(ChatMessage message)
        {
            if (!selected.Remove(message))
                selected.Add(message);
            this.KeepScroll(Reopen);
        }
        void Cancel() => this.KeepScroll(() => this.OpenApp(PhoneApp.Album));
        void ConfirmDeletion()
        {
            Action goBack = this.ReturnHere(Reopen);
            this.Show(this.Title, this.Pages.GetDeleteConfirmation(selected, () => this.OpenApp(PhoneApp.Album), goBack), goBack);
        }

        this.Show(
            this.Translation.Get("album.select-title"),
            this.Pages.GetAlbum((_, message) => Toggle(message), () => this.SelectPhotos(new()), all => this.KeepScroll(() => this.SelectPhotos(all)), selected),
            Cancel,
            replies: this.Pages.GetSelectionButtons(selected.Count, ConfirmDeletion, Cancel));
    }

    private void OpenPhoto(string npcName, ChatMessage message, Action goBack, (Action? Previous, Action? Next) steps)
    {
        void Reopen() => this.OpenPhoto(npcName, message, goBack, steps);
        void ConfirmDeletion() => this.Show(this.Title, this.Pages.GetDeleteConfirmation(npcName, message, goBack, Reopen), Reopen);

        this.Show(this.Translation.Get("app.album"), this.Pages.GetPhoto(npcName, message, steps, Reopen, () => this.OpenChat(npcName, Reopen), ConfirmDeletion), goBack);
    }

    private void OpenMyPhoto(ChatMessage entry, Action goBack, (Action? Previous, Action? Next) steps = default)
    {
        void Reopen() => this.OpenMyPhoto(entry, goBack, steps);
        void ChooseReceiver() => this.Show(this.Translation.Get("album.send"), this.Pages.GetPhotoReceivers(entry.Photo!, npcName => this.OpenChat(npcName, Reopen)), Reopen);
        void ConfirmDeletion() => this.Show(this.Title, this.Pages.GetDeleteConfirmation("", entry, goBack, Reopen), Reopen);

        string photo = entry.Photo!.Serialize();
        List<PhoneRow> extraRows = this.BuildRows(Reopen, this.Extensions.PhotoActions
            .Where(action => action.IsAvailable(photo))
            .Select(action => (Action<IPhoneScreen>)(screen => screen.AddButton(action.GetText(), () => action.OnClick(screen, photo, entry.Text)))));
        this.Show(this.Home.GetName(this.CurrentApp!), this.Pages.GetMyPhoto(entry, steps, extraRows, Reopen, ChooseReceiver, ConfirmDeletion), goBack);
    }

    /// <param name="replies">대화방 아래에 고정할 줄.</param>
    /// <param name="chatNpc">대화방이면 대화하는 주민. 최근 말풍선부터 보여준다.</param>
    private void Show(string title, List<PhoneRow> rows, Action goBack, NPC? chatNpc = null, List<PhoneRow>? replies = null)
    {
        this.Title = title;
        this.TitleNpc = chatNpc;
        this.GoBack = goBack;
        this.ReceiveMessage = null;
        this.IsShooting = false;
        this.Rows = rows;
        this.ReplyRows = replies ?? new();
        this.Keyboard.Follow(rows.Find(row => row.OnTyped is not null));
        this.ArrangeRows();
    }

    /// <summary>내용을 다시 채워도 보던 자리에 머문다.</summary>
    public void KeepScroll(Action refill)
    {
        this.ReturnHere(refill)();
    }

    /// <summary>지금 보는 자리를 기억해 두고, 다시 열 때 그 자리부터 보여준다.</summary>
    private Action ReturnHere(Action reopen)
    {
        int scroll = this.List.Scroll;
        return () =>
        {
            reopen();
            this.List.ScrollTo(scroll);
        };
    }

    private void UpdateLayout()
    {
        int phoneHeight = Math.Min(860, Game1.uiViewport.Height - 48);
        Vector2 position = Utility.getTopLeftPositionForCenteringOnScreen(PhoneWidth, phoneHeight);
        this.initialize((int)position.X, (int)position.Y, PhoneWidth, phoneHeight, showUpperRightCloseButton: true);

        this.Screen = new Rectangle(this.xPositionOnScreen + Bezel, this.yPositionOnScreen + Bezel, this.width - Bezel * 2, this.height - Bezel * 2);
        this.Footer = new Rectangle(this.Screen.X, this.Screen.Bottom - FooterHeight, this.Screen.Width, FooterHeight);
        this.ArrangeRows();
        this.Home.UpdateLayout(this.Screen);

        this.Preview = new Rectangle(this.Screen.Center.X - 214, this.Screen.Y + TitleHeight + Padding * 2, 428, 292);
        this.Shutter = new Rectangle(this.Screen.Center.X - 40, Math.Min(this.Preview.Bottom + 72, this.Footer.Y - 88), 80, 80);
        this.PreviousPose = new Rectangle(this.Shutter.X - 84, this.Shutter.Center.Y - 24, 48, 48);
        this.NextPose = new Rectangle(this.Shutter.Right + 36, this.Shutter.Center.Y - 24, 48, 48);
    }

    /// <summary>제목, 목록, 답 고르기의 자리를 정한다.</summary>
    private void ArrangeRows()
    {
        this.Replies.SetBounds(this.Screen);
        this.Replies.SetRows(this.ReplyRows);
        int repliesHeight = this.ReplyRows.Count > 0 ? this.Replies.ContentHeight : 0;

        bool hasBanner = this.HasBanner && this.Screen.Height - BannerHeight - repliesHeight >= MinChatHeight;
        this.TitleBar = new Rectangle(this.Screen.X, this.Screen.Y, this.Screen.Width, hasBanner ? BannerHeight : TitleHeight);
        this.AreRepliesFixed = repliesHeight > 0 && this.Screen.Height - this.TitleBar.Height - repliesHeight >= MinChatHeight;

        int bottom = this.Screen.Bottom - (this.AreRepliesFixed ? repliesHeight : 0);
        this.Replies.SetBounds(new Rectangle(this.Screen.X, bottom, this.Screen.Width, this.Screen.Bottom - bottom));
        this.List.SetBounds(new Rectangle(this.Screen.X, this.TitleBar.Bottom, this.Screen.Width, bottom - this.TitleBar.Bottom));
        this.List.SetRows(this.AreRepliesFixed ? this.Rows : this.Rows.Concat(this.ReplyRows).ToList(), scrollToEnd: this.TitleNpc is not null);
    }

    /// <summary>제목 자리에 초상화를 크게 보여줄 수 있는지.</summary>
    private bool HasBanner => PhoneTheme.Current.IsPixel && this.TitleNpc?.Portrait is not null;

    private void DrawWallpaper(SpriteBatch b, Rectangle area)
    {
        PhoneTheme theme = PhoneTheme.Current;
        Photo? photo = this.Chats.Wallpaper;
        // 픽셀 타일은 배경을 따로 고르지 않았으면 바탕색을 쓴다
        if (theme.IsPixel && photo is null && this.CurrentWallpaper == this.Wallpapers[0])
        {
            PhoneDraw.Fill(b, area, theme.Screen);
            return;
        }
        if (photo is not null)
            photo.DrawWallpaper(b, area);
        else
        {
            double drift = WeatherEffect.IsEnabled ? this.Home.OpenTime * CloudSpeed : 0;
            this.CurrentWallpaper.Draw(b, area, drift: drift);
        }

        // 파스텔 조각의 뒤는 옅게 하고, 사진 위에 바로 쓰는 시계는 읽히도록 조금 어둡게 한다
        if (theme.IsPixel)
            PhoneDraw.Fill(b, area, theme.Screen * 0.45f);
        else if (photo is not null)
            PhoneDraw.Fill(b, area, Color.Black * 0.2f);
        // 픽셀 타일은 시계 조각 안에 날씨를 그린다
        if (WeatherEffect.IsEnabled && !theme.IsPixel)
        {
            if (photo is null && this.CurrentWallpaper.HasSky)
                WeatherEffect.DrawSky(b, area, this.Home.Weather);
            WeatherEffect.Draw(b, area, this.Home.Weather, Environment.TickCount64 / 1000.0);
        }
        // 사진의 픽셀이 화면 밖으로 조금 넘친 것을 덮는다
        PhoneDraw.Fill(b, new Rectangle(area.X, area.Y - 8, area.Width, 8), theme.Body);
        PhoneDraw.Fill(b, new Rectangle(area.X, area.Bottom, area.Width, 8), theme.Body);
        PhoneDraw.Fill(b, new Rectangle(area.X - 8, area.Y, 8, area.Height), theme.Body);
        PhoneDraw.Fill(b, new Rectangle(area.Right, area.Y, 8, area.Height), theme.Body);
    }

    private void DrawApp(SpriteBatch b, PhoneApp app)
    {
        PhoneTheme theme = PhoneTheme.Current;
        PhoneDraw.Fill(b, this.Screen, theme.Screen);
        if (app == PhoneApp.Wallpapers)
            this.DrawThumbnails(b);
        else if (this.IsShooting)
            this.DrawCamera(b);
        else
            this.List.Draw(b);

        if (this.AreRepliesFixed)
        {
            Rectangle replies = this.Replies.Bounds;
            PhoneDraw.Fill(b, replies, theme.Screen);
            if (!theme.IsPixel)
                PhoneDraw.Panel(b, new Rectangle(replies.X, replies.Y, replies.Width, replies.Height + 30), Color.White, 30, replies);
            this.Replies.Draw(b);
        }
        // 화면 아래로 조금 넘친 글을 덮는다
        PhoneDraw.Fill(b, new Rectangle(this.Screen.X + 30, this.Screen.Bottom, this.Screen.Width - 60, Bezel), theme.Body);

        if (this.TitleBar.Height == BannerHeight)
            this.DrawBanner(b, this.TitleNpc!);
        else
            this.DrawTitleBar(b, app);

        // 홈 막대
        bool hovered = this.Footer.Contains(Game1.getMouseX(), Game1.getMouseY());
        Color barColor = this.IsShooting ? Color.White : theme.Text;
        // 어두운 사진 위에서도 보이도록 둘레를 밝게 한다
        if (!this.IsShooting)
            PhoneDraw.Panel(b, new Rectangle(this.Footer.Center.X - 63, this.Screen.Bottom - 23, 126, 11), theme.Screen * 0.8f, 5);
        PhoneDraw.Panel(b, new Rectangle(this.Footer.Center.X - 60, this.Screen.Bottom - 20, 120, 5), hovered ? theme.Accent : barColor, 3);
    }

    private void DrawTitleBar(SpriteBatch b, PhoneApp app)
    {
        PhoneTheme theme = PhoneTheme.Current;
        PhoneDraw.Fill(b, this.TitleBar, theme.IsPixel ? theme.GetAppColor(app) : theme.Screen);
        PhoneDraw.Chevron(b, new Point(this.TitleBar.X + 36, this.TitleBar.Center.Y), theme.Text, pointsLeft: true);

        string time = Game1.getTimeOfDayString(Game1.timeOfDay);
        int timeX = this.TitleBar.Right - 24;
        PhoneDraw.Text(b, time, timeX, this.TitleBar.Center.Y, theme.SubText, alignRight: true, scale: theme.IsPixel ? 1f : 0.91f);

        int titleX = this.TitleBar.X + 64;
        if (this.TitleNpc is not null)
        {
            PhoneDraw.Face(b, this.TitleNpc, new Rectangle(titleX, this.TitleBar.Center.Y - 24, 48, 48), background: theme.GetAppColor(PhoneApp.Friends));
            titleX += 62;
        }
        PhoneDraw.Text(b, this.Title, titleX, this.TitleBar.Center.Y, theme.Text, scale: (this.TitleNpc is null || theme.IsPixel ? 1.4f : 1.22f) / Math.Max(1f, PhoneDraw.TextScale), maxWidth: timeX - (int)PhoneDraw.GetTextWidth(time) - Padding - titleX, isBold: true);
    }

    /// <summary>대화방 위쪽에 바다와 초상화를 그린다.</summary>
    private void DrawBanner(SpriteBatch b, NPC npc)
    {
        PhoneTheme theme = PhoneTheme.Current;
        Wallpaper.GetBuiltIn("sky").Draw(b, this.TitleBar);
        // 모드의 초상화는 더 큰 그림일 수 있다. 한 줄에 두 칸인 것은 같다.
        int source = npc.Portrait.Width / 2;
        b.Draw(npc.Portrait, new Rectangle(this.TitleBar.Right - PortraitSize - 22, this.TitleBar.Bottom - PortraitSize, PortraitSize, PortraitSize), new Rectangle(0, 0, source, source), Color.White);

        var back = new Rectangle(this.TitleBar.X + 16, this.TitleBar.Y + 16, 48, 48);
        PhoneDraw.Panel(b, back, theme.Quiet, 12);
        PhoneDraw.Chevron(b, back.Center, theme.Text, pointsLeft: true);

        float scale = 1.4f / Math.Max(1f, PhoneDraw.TextScale);
        int width = Math.Min((int)PhoneDraw.GetTextWidth(this.Title, scale) + 34, this.TitleBar.Width - PortraitSize - 44);
        var plate = new Rectangle(this.TitleBar.X + 16, this.TitleBar.Bottom - 72, width, 56);
        PhoneDraw.Panel(b, plate, theme.Quiet, 12);
        PhoneDraw.Text(b, this.Title, plate.X + 14, plate.Center.Y, theme.Text, scale: scale, maxWidth: width - 28, isBold: true);
    }

    /// <summary>지금 화면에 보이는 배경화면 미리보기와 그 위치.</summary>
    private IEnumerable<(Wallpaper Wallpaper, Rectangle Bounds)> GetThumbnails()
    {
        int columnWidth = this.List.Bounds.Width / ThumbnailsPerRow;
        int first = this.ThumbnailScroll * ThumbnailsPerRow;
        int last = Math.Min(this.Wallpapers.Count, first + this.VisibleThumbnailRows * ThumbnailsPerRow);
        for (int i = first; i < last; i++)
        {
            int x = this.List.Bounds.X + columnWidth * (i % ThumbnailsPerRow) + (columnWidth - ThumbnailWidth) / 2;
            int y = this.List.Bounds.Y + Padding + ThumbnailRowHeight * (i / ThumbnailsPerRow - this.ThumbnailScroll);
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
            Color borderColor = selected || hovered ? PhoneTheme.Current.Accent : Color.White;
            PhoneDraw.Panel(b, new Rectangle(bounds.X - border, bounds.Y - border, bounds.Width + border * 2, bounds.Height + border * 2), borderColor, 18);
            wallpaper.Draw(b, bounds);
            PhoneDraw.CornerMask(b, bounds, borderColor, 14);

            string name = wallpaper.IsImage ? Path.GetFileNameWithoutExtension(wallpaper.Id) : this.Translation.Get($"wallpaper.{wallpaper.Id}");
            PhoneDraw.CenteredText(b, name, bounds.Center.X, bounds.Bottom + 24, PhoneTheme.Current.Text, maxWidth: ThumbnailWidth + Padding);
        }
    }

    private void DrawCamera(SpriteBatch b)
    {
        // 사진이 넘친 만큼은 나중에 그리는 테두리가 덮는다
        Color body = PhoneTheme.Current.Body;
        PhoneDraw.Fill(b, this.List.Bounds, body);
        this.Camera.DrawPreview(b, this.Preview);
        PhoneDraw.Fill(b, new Rectangle(this.Preview.X, this.Preview.Bottom, this.Preview.Width, 3), body);
        PhoneDraw.CenteredText(b, this.Translation.Get(this.HasShutterFailed ? "camera.failed" : "camera.hint"), this.Screen.Center.X, this.Preview.Bottom + 32, Color.White, scale: 0.8f, maxWidth: this.Screen.Width - Padding * 2);

        bool hovered = this.Shutter.Contains(Game1.getMouseX(), Game1.getMouseY());
        PhoneDraw.Panel(b, this.Shutter, Color.White * 0.5f, 40);
        PhoneDraw.Panel(b, new Rectangle(this.Shutter.X + 8, this.Shutter.Y + 8, this.Shutter.Width - 16, this.Shutter.Height - 16), hovered ? PhoneTheme.Current.Highlight : Color.White, 32);
        if (!Camera.CanPose)
            return;

        // 찍기 버튼의 양옆에서 포즈를 고른다. 창이 낮으면 이름은 뺀다.
        foreach ((Rectangle button, bool pointsLeft) in new[] { (this.PreviousPose, true), (this.NextPose, false) })
        {
            bool isHovered = button.Contains(Game1.getMouseX(), Game1.getMouseY());
            PhoneDraw.Panel(b, button, Color.White * (isHovered ? 0.35f : 0.2f), PhoneTheme.Current.IsPixel ? 12 : 24);
            PhoneDraw.Chevron(b, button.Center, Color.White, pointsLeft);
        }
        if (this.Shutter.Bottom + 48 < this.Footer.Y)
            PhoneDraw.CenteredText(b, this.Translation.Get($"camera.pose.{this.Camera.Pose}"), this.Screen.Center.X, this.Shutter.Bottom + 30, Color.White);
    }
}
