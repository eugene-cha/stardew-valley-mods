using EugeneCha.PelicanPhone.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace EugeneCha.PelicanPhone;

/// <summary>모드의 시작점.</summary>
internal sealed class ModEntry : Mod
{
    private const string GiftDeliveryId = "EugeneCha.GiftDelivery";

    private ModConfig Config = null!;
    private ChatLog Chats = null!;
    private Greeter Greeter = null!;
    private PhonePages Pages = null!;
    private IGiftDeliveryApi? Gifts;
    private List<Wallpaper> Wallpapers = null!;

    public override void Entry(IModHelper helper)
    {
        this.Config = helper.ReadConfig<ModConfig>();
        this.Chats = new ChatLog(this.ModManifest.UniqueID, this.Monitor);
        this.Greeter = new Greeter(helper.Translation, this.Chats, this.Config.Birthday);

        helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
        helper.Events.GameLoop.DayStarted += this.OnDayStarted;
        helper.Events.GameLoop.TimeChanged += this.OnTimeChanged;
        helper.Events.Input.ButtonsChanged += this.OnButtonsChanged;
    }

    /// <summary>Gift Delivery가 있으면 연결한다. 없으면 선물 없이 쓴다.</summary>
    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        this.Gifts = this.Helper.ModRegistry.GetApi<IGiftDeliveryApi>(GiftDeliveryId);
        if (this.Gifts is not null)
            this.Gifts.ReplyReceived += this.OnReplyReceived;
        this.Pages = new PhonePages(this.Helper.Translation, this.Gifts, this.Chats);
        this.Wallpapers = Wallpaper.LoadAll(this.Helper, this.Monitor);
    }

    /// <summary>오늘 생일인 주민을 알리고, 오늘 먼저 연락할 주민을 정한다.</summary>
    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        // 예전 버전에서 읽지 않고 남겨둔 답장을 대화방으로 옮긴다
        foreach (string id in this.Gifts?.GetUnreadReplies() ?? Array.Empty<string>())
            this.TakeReply(id);
        this.Greeter.PlanDay();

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

        Photo? photo = this.Gifts.TryGetReplyGift(id, out string itemId, out string mood)
            ? Photo.TryTakeWithGift(npcName, itemId, mood)
            : null;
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
        Game1.activeClickableMenu = new PhoneMenu(this.Pages, this.Chats, this.Helper.Translation, this.Wallpapers, current, wallpaper =>
        {
            this.Config.Wallpaper = wallpaper.Id;
            this.Helper.WriteConfig(this.Config);
        });
    }

    private void NotifyMessage(string npcName)
    {
        string name = Game1.getCharacterFromName(npcName)?.displayName ?? npcName;
        this.Notify("hud.message", new { npc = name, key = this.Config.OpenPhone });
    }

    private void Notify(string key, object tokens)
    {
        Game1.addHUDMessage(new HUDMessage(this.Helper.Translation.Get(key, tokens), HUDMessage.newQuest_type));
    }
}
