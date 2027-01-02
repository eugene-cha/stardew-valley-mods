using EugeneCha.PelicanPhone.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.PelicanPhone;

/// <summary>모드의 시작점.</summary>
internal sealed class ModEntry : Mod
{
    private const string GiftDeliveryId = "EugeneCha.GiftDelivery";

    private ModConfig Config = null!;
    private ChatLog Chats = null!;
    private Greeter Greeter = null!;
    private Conversation Conversation = null!;
    private readonly Extensions Extensions = new();
    private PelicanPhoneApi Api = null!;
    private PhoneText Text = null!;
    private PhonePages Pages = null!;
    private readonly PerScreen<Camera> Camera = new(() => new Camera());
    private IGiftDeliveryApi? Gifts;
    private List<Wallpaper> Wallpapers = null!;

    public override void Entry(IModHelper helper)
    {
        this.Config = helper.ReadConfig<ModConfig>();
        PhoneDraw.TextScale = Math.Clamp(this.Config.TextScale, 0.7f, 1.5f);
        PhoneTheme.Current = PhoneTheme.Get(this.Config.Theme);
        WeatherEffect.IsEnabled = this.Config.WeatherEffects;
        PixelFont.Initialize(helper);
        this.Chats = new ChatLog(this.ModManifest.UniqueID, this.Monitor) { DefaultBirthday = this.Config.Birthday.Trim() };
        var lines = new VillagerLines(helper.Translation, this.Chats);
        this.Greeter = new Greeter(lines, this.Chats);
        this.Chats.BirthdayChanged += this.Greeter.PlanDay;
        this.Conversation = new Conversation(helper.Translation, this.Chats, lines);
        this.Text = new PhoneText(helper.Translation);
        this.Api = new PelicanPhoneApi(this.Extensions, this.Chats, lines, this.Conversation, this.Text, new PhotoSharing(this.ModManifest.UniqueID, helper.Multiplayer, helper.Events), this.NotifyWithKey);
        PhotoFiles.Initialize(
            dataFolder: Path.Combine(Constants.DataPath, ".smapi", "mod-data", this.ModManifest.UniqueID.ToLowerInvariant(), "photos"),
            oldFolder: Path.Combine(helper.DirectoryPath, "photos"),
            this.Monitor
        );

        helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
        helper.Events.GameLoop.DayStarted += this.OnDayStarted;
        helper.Events.GameLoop.TimeChanged += this.OnTimeChanged;
        helper.Events.Display.RenderingWorld += (_, _) => this.Camera.Value.OnWorldDrawing();
        helper.Events.Display.RenderedWorld += (_, e) => this.Camera.Value.OnWorldDrawn(e.SpriteBatch);
        helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;
    }

    public override object GetApi()
    {
        return this.Api;
    }

    /// <summary>Gift Delivery가 있으면 연결한다. 없으면 선물 없이 쓴다.</summary>
    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        this.Gifts = this.Helper.ModRegistry.GetApi<IGiftDeliveryApi>(GiftDeliveryId);
        if (this.Gifts is not null)
            this.Gifts.ReplyReceived += this.OnReplyReceived;
        this.Pages = new PhonePages(this.Helper.Translation, this.Gifts, this.Chats, this.Conversation, this.Text, this.Config);
        this.Wallpapers = Wallpaper.LoadAll(this.Helper, this.Monitor);
    }

    /// <summary>오늘 생일인 주민을 알리고, 오늘 먼저 연락할 주민을 정한다.</summary>
    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        // 자는 동안 온 답장
        this.ReceiveReplies();
        // 예전 버전에서 읽지 않고 남겨둔 답장을 대화방으로 옮긴다
        foreach (string id in this.Gifts?.GetUnreadReplies() ?? Array.Empty<string>())
            this.TakeReply(id);
        this.Greeter.PlanDay();

        // 저장된 것을 읽지 못한 적이 있으면 아직 쓰는 사진일 수 있으니 지우지 않는다
        HashSet<string> photoFiles = this.Chats.GetPhotoFiles();
        photoFiles.UnionWith(this.Extensions.KeptPhotos.SelectMany(getPhotos => getPhotos()).Select(photo => Photo.Parse(photo).File).OfType<string>());
        if (!this.Chats.WasBroken)
            PhotoFiles.DeleteUnused(photoFiles);

        string[] names = Friends.GetAll()
            .Where(npc => Friends.GetDaysToBirthday(npc) == 0)
            .Select(npc => npc.displayName)
            .ToArray();
        if (names.Length > 0)
            this.NotifyWithKey(this.Helper.Translation.Get("hud.birthday", new { names = string.Join(", ", names) }));
    }

    private void OnTimeChanged(object? sender, TimeChangedEventArgs e)
    {
        this.ReceiveReplies();
        foreach (NPC npc in this.Greeter.Send())
            this.NotifyMessage(npc.Name);
        // 멀티플레이에서는 시각이 10분을 건너뛰기도 하고, 휴대폰을 보는 동안에도 시간이 흐른다
        (Game1.activeClickableMenu as PhoneMenu)?.RefreshHome();
        if (e.OldTime < this.Config.ReminderTime && e.NewTime >= this.Config.ReminderTime)
        {
            this.NotifyTasks();
            foreach (string text in this.Extensions.Reminders.Select(getText => getText()).OfType<string>())
                this.NotifyWithKey(text);
        }
    }

    /// <summary>플레이어의 답이나 사진에 대한 주민의 답장을 받는다.</summary>
    private void ReceiveReplies()
    {
        foreach (string npcName in this.Conversation.ReceiveReplies())
            this.NotifyMessage(npcName);
    }

    /// <summary>할 일이 남았다고만 넌지시 알린다. 자세한 것은 할 일 앱에 있다.</summary>
    private void NotifyTasks()
    {
        if (TaskScanner.Scan().Count > 0)
            this.Notify(this.Helper.Translation.Get("hud.tasks"));
    }

    private void OnReplyReceived(string id)
    {
        if (this.TakeReply(id) is { } npcName)
            this.NotifyMessage(npcName);
    }

    /// <summary>Gift Delivery에 온 답장을 대화방으로 옮긴다. 사진은 이때 찍는다.</summary>
    /// <returns>답장한 주민의 이름.</returns>
    private string? TakeReply(string id)
    {
        if (!this.Gifts!.TryGetReply(id, out string npcName, out string text))
            return null;

        Photo? photo = null;
        if (this.Gifts.TryGetReplyGift(id, out string itemId, out string mood))
        {
            photo = Photo.TryTakeWithGift(npcName, itemId, mood);
            this.Api.OnGiftReply(npcName, itemId, mood);
        }
        this.Chats.AddMessage(npcName, text, photo);
        this.Gifts.MarkRead(id);
        return npcName;
    }

    private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
    {
        if (!Context.IsWorldReady || !this.Config.OpenPhone.JustPressed())
            return;
        // 글을 쓰는 동안 누른 키는 글자다
        if (Game1.activeClickableMenu is PhoneMenu { IsTyping: true })
            return;

        if (Game1.activeClickableMenu is PhoneMenu phone)
        {
            this.Helper.Input.SuppressActiveKeybinds(this.Config.OpenPhone);
            phone.exitThisMenu();
        }
        else if (Context.IsPlayerFree)
        {
            this.Helper.Input.SuppressActiveKeybinds(this.Config.OpenPhone);
            Game1.playSound("bigSelect");
            this.OpenPhone();
        }
    }

    private void OpenPhone()
    {
        // 고른 그림 파일이 없어졌으면 기본 배경을 쓴다
        Wallpaper current = this.Wallpapers.Find(wallpaper => wallpaper.Id == this.Config.Wallpaper) ?? this.Wallpapers[0];
        Game1.activeClickableMenu = new PhoneMenu(this.Pages, this.Chats, this.Camera.Value, this.Extensions, this.Helper.Translation, this.Wallpapers, current, wallpaper =>
        {
            this.Config.Wallpaper = wallpaper.Id;
            this.Helper.WriteConfig(this.Config);
        }, () =>
        {
            this.Config.TextScale = PhoneDraw.TextScale;
            this.Config.Theme = PhoneTheme.Current.Id;
            this.Config.WeatherEffects = WeatherEffect.IsEnabled;
            this.Helper.WriteConfig(this.Config);
        });
    }

    private void NotifyMessage(string npcName)
    {
        // 그 대화방을 보고 있으면 말풍선이 바로 보인다
        if ((Game1.activeClickableMenu as PhoneMenu)?.OnMessageReceived(npcName) == true)
            return;

        string npc = Game1.getCharacterFromName(npcName)?.displayName ?? npcName;
        this.NotifyWithKey(this.Helper.Translation.Get("hud.message", new { npc }));
    }

    /// <summary>휴대폰을 여는 키와 함께 알린다.</summary>
    private void NotifyWithKey(string text)
    {
        this.Notify(this.Helper.Translation.Get("hud.with-key", new { text, key = this.Config.OpenPhone }));
    }

    private void Notify(string text)
    {
        Game1.addHUDMessage(new HUDMessage(text, HUDMessage.newQuest_type));
    }
}
