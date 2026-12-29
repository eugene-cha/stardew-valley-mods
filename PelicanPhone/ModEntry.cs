using EugeneCha.PelicanPhone.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace EugeneCha.PelicanPhone;

/// <summary>모드의 시작점.</summary>
internal sealed class ModEntry : Mod
{
    private const string GiftDeliveryId = "EugeneCha.GiftDelivery";

    /// <summary>할 일 알림 한 줄에 넣을 종류의 수.</summary>
    private const int MaxReminderKinds = 3;

    private ModConfig Config = null!;
    private ChatLog Chats = null!;
    private Greeter Greeter = null!;
    private Conversation Conversation = null!;
    private Errands Errands = null!;
    private VillageNews News = null!;
    private PhonePages Pages = null!;
    private readonly Camera Camera = new();
    private IGiftDeliveryApi? Gifts;
    private List<Wallpaper> Wallpapers = null!;

    public override void Entry(IModHelper helper)
    {
        this.Config = helper.ReadConfig<ModConfig>();
        this.Chats = new ChatLog(this.ModManifest.UniqueID, this.Monitor);
        var lines = new VillagerLines(helper.Translation, this.Chats);
        this.Greeter = new Greeter(lines, this.Chats, this.Config.Birthday);
        this.Conversation = new Conversation(helper.Translation, this.Chats, lines);
        this.News = new VillageNews(helper.Translation, this.Chats, lines, this.Conversation);
        PhotoFiles.Initialize(helper.DirectoryPath, this.Monitor);

        helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
        helper.Events.GameLoop.DayStarted += this.OnDayStarted;
        helper.Events.GameLoop.TimeChanged += this.OnTimeChanged;
        helper.Events.Display.RenderedWorld += (_, e) => this.Camera.OnWorldDrawn(e.SpriteBatch);
        helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;
    }

    /// <summary>Gift Delivery가 있으면 연결한다. 없으면 선물 없이 쓴다.</summary>
    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        this.Gifts = this.Helper.ModRegistry.GetApi<IGiftDeliveryApi>(GiftDeliveryId);
        if (this.Gifts is not null)
            this.Gifts.ReplyReceived += this.OnReplyReceived;
        this.Errands = new Errands(this.Helper.Translation, this.Chats, HelpWantedBoard.TryConnect(this.Helper.ModRegistry, this.Monitor));
        this.Pages = new PhonePages(this.Helper.Translation, this.Gifts, this.Chats, this.Conversation, this.Errands, this.News);
        this.Wallpapers = Wallpaper.LoadAll(this.Helper, this.Monitor);
    }

    /// <summary>오늘 생일인 주민을 알리고, 오늘 먼저 연락할 주민을 정한다.</summary>
    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        this.News.PlanDay();

        // 예전 버전에서 읽지 않고 남겨둔 답장을 대화방으로 옮긴다
        foreach (string id in this.Gifts?.GetUnreadReplies() ?? Array.Empty<string>())
            this.TakeReply(id);
        this.Greeter.PlanDay();
        PhotoFiles.DeleteUnused(this.Chats.GetPhotoFiles());

        string[] names = Friends.GetAll()
            .Where(npc => Friends.GetDaysToBirthday(npc) == 0)
            .Select(npc => npc.displayName)
            .ToArray();
        if (names.Length > 0)
            this.Notify("hud.birthday", new { names = string.Join(", ", names), key = this.Config.OpenPhone });
    }

    private void OnTimeChanged(object? sender, TimeChangedEventArgs e)
    {
        foreach (NPC npc in this.Greeter.Send())
            this.NotifyMessage(npc.Name);
        string[] commenters = this.News.GetNewCommenters().Select(GetDisplayName).ToArray();
        if (commenters.Length > 0)
            this.Notify("hud.comment", new { names = string.Join(", ", commenters), key = this.Config.OpenPhone });
        if (e.NewTime == this.Config.ReminderTime)
        {
            this.NotifyTasks();
            this.NotifyLastDay();
        }
    }

    /// <summary>아직 남은 할 일을 종류별로 세어 알린다.</summary>
    private void NotifyTasks()
    {
        string[] tasks = TaskScanner.Scan()
            .SelectMany(location => location.Tasks)
            .GroupBy(task => task.Kind)
            .OrderBy(group => group.Key)
            .Take(MaxReminderKinds)
            .Select(group => $"{this.Helper.Translation.Get($"kind.{group.Key}")} {group.Sum(task => task.Count)}")
            .ToArray();
        if (tasks.Length > 0)
            this.Notify("hud.tasks", new { tasks = string.Join(", ", tasks), key = this.Config.OpenPhone });
    }

    /// <summary>오늘이 마지막인 의뢰를 알린다.</summary>
    private void NotifyLastDay()
    {
        string[] errands = this.Errands.GetLastDay().Select(quest => Errands.GetClient(quest)?.displayName ?? quest.questTitle).ToArray();
        if (errands.Length > 0)
            this.Notify("hud.last-day", new { names = string.Join(", ", errands), key = this.Config.OpenPhone });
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
            this.News.OnGiftReply(npcName, itemId, mood);
        }
        this.Chats.AddMessage(npcName, text, photo);
        this.Gifts.MarkRead(id);
        return npcName;
    }

    private void OnButtonsChanged(object? sender, ButtonsChangedEventArgs e)
    {
        if (!Context.IsWorldReady || !this.Config.OpenPhone.JustPressed())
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
        Game1.activeClickableMenu = new PhoneMenu(this.Pages, this.Chats, this.Camera, this.Errands, this.News, this.Helper.Translation, this.Wallpapers, current, wallpaper =>
        {
            this.Config.Wallpaper = wallpaper.Id;
            this.Helper.WriteConfig(this.Config);
        });
    }

    private void NotifyMessage(string npcName)
    {
        this.Notify("hud.message", new { npc = GetDisplayName(npcName), key = this.Config.OpenPhone });
    }

    private static string GetDisplayName(string npcName)
    {
        return Game1.getCharacterFromName(npcName)?.displayName ?? npcName;
    }

    private void Notify(string key, object tokens)
    {
        Game1.addHUDMessage(new HUDMessage(this.Helper.Translation.Get(key, tokens), HUDMessage.newQuest_type));
    }
}
