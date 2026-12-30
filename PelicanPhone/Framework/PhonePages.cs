using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰의 각 화면에 보여줄 내용을 만든다.</summary>
internal sealed class PhonePages
{
    /// <summary>게임의 친목 메뉴에 나오는 선물상자.</summary>
    public static readonly Rectangle GiftIcon = new(229, 410, 14, 14);

    private readonly ITranslationHelper Translation;
    private readonly IGiftDeliveryApi? Gifts;
    private readonly ChatLog Chats;
    private readonly Conversation Conversation;
    private readonly PhoneText Text;

    /// <summary>고를 수 있는 글자 크기.</summary>
    private static readonly (string Name, float Scale)[] TextScales = { ("small", 0.85f), ("normal", 1f), ("large", 1.15f), ("huge", 1.3f) };

    /// <summary>선물하기 기능을 쓸 수 있는지 (Gift Delivery가 설치됐는지).</summary>
    public bool HasGifts => this.Gifts is not null;

    public PhonePages(ITranslationHelper translation, IGiftDeliveryApi? gifts, ChatLog chats, Conversation conversation, PhoneText text)
    {
        this.Translation = translation;
        this.Gifts = gifts;
        this.Chats = chats;
        this.Conversation = conversation;
        this.Text = text;
    }

    /// <summary>장소별 할 일.</summary>
    /// <param name="extraRows">다른 모드가 맨 위에 더한 내용.</param>
    public List<PhoneRow> GetTasks(List<PhoneRow> extraRows)
    {
        List<LocationTasks> locations = TaskScanner.Scan();
        if (locations.Count == 0 && extraRows.Count == 0)
            return this.Message("tasks.none");

        var rows = new List<PhoneRow>(extraRows);
        foreach (LocationTasks location in locations)
        {
            rows.Add(new PhoneRow { Text = location.Name, Style = RowStyle.Header });
            foreach (FarmTask task in location.Tasks)
            {
                string name = task.ItemId is not null
                    ? ItemRegistry.GetDataOrErrorItem(task.ItemId).DisplayName
                    : this.Translation.Get("tasks.animals");
                rows.Add(new PhoneRow
                {
                    Text = $"{name} x{task.Count}",
                    Detail = this.Translation.Get($"kind.{task.Kind}"),
                    ItemId = task.ItemId
                });
            }
        }
        return rows;
    }

    /// <summary>다가오는 생일과 전체 주민.</summary>
    /// <param name="onGift">주민에게 선물하기를 눌렀을 때 할 일.</param>
    public List<PhoneRow> GetFriends(Action<NPC> onGift)
    {
        List<NPC> friends = Friends.GetAll();
        if (friends.Count == 0)
            return this.Message("friends.none");

        var rows = new List<PhoneRow> { new() { Text = this.Translation.Get("friends.birthdays"), Style = RowStyle.Header } };
        var birthdays = friends
            .Select(npc => (Npc: npc, Days: Friends.GetDaysToBirthday(npc)))
            .Where(entry => entry.Days is not null)
            .OrderBy(entry => entry.Days)
            .ToList();
        if (birthdays.Count == 0)
            rows.AddRange(this.Message("friends.no-birthdays"));
        foreach ((NPC npc, int? days) in birthdays)
        {
            rows.Add(new PhoneRow
            {
                Text = npc.displayName,
                Detail = days == 0 ? this.Translation.Get("friends.today").ToString() : $"D-{days}",
                Npc = npc,
                IsHighlighted = days == 0,
                OnClick = this.HasGifts ? () => onGift(npc) : null
            });
        }

        // 선물을 보낼 수 없으면 전체 목록은 쓸모가 없다
        if (this.HasGifts)
        {
            rows.Add(new PhoneRow { Text = this.Translation.Get("friends.all"), Style = RowStyle.Header });
            rows.AddRange(friends.Select(npc => new PhoneRow
            {
                Text = npc.displayName,
                Detail = this.Translation.Get("friends.gift"),
                DetailIcon = GiftIcon,
                Npc = npc,
                OnClick = () => onGift(npc)
            }));
        }
        return rows;
    }

    /// <summary>한 주민에게 보낼 수 있는 가방 속 물건. 좋아한다고 알려진 것부터 보여준다.</summary>
    /// <param name="onSent">보낸 뒤 할 일.</param>
    public List<PhoneRow> GetGiftChoices(NPC npc, Action onSent)
    {
        var choices = new List<(int Rank, PhoneRow Row)>();
        string? blockReason = null;
        foreach (Item? item in Game1.player.Items)
        {
            if (item is null)
                continue;
            if (!this.Gifts!.CanSend(npc, item, out string? reason))
            {
                // 도구처럼 선물이 아닌 물건의 이유보다 주민 쪽 이유를 보여준다
                if (item.canBeGivenAsGift())
                    blockReason = reason;
                continue;
            }

            (string? taste, int hearts, int rank) = GetKnownTaste(npc, item);
            choices.Add((rank, new PhoneRow
            {
                Text = $"{item.DisplayName} x{item.Stack}",
                SubText = taste is null ? null : this.Translation.Get($"taste.{taste}").ToString(),
                Hearts = hearts,
                Detail = this.Translation.Get("gift.send"),
                ItemId = item.QualifiedItemId,
                OnClick = () => this.Send(npc, item, onSent)
            }));
        }

        var rows = new List<PhoneRow> { new() { Text = this.Translation.Get("gift.title", new { npc = npc.displayName }), Style = RowStyle.Header, Npc = npc } };
        rows.AddRange(choices.OrderBy(choice => choice.Rank).Select(choice => choice.Row));
        if (choices.Count == 0)
            rows.Add(new PhoneRow { Text = blockReason ?? this.Translation.Get("gift.no-items") });
        return rows;
    }

    /// <summary>대화방 목록.</summary>
    public List<PhoneRow> GetChats(Action<string> onOpen)
    {
        var rows = new List<PhoneRow>();
        foreach ((string npcName, List<ChatMessage> messages) in this.Chats.GetChats())
        {
            ChatMessage last = messages[^1];
            int unread = messages.Count(message => message.Unread);
            rows.Add(new PhoneRow
            {
                Text = GetDisplayName(npcName),
                SubText = this.Summarize(last),
                Detail = unread > 0 ? this.Translation.Get("messages.unread", new { count = unread }) : PhoneText.FormatDate(last.Day),
                Npc = Game1.getCharacterFromName(npcName),
                IsHighlighted = unread > 0,
                OnClick = () => onOpen(npcName)
            });
        }
        return rows.Count > 0 ? rows : this.Message("messages.none");
    }

    /// <summary>한 주민과의 대화방을 열고 읽음 처리한다.</summary>
    /// <param name="extraRows">다른 모드가 말풍선 아래에 더한 내용.</param>
    public List<PhoneRow> OpenChat(string npcName, List<PhoneRow> extraRows)
    {
        this.Chats.MarkRead(npcName);

        NPC? npc = Game1.getCharacterFromName(npcName);
        var rows = new List<PhoneRow>();
        int? day = null;
        foreach (ChatMessage message in this.Chats.GetChat(npcName))
        {
            if (message.Day != day)
                rows.Add(new PhoneRow { Text = PhoneText.FormatDate(message.Day), Style = RowStyle.Date });
            day = message.Day;

            if (message.Photo is not null)
                rows.Add(new PhoneRow { Photo = message.Photo, Style = RowStyle.Photo });
            if (message.Text == "")
                continue;
            rows.Add(new PhoneRow
            {
                Text = message.FromMe && message.ItemId is not null ? this.Translation.Get("chat.sent-item", new { item = AddObjectParticle(message.Text) }) : message.Text,
                ItemId = message.ItemId,
                Style = message.FromMe ? RowStyle.Sent : RowStyle.Received
            });
        }
        rows.AddRange(extraRows);
        return rows;
    }

    /// <summary>대화방 아래에 놓는 답 고르기와 선물하기.</summary>
    /// <param name="onAnswered">답을 보내거나 다른 답을 본 뒤 할 일.</param>
    public List<PhoneRow> GetReplies(NPC npc, Action<NPC> onGift, Action onAnswered)
    {
        var rows = new List<PhoneRow>();
        List<(string Text, Action Send)> choices = this.Conversation.GetChoices(npc);
        void ShowOthers()
        {
            this.Conversation.ShowOtherChoices();
            onAnswered();
        }

        // 맑은 하늘은 제목 줄에, 픽셀 타일은 아래 버튼에 다른 답 보기를 둔다
        bool hasTitle = !PhoneTheme.Current.IsPixel;
        if (choices.Count > 0 && hasTitle)
            rows.Add(new PhoneRow { Text = this.Translation.Get("chat.choose-reply"), Detail = this.Translation.Get("chat.other-replies"), Style = RowStyle.ReplyTitle, OnClick = ShowOthers });
        foreach ((string text, Action send) in choices)
            rows.Add(new PhoneRow { Text = text, Style = RowStyle.Choice, OnClick = () => { send(); onAnswered(); } });
        if (choices.Count > 0 && !hasTitle)
            rows.Add(new PhoneRow { Text = this.Translation.Get("chat.other-replies"), HasRefreshIcon = true, Style = RowStyle.Action, OnClick = ShowOthers });
        if (this.HasGifts)
            rows.Add(new PhoneRow { Text = this.Translation.Get("friends.gift"), CursorIcon = GiftIcon, Style = RowStyle.Action, OnClick = () => onGift(npc) });
        return rows;
    }

    /// <summary>한글로 끝나는 이름 뒤에 을/를을 붙인다.</summary>
    private static string AddObjectParticle(string name)
    {
        return name.Length > 0 && name[^1] is >= '가' and <= '힣' ? name + ((name[^1] - '가') % 28 > 0 ? "을" : "를") : name;
    }

    /// <summary>받은 사진과 내가 찍은 사진 목록.</summary>
    public List<PhoneRow> GetAlbum(Action<string, ChatMessage> onOpen)
    {
        List<PhoneRow> rows = this.Chats.GetPhotos()
            .Select(entry => new PhoneRow
            {
                Text = entry.Message.FromMe ? entry.Message.Text : GetDisplayName(entry.NpcName),
                SubText = PhoneText.FormatDate(entry.Message.Day),
                Photo = entry.Message.Photo,
                OnClick = () => onOpen(entry.NpcName, entry.Message)
            })
            .ToList();
        return rows.Count > 0 ? rows : this.Message("album.none");
    }

    /// <summary>사진 한 장과 함께 온 글.</summary>
    /// <param name="onWallpaperChanged">배경화면으로 정하거나 해제한 뒤 할 일.</param>
    public List<PhoneRow> GetPhoto(string npcName, ChatMessage message, Action onWallpaperChanged, Action onOpenChat)
    {
        return new List<PhoneRow>
        {
            new() { Text = GetDisplayName(npcName), Detail = PhoneText.FormatDate(message.Day), Style = RowStyle.Header, Npc = Game1.getCharacterFromName(npcName) },
            new() { Photo = message.Photo, Style = RowStyle.Photo },
            new() { Text = message.Text },
            this.GetWallpaperButton(message.Photo!, onWallpaperChanged),
            new() { Text = this.Translation.Get("album.open-chat"), Style = RowStyle.Button, OnClick = onOpenChat }
        };
    }

    /// <summary>카메라로 찍은 사진 한 장.</summary>
    /// <param name="extraRows">다른 모드가 더한 버튼.</param>
    /// <param name="onWallpaperChanged">배경화면으로 정하거나 해제한 뒤 할 일.</param>
    public List<PhoneRow> GetMyPhoto(ChatMessage entry, List<PhoneRow> extraRows, Action onWallpaperChanged, Action onSend, Action onDeleted)
    {
        var rows = new List<PhoneRow>
        {
            new() { Text = entry.Text, Detail = PhoneText.FormatDate(entry.Day), Style = RowStyle.Header },
            new() { Photo = entry.Photo, Style = RowStyle.Photo }
        };
        if (entry.Photo!.People.Count > 0)
            rows.Add(new PhoneRow { Text = this.Translation.Get("album.people", new { names = string.Join(", ", entry.Photo.People.Select(GetDisplayName)) }) });
        rows.Add(new PhoneRow { Text = this.Translation.Get("album.send"), Style = RowStyle.Button, OnClick = onSend });
        rows.AddRange(extraRows);
        rows.Add(this.GetWallpaperButton(entry.Photo, onWallpaperChanged));
        rows.Add(new PhoneRow
        {
            Text = this.Translation.Get("album.delete"),
            Style = RowStyle.Button,
            OnClick = () =>
            {
                this.Chats.RemoveMyPhoto(entry);
                onDeleted();
            }
        });
        return rows;
    }

    /// <summary>사진을 받을 친구 목록.</summary>
    public List<PhoneRow> GetPhotoReceivers(Photo photo, Action<string> onSent)
    {
        List<PhoneRow> rows = Friends.GetAll()
            .Select(npc => new PhoneRow
            {
                Text = npc.displayName,
                Detail = this.Translation.Get("gift.send"),
                Npc = npc,
                OnClick = () =>
                {
                    this.Conversation.SendPhoto(npc, photo);
                    onSent(npc.Name);
                }
            })
            .ToList();
        return rows.Count > 0 ? rows : this.Message("friends.none");
    }

    /// <summary>글자 크기, 화면 모양, 날씨 효과, 배경화면을 바꾸는 화면.</summary>
    /// <param name="onChanged">값을 바꾼 뒤 할 일.</param>
    public List<PhoneRow> GetSettings(Action onChanged, Action onOpenWallpapers)
    {
        // 설정 파일에 다른 크기를 적었으면 가장 가까운 것에서 시작한다
        int current = 0;
        for (int i = 1; i < TextScales.Length; i++)
        {
            if (Math.Abs(TextScales[i].Scale - PhoneDraw.TextScale) < Math.Abs(TextScales[current].Scale - PhoneDraw.TextScale))
                current = i;
        }
        return new List<PhoneRow>
        {
            this.GetStepper("settings.text-size", TextScales.Select(entry => entry.Name).ToArray(), current, i => PhoneDraw.TextScale = TextScales[i].Scale, onChanged),
            this.GetStepper("settings.theme", PhoneTheme.All.Select(theme => theme.Id).ToArray(), Array.IndexOf(PhoneTheme.All, PhoneTheme.Current), i => PhoneTheme.Current = PhoneTheme.All[i], onChanged),
            this.GetStepper("settings.weather", new[] { "off", "on" }, WeatherEffect.IsEnabled ? 1 : 0, i => WeatherEffect.IsEnabled = i == 1, onChanged),
            new() { Text = this.Translation.Get("app.wallpapers"), Detail = ">", OnClick = onOpenWallpapers }
        };
    }

    /// <param name="set">고른 값의 번호로 설정을 바꾼다.</param>
    /// <param name="onChanged">바꾼 뒤 할 일.</param>
    private PhoneRow GetStepper(string key, string[] names, int current, Action<int> set, Action onChanged)
    {
        void Choose(int index)
        {
            set(index);
            onChanged();
        }

        return new PhoneRow
        {
            Text = this.Translation.Get(key),
            Detail = this.Translation.Get($"{key}.{names[current]}"),
            Style = RowStyle.Stepper,
            OnPrevious = current > 0 ? () => Choose(current - 1) : null,
            OnNext = current < names.Length - 1 ? () => Choose(current + 1) : null
        };
    }

    private PhoneRow GetWallpaperButton(Photo photo, Action onChanged)
    {
        bool isWallpaper = this.Chats.Wallpaper?.IsSame(photo) == true;
        return new PhoneRow
        {
            Text = this.Translation.Get(isWallpaper ? "album.unset-wallpaper" : "album.set-wallpaper"),
            Style = RowStyle.Button,
            OnClick = () =>
            {
                this.Chats.Wallpaper = isWallpaper ? null : photo;
                onChanged();
            }
        };
    }

    /// <summary>대화방 목록에 보여줄 마지막 말풍선.</summary>
    public string Summarize(ChatMessage message)
    {
        if (message.FromMe && message.ItemId is not null)
            return this.Translation.Get("messages.sent", new { item = message.Text });
        return message.Text == "" ? this.Translation.Get("messages.photo") : message.Text;
    }

    private static string GetDisplayName(string npcName)
    {
        return Game1.getCharacterFromName(npcName)?.displayName ?? npcName;
    }

    /// <summary>게임의 선물 기록에 남은 취향. 아직 선물해 본 적이 없으면 <c>null</c>이다.</summary>
    private static (string? Taste, int Hearts, int Rank) GetKnownTaste(NPC npc, Item item)
    {
        if (!Game1.player.hasGiftTasteBeenRevealed(npc, item.ItemId))
            return (null, 0, 2);

        return npc.getGiftTasteForThisItem(item) switch
        {
            NPC.gift_taste_love or 7 => ("love", 2, 0), // 7: 스타드롭 차
            NPC.gift_taste_like => ("like", 1, 1),
            NPC.gift_taste_dislike => ("dislike", 0, 4),
            NPC.gift_taste_hate => ("hate", 0, 5),
            _ => ("neutral", 0, 3)
        };
    }

    private void Send(NPC npc, Item item, Action onSent)
    {
        // 하나 남은 물건은 보내면 사라지므로 먼저 복사해 둔다
        Item gift = item.getOne();
        if (this.Gifts!.TrySend(npc, item, out _))
            this.Chats.AddGift(npc.Name, gift);
        onSent();
    }

    private List<PhoneRow> Message(string key)
    {
        return new List<PhoneRow> { new() { Text = this.Translation.Get(key) } };
    }
}
