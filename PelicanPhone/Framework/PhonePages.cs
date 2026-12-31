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
    private readonly ModConfig Config;

    /// <summary>고를 수 있는 글자 크기.</summary>
    private static readonly (string Name, float Scale)[] TextScales = { ("small", 0.85f), ("normal", 1f), ("large", 1.15f), ("huge", 1.3f) };

    /// <summary>한 번 더 묻는 화면이 뜬 뒤 버튼이 눌리기까지의 시간(밀리초). 더블클릭으로 바로 눌리지 않게 한다.</summary>
    private const int ConfirmDelay = 500;

    /// <summary>고를 수 있는 할 일 알림 시각. 0은 알리지 않는다.</summary>
    private static readonly int[] ReminderTimes = { 0, 1200, 1500, 1800, 2000, 2200 };

    /// <summary>고를 수 있는 생일의 계절. 처음은 생일이 없는 것이다.</summary>
    private static readonly string[] BirthdaySeasons = { "none", "spring", "summer", "fall", "winter" };

    /// <summary>친구 목록을 나눠 보는 방법.</summary>
    private static readonly (string Name, Func<NPC, bool> Includes)[] FriendFilters =
    {
        ("all", _ => true),
        ("giftable", Friends.CanGiftToday),
        ("datable", npc => npc.datable.Value || Friends.IsPartner(npc))
    };

    /// <summary>지금 고른 <see cref="FriendFilters"/>의 번호.</summary>
    private int FriendFilter;

    /// <summary>사진첩을 나눠 보는 방법.</summary>
    private static readonly string[] AlbumFilters = { "all", "mine", "received" };

    /// <summary>지금 고른 <see cref="AlbumFilters"/>의 번호.</summary>
    private int AlbumFilter;

    /// <summary>앱을 열 때 로딩 화면을 보여줄지.</summary>
    public bool HasSplash => this.Config.SplashScreen;

    /// <summary>선물하기 기능을 쓸 수 있는지 (Gift Delivery가 설치됐는지).</summary>
    public bool HasGifts => this.Gifts is not null;

    public PhonePages(ITranslationHelper translation, IGiftDeliveryApi? gifts, ChatLog chats, Conversation conversation, PhoneText text, ModConfig config)
    {
        this.Translation = translation;
        this.Gifts = gifts;
        this.Chats = chats;
        this.Conversation = conversation;
        this.Text = text;
        this.Config = config;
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
    public List<PhoneRow> GetFriends(Action<NPC> onGift, Action onFiltered)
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
                SubText = this.GetFriendStatus(npc),
                Hearts = 1,
                Detail = days == 0 ? this.Translation.Get("friends.today").ToString() : $"D-{days}",
                Npc = npc,
                IsHighlighted = days == 0,
                OnClick = this.HasGifts && Friends.CanGiftToday(npc) ? () => onGift(npc) : null
            });
        }

        rows.Add(new PhoneRow { Text = this.Translation.Get("friends.all"), Style = RowStyle.Header });
        rows.AddRange(this.GetFilters("friends.filter", FriendFilters.Select(filter => filter.Name), this.FriendFilter, i => this.FriendFilter = i, onFiltered));
        List<NPC> shown = friends.Where(FriendFilters[this.FriendFilter].Includes).ToList();
        if (shown.Count == 0)
            rows.AddRange(this.Message("friends.filter.none"));
        rows.AddRange(shown.Select(npc =>
        {
            bool canGift = Friends.CanGiftToday(npc);
            return new PhoneRow
            {
                Text = npc.displayName,
                SubText = this.GetFriendStatus(npc),
                Hearts = 1,
                Detail = this.HasGifts ? this.Translation.Get("friends.gift").ToString() : null,
                DetailIcon = this.HasGifts ? GiftIcon : null,
                IsFaded = !canGift,
                Npc = npc,
                OnClick = this.HasGifts && canGift ? () => onGift(npc) : null
            };
        }));
        return rows;
    }

    /// <summary>하트 수와 이번 주에 선물한 횟수. 배우자는 횟수에 한도가 없다.</summary>
    private string GetFriendStatus(NPC npc)
    {
        Friendship friendship = Game1.player.friendshipData[npc.Name];
        string key = friendship.GiftsToday > 0 ? "friends.gifted-today"
            : Game1.player.spouse == npc.Name ? "friends.gifts-spouse"
            : "friends.gifts";
        string gifts = this.Translation.Get(key, new { count = friendship.GiftsThisWeek, max = NPC.maxGiftsPerWeek });
        return $"{friendship.Points / NPC.friendshipPointsPerHeartLevel}, {gifts}";
    }

    /// <summary>한 주민에게 보낼 수 있는 가방 속 물건. 좋아한다고 알려진 것부터 보여준다.</summary>
    /// <param name="onChosen">물건을 골랐을 때 할 일.</param>
    public List<PhoneRow> GetGiftChoices(NPC npc, Action<Item> onChosen)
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

            choices.Add((GetKnownTaste(npc, item).Rank, this.GetGiftRow(npc, item, $"{item.DisplayName} x{item.Stack}", () => onChosen(item))));
        }

        var rows = new List<PhoneRow> { new() { Text = this.Translation.Get("gift.title", new { npc = npc.displayName }), Style = RowStyle.Header, Npc = npc } };
        rows.AddRange(choices.OrderBy(choice => choice.Rank).Select(choice => choice.Row));
        if (choices.Count == 0)
            rows.Add(new PhoneRow { Text = blockReason ?? this.Translation.Get("gift.no-items") });
        return rows;
    }

    /// <summary>고른 선물을 보내기 전에 한 번 더 묻는다.</summary>
    /// <param name="onSent">보낸 뒤 할 일.</param>
    /// <param name="onCancelled">다른 물건을 고르려고 할 때 할 일.</param>
    public List<PhoneRow> GetGiftConfirmation(NPC npc, Item item, Action onSent, Action onCancelled)
    {
        return new List<PhoneRow>
        {
            new() { Text = this.Translation.Get("gift.confirm", new { npc = npc.displayName }), Style = RowStyle.Header, Npc = npc },
            this.GetGiftRow(npc, item, item.DisplayName, null),
            new() { Text = this.Translation.Get("gift.send"), Style = RowStyle.Button, OnClick = AfterDelay(() => this.Send(npc, item, onSent, onCancelled)) },
            new() { Text = this.Translation.Get("gift.choose-other"), Style = RowStyle.Choice, OnClick = onCancelled }
        };
    }

    /// <summary>선물할 물건과, 이미 알려진 취향.</summary>
    private PhoneRow GetGiftRow(NPC npc, Item item, string text, Action? onClick)
    {
        (string? taste, int hearts, _) = GetKnownTaste(npc, item);
        return new PhoneRow
        {
            Text = text,
            SubText = taste is null ? null : this.Translation.Get($"taste.{taste}").ToString(),
            Hearts = hearts,
            Detail = onClick is null ? null : this.Translation.Get("gift.send").ToString(),
            ItemId = item.QualifiedItemId,
            OnClick = onClick
        };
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
                Detail = unread > 0 ? this.Translation.Get("messages.unread", new { count = unread }) : last.Day == Game1.Date.TotalDays ? this.Text.FormatTime(last.Time) : PhoneText.FormatDate(last.Day),
                Npc = Game1.getCharacterFromName(npcName),
                IsHighlighted = unread > 0,
                OnClick = () => onOpen(npcName)
            });
        }
        return rows.Count > 0 ? rows : this.Message("messages.none");
    }

    /// <summary>한 주민과의 대화방을 열고 읽음 처리한다.</summary>
    /// <param name="onPhotoSaved">사진을 사진첩에 저장하거나 뺀 뒤 할 일.</param>
    /// <param name="onPhotoOpened">사진을 눌렀을 때 할 일.</param>
    /// <param name="extraRows">다른 모드가 말풍선 아래에 더한 내용.</param>
    public List<PhoneRow> OpenChat(string npcName, Action onPhotoSaved, Action<ChatMessage> onPhotoOpened, List<PhoneRow> extraRows)
    {
        this.Chats.MarkRead(npcName);

        NPC? npc = Game1.getCharacterFromName(npcName);
        var rows = new List<PhoneRow>();
        int? day = null;
        List<ChatMessage> messages = this.Chats.GetChat(npcName).ToList();
        for (int i = 0; i < messages.Count; i++)
        {
            ChatMessage message = messages[i];
            if (message.Day != day)
                rows.Add(new PhoneRow { Text = PhoneText.FormatDate(message.Day), Style = RowStyle.Date });
            day = message.Day;

            // 같은 사람이 같은 시각에 이어서 보냈으면 마지막에만 시각을 쓴다
            ChatMessage? next = i + 1 < messages.Count ? messages[i + 1] : null;
            bool isLast = next is null || (next.Day, next.Time, next.FromMe) != (message.Day, message.Time, message.FromMe);
            string? time = isLast ? this.Text.FormatTime(message.Time) : null;

            if (message.Photo is not null)
                rows.Add(new PhoneRow { Photo = message.Photo, Style = RowStyle.Photo, OnClick = () => onPhotoOpened(message) });
            if (message.Photo is not null && !message.FromMe)
                rows.Add(this.GetSaveButton(message, onPhotoSaved));
            if (message.Text == "")
            {
                if (time is not null)
                    rows.Add(new PhoneRow { Text = time, Style = RowStyle.Date });
                continue;
            }
            rows.Add(new PhoneRow
            {
                Text = message.FromMe && message.ItemId is not null ? this.Translation.Get("chat.sent-item", new { item = AddObjectParticle(message.Text) }) : message.Text,
                Detail = time,
                ItemId = message.ItemId,
                Style = message.FromMe ? RowStyle.Sent : RowStyle.Received
            });
        }
        rows.AddRange(extraRows);
        return rows;
    }

    /// <summary>받은 사진을 사진첩에 저장하는 버튼. 저장한 뒤 다시 누르면 사진첩에서 뺀다.</summary>
    public PhoneRow GetSaveButton(ChatMessage message, Action onChanged)
    {
        ChatMessage? saved = this.Chats.FindSaved(message);
        return new PhoneRow
        {
            Style = RowStyle.Pill,
            PillIcon = saved is null ? PillIcon.Save : PillIcon.Saved,
            IsHighlighted = saved is not null,
            OnClick = () =>
            {
                if (saved is null)
                    this.Chats.SavePhoto(message);
                else
                    this.Chats.RemovePhoto(saved);
                onChanged();
            }
        };
    }

    /// <summary>대화방에서 누른 사진 한 장. 사진첩에 저장하지 않아도 배경화면으로 쓸 수 있다.</summary>
    /// <param name="onChanged">저장하거나 배경화면을 바꾼 뒤 할 일.</param>
    public List<PhoneRow> GetChatPhoto(string npcName, ChatMessage message, Action onChanged)
    {
        var rows = new List<PhoneRow>
        {
            new() { Text = message.FromMe ? Game1.player.Name : GetDisplayName(npcName), Detail = PhoneText.FormatDate(message.Day), Style = RowStyle.Header, Npc = message.FromMe ? null : Game1.getCharacterFromName(npcName) },
            new() { Photo = message.Photo, Style = RowStyle.Photo }
        };
        if (!message.FromMe)
            rows.Add(this.GetSaveButton(message, onChanged));
        if (message.Text != "")
            rows.Add(new PhoneRow { Text = message.Text });
        rows.Add(this.GetWallpaperButton(message.Photo!, onChanged));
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
            this.Conversation.ShowOtherChoices(npc.Name);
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

    /// <summary>지금 나눠 보는 방법에 맞는 사진. 최근 것이 앞에 온다.</summary>
    public List<(string NpcName, ChatMessage Message)> GetAlbumPhotos()
    {
        string filter = AlbumFilters[this.AlbumFilter];
        return this.Chats.GetPhotos().Where(entry => filter == "all" || entry.Message.FromMe == (filter == "mine")).ToList();
    }

    /// <summary>저장한 받은 사진과 내가 찍은 사진을 계절마다 나눠 격자로 보여준다.</summary>
    /// <param name="onOpen">사진을 눌렀을 때 할 일.</param>
    /// <param name="onSelected">지울 사진을 고르기 시작하거나, 모두 고르거나 풀 때 할 일. 고른 사진을 받는다.</param>
    /// <param name="selected">지우려고 고른 사진. 고르는 중이 아니면 <c>null</c>.</param>
    public List<PhoneRow> GetAlbum(Action<string, ChatMessage> onOpen, Action onFiltered, Action<HashSet<ChatMessage>> onSelected, HashSet<ChatMessage>? selected = null)
    {
        if (this.Chats.GetPhotos().Count == 0)
            return this.Message("album.none");

        List<PhoneRow> rows = this.GetFilters("album.filter", AlbumFilters, this.AlbumFilter, i => this.AlbumFilter = i, onFiltered);
        string filter = AlbumFilters[this.AlbumFilter];
        List<(string NpcName, ChatMessage Message)> photos = this.GetAlbumPhotos();
        bool isAll = selected is not null && photos.All(entry => selected.Contains(entry.Message));
        var seasons = photos
            .GroupBy(entry => entry.Message.Day / WorldDate.DaysPerMonth)
            .ToList();
        if (seasons.Count == 0)
            rows.AddRange(this.Message($"album.filter.{filter}.none"));
        foreach (var season in seasons)
        {
            WorldDate date = WorldDate.ForDaysPlayed(season.Key * WorldDate.DaysPerMonth);
            // 고르기는 맨 위 계절의 오른쪽에 둔다
            bool isFirst = season == seasons[0];
            rows.Add(new PhoneRow
            {
                Text = this.Translation.Get("album.season", new { year = date.Year, season = this.Translation.Get($"settings.season.{date.SeasonKey}") }),
                Detail = isFirst ? this.Translation.Get(selected is null ? "album.select" : isAll ? "album.select-none" : "album.select-all").ToString() : null,
                Style = RowStyle.Header,
                OnClick = isFirst ? () => onSelected(selected is null || isAll ? new() : photos.Select(entry => entry.Message).ToHashSet()) : null
            });
            rows.AddRange(season.Select(entry => new PhoneRow
            {
                Photo = entry.Message.Photo,
                Style = RowStyle.Thumbnail,
                IsHighlighted = selected?.Contains(entry.Message) == true,
                OnClick = () => onOpen(entry.NpcName, entry.Message)
            }));
        }
        return rows;
    }

    /// <summary>지울 사진을 고르는 동안 아래에 고정하는 버튼.</summary>
    public List<PhoneRow> GetSelectionButtons(int count, Action onDelete, Action onCancelled)
    {
        return new List<PhoneRow>
        {
            count > 0
                ? new() { Text = this.Translation.Get("album.delete-selected", new { count }), Style = RowStyle.Button, OnClick = onDelete }
                : new() { Text = this.Translation.Get("album.select-hint"), Style = RowStyle.Choice },
            new() { Text = this.Translation.Get("album.keep"), Style = RowStyle.Choice, OnClick = onCancelled }
        };
    }

    /// <summary>고른 사진을 지우기 전에 한 번 더 묻는다.</summary>
    /// <param name="onDeleted">지운 뒤 할 일.</param>
    /// <param name="onCancelled">지우지 않을 때 할 일.</param>
    public List<PhoneRow> GetDeleteConfirmation(HashSet<ChatMessage> selected, Action onDeleted, Action onCancelled)
    {
        return new List<PhoneRow>
        {
            new() { Text = this.Translation.Get("album.confirm-delete-selected", new { count = selected.Count }) },
            new()
            {
                Text = this.Translation.Get("album.delete-selected", new { count = selected.Count }),
                Style = RowStyle.Button,
                OnClick = AfterDelay(() =>
                {
                    this.Chats.RemovePhotos(selected);
                    onDeleted();
                })
            },
            new() { Text = this.Translation.Get("album.keep"), Style = RowStyle.Choice, OnClick = onCancelled }
        };
    }

    /// <summary>내 사진은 찍은 장소, 받은 사진은 보낸 주민.</summary>
    private static string GetPhotoTitle(string npcName, ChatMessage message)
    {
        return message.FromMe ? message.Text : GetDisplayName(npcName);
    }

    /// <summary>목록을 나눠 보는 작은 버튼들.</summary>
    /// <param name="set">고른 버튼의 번호를 기억한다.</param>
    /// <param name="onFiltered">고른 뒤 할 일.</param>
    private List<PhoneRow> GetFilters(string key, IEnumerable<string> names, int current, Action<int> set, Action onFiltered)
    {
        return names.Select((name, i) => new PhoneRow
        {
            Text = this.Translation.Get($"{key}.{name}"),
            Style = RowStyle.Pill,
            IsHighlighted = i == current,
            OnClick = () =>
            {
                set(i);
                onFiltered();
            }
        }).ToList();
    }

    /// <summary>사진 한 장과 함께 온 글.</summary>
    /// <param name="steps">사진첩의 앞뒤 사진으로 넘기는 일.</param>
    /// <param name="onWallpaperChanged">배경화면으로 정하거나 해제한 뒤 할 일.</param>
    public List<PhoneRow> GetPhoto(string npcName, ChatMessage message, (Action? Previous, Action? Next) steps, Action onWallpaperChanged, Action onOpenChat, Action onDelete)
    {
        var rows = new List<PhoneRow>
        {
            new() { Text = GetDisplayName(npcName), Detail = PhoneText.FormatDate(message.Day), Style = RowStyle.Header, Npc = Game1.getCharacterFromName(npcName) },
            new() { Photo = message.Photo, Style = RowStyle.Photo, OnPrevious = steps.Previous, OnNext = steps.Next },
            new() { Text = message.Text },
            this.GetWallpaperButton(message.Photo!, onWallpaperChanged)
        };
        if (this.Chats.IsInChat(npcName, message))
            rows.Add(new PhoneRow { Text = this.Translation.Get("album.open-chat"), Style = RowStyle.Button, OnClick = onOpenChat });
        rows.Add(new PhoneRow { Text = this.Translation.Get("album.delete"), Style = RowStyle.Button, OnClick = onDelete });
        return rows;
    }

    /// <summary>카메라로 찍은 사진 한 장.</summary>
    /// <param name="steps">사진첩의 앞뒤 사진으로 넘기는 일.</param>
    /// <param name="extraRows">다른 모드가 더한 버튼.</param>
    /// <param name="onWallpaperChanged">배경화면으로 정하거나 해제한 뒤 할 일.</param>
    public List<PhoneRow> GetMyPhoto(ChatMessage entry, (Action? Previous, Action? Next) steps, List<PhoneRow> extraRows, Action onWallpaperChanged, Action onSend, Action onDelete)
    {
        var rows = new List<PhoneRow>
        {
            new() { Text = entry.Text, Detail = PhoneText.FormatDate(entry.Day), Style = RowStyle.Header },
            new() { Photo = entry.Photo, Style = RowStyle.Photo, OnPrevious = steps.Previous, OnNext = steps.Next }
        };
        if (entry.Photo!.People.Count > 0)
            rows.Add(new PhoneRow { Text = this.Translation.Get("album.people", new { names = string.Join(", ", entry.Photo.People.Select(GetDisplayName)) }) });
        rows.Add(new PhoneRow { Text = this.Translation.Get("album.send"), Style = RowStyle.Button, OnClick = onSend });
        rows.AddRange(extraRows);
        rows.Add(this.GetWallpaperButton(entry.Photo, onWallpaperChanged));
        rows.Add(new PhoneRow { Text = this.Translation.Get("album.delete"), Style = RowStyle.Button, OnClick = onDelete });
        return rows;
    }

    /// <summary>사진을 지우기 전에 한 번 더 묻는다.</summary>
    /// <param name="onDeleted">지운 뒤 할 일.</param>
    /// <param name="onCancelled">지우지 않을 때 할 일.</param>
    public List<PhoneRow> GetDeleteConfirmation(string npcName, ChatMessage entry, Action onDeleted, Action onCancelled)
    {
        return new List<PhoneRow>
        {
            new() { Text = GetPhotoTitle(npcName, entry), Detail = PhoneText.FormatDate(entry.Day), Style = RowStyle.Header },
            new() { Photo = entry.Photo, Style = RowStyle.Photo },
            new() { Text = this.Translation.Get("album.confirm-delete") },
            new()
            {
                Text = this.Translation.Get("album.delete"),
                Style = RowStyle.Button,
                OnClick = AfterDelay(() =>
                {
                    this.Chats.RemovePhoto(entry);
                    onDeleted();
                })
            },
            new() { Text = this.Translation.Get("album.keep"), Style = RowStyle.Choice, OnClick = onCancelled }
        };
    }

    /// <summary>화면이 뜬 직후에는 눌리지 않게 한다.</summary>
    private static Action AfterDelay(Action action)
    {
        long shownAt = Environment.TickCount64;
        return () =>
        {
            if (Environment.TickCount64 - shownAt >= ConfirmDelay)
                action();
        };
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

    /// <summary>글자 크기, 화면 모양, 날씨 효과, 로딩 화면, 배경화면, 할 일 알림, 생일을 바꾸는 화면.</summary>
    /// <param name="onChanged">값을 바꾼 뒤 할 일.</param>
    public List<PhoneRow> GetSettings(Action onChanged, Action onOpenWallpapers, Action onOpenBirthday)
    {
        // 설정 파일에 다른 크기를 적었으면 가장 가까운 것에서 시작한다
        int current = 0;
        for (int i = 1; i < TextScales.Length; i++)
        {
            if (Math.Abs(TextScales[i].Scale - PhoneDraw.TextScale) < Math.Abs(TextScales[current].Scale - PhoneDraw.TextScale))
                current = i;
        }
        int reminder = this.Config.ReminderTime == 0 ? 0 : Enumerable.Range(1, ReminderTimes.Length - 1).MinBy(i => Math.Abs(ReminderTimes[i] - this.Config.ReminderTime));
        string[] reminderNames = ReminderTimes.Select(time => time == 0 ? this.Translation.Get("settings.reminder.off").ToString() : this.Text.FormatTime(time)).ToArray();
        return new List<PhoneRow>
        {
            this.GetStepper("settings.text-size", this.GetNames("settings.text-size", TextScales.Select(entry => entry.Name)), current, i => PhoneDraw.TextScale = TextScales[i].Scale, onChanged),
            this.GetStepper("settings.theme", this.GetNames("settings.theme", PhoneTheme.All.Select(theme => theme.Id)), Array.IndexOf(PhoneTheme.All, PhoneTheme.Current), i => PhoneTheme.Current = PhoneTheme.All[i], onChanged),
            this.GetStepper("settings.weather", this.GetNames("settings.weather", new[] { "off", "on" }), WeatherEffect.IsEnabled ? 1 : 0, i => WeatherEffect.IsEnabled = i == 1, onChanged),
            this.GetStepper("settings.splash", this.GetNames("settings.splash", new[] { "off", "on" }), this.Config.SplashScreen ? 1 : 0, i => this.Config.SplashScreen = i == 1, onChanged),
            new() { Text = this.Translation.Get("app.wallpapers"), Detail = ">", OnClick = onOpenWallpapers },
            this.GetStepper("settings.reminder", reminderNames, reminder, i => this.Config.ReminderTime = ReminderTimes[i], onChanged),
            new() { Text = this.Translation.Get("settings.birthday"), Detail = $"{this.GetBirthdayText()} >", OnClick = onOpenBirthday }
        };
    }

    /// <summary>플레이어의 생일을 고르는 달력.</summary>
    /// <param name="onChanged">생일을 바꾼 뒤 할 일.</param>
    public List<PhoneRow> GetBirthdayPicker(Action onChanged)
    {
        (int season, int day) = this.ParseBirthday();
        void Choose(int newSeason, int newDay) => this.Chats.Birthday = newSeason == 0 ? "" : $"{BirthdaySeasons[newSeason]} {newDay}";

        var rows = new List<PhoneRow> { this.GetStepper("settings.season", this.GetNames("settings.season", BirthdaySeasons), season, i => Choose(i, day), onChanged) };
        if (season > 0)
        {
            rows.AddRange(Enumerable.Range(1, WorldDate.DaysPerMonth).Select(i => new PhoneRow
            {
                Text = i.ToString(),
                Style = RowStyle.Cell,
                IsHighlighted = i == day,
                OnClick = () =>
                {
                    Choose(season, i);
                    onChanged();
                }
            }));
        }
        rows.Add(new PhoneRow { Text = this.Translation.Get("settings.birthday-hint"), IsSmall = true });
        return rows;
    }

    /// <returns><see cref="BirthdaySeasons"/>의 번호와 날짜. 생일이 없으면 번호가 0이다.</returns>
    private (int Season, int Day) ParseBirthday()
    {
        string[] parts = this.Chats.Birthday.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int season = parts.Length == 2 ? Array.IndexOf(BirthdaySeasons, parts[0]) : 0;
        return season > 0 && int.TryParse(parts[1], out int day) && day is >= 1 and <= WorldDate.DaysPerMonth ? (season, day) : (0, 1);
    }

    private string GetBirthdayText()
    {
        (int season, int day) = this.ParseBirthday();
        return season == 0 ? this.Translation.Get("settings.season.none") : PhoneText.FormatDate((season - 1) * WorldDate.DaysPerMonth + day - 1);
    }

    private string[] GetNames(string key, IEnumerable<string> ids)
    {
        return ids.Select(id => this.Translation.Get($"{key}.{id}").ToString()).ToArray();
    }

    /// <param name="names">화면에 보여줄 값의 이름.</param>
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
            Detail = names[current],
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

    private void Send(NPC npc, Item item, Action onSent, Action onFailed)
    {
        // 하나 남은 물건은 보내면 사라지므로 먼저 복사해 둔다
        Item gift = item.getOne();
        if (this.Gifts!.TrySend(npc, item, out _))
        {
            this.Chats.AddGift(npc.Name, gift);
            onSent();
        }
        else
            onFailed();
    }

    private List<PhoneRow> Message(string key)
    {
        return new List<PhoneRow> { new() { Text = this.Translation.Get(key) } };
    }
}
