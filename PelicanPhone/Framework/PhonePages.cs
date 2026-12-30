using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Quests;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰의 각 화면에 보여줄 내용을 만든다.</summary>
internal sealed class PhonePages
{
    private readonly ITranslationHelper Translation;
    private readonly IGiftDeliveryApi? Gifts;
    private readonly ChatLog Chats;
    private readonly Conversation Conversation;
    private readonly Errands Errands;
    private readonly VillageNews News;

    /// <summary>선물하기 기능을 쓸 수 있는지 (Gift Delivery가 설치됐는지).</summary>
    public bool HasGifts => this.Gifts is not null;

    public PhonePages(ITranslationHelper translation, IGiftDeliveryApi? gifts, ChatLog chats, Conversation conversation, Errands errands, VillageNews news)
    {
        this.Translation = translation;
        this.Gifts = gifts;
        this.Chats = chats;
        this.Conversation = conversation;
        this.Errands = errands;
        this.News = news;
    }

    /// <summary>받은 의뢰와 장소별 할 일.</summary>
    public List<PhoneRow> GetTasks(Action onOpenErrands)
    {
        List<LocationTasks> locations = TaskScanner.Scan();
        List<Quest> errands = this.Errands.GetAccepted();
        if (locations.Count == 0 && errands.Count == 0)
            return this.Message("tasks.none");

        var rows = new List<PhoneRow>();
        if (errands.Count > 0)
            rows.Add(new PhoneRow { Text = this.Translation.Get("errands.accepted"), Style = RowStyle.Header });
        rows.AddRange(errands.Select(quest => this.GetErrandRow(quest, null, onOpenErrands)));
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
                Detail = unread > 0 ? this.Translation.Get("messages.unread", new { count = unread }) : FormatDate(last.Day),
                Npc = Game1.getCharacterFromName(npcName),
                IsHighlighted = unread > 0,
                OnClick = () => onOpen(npcName)
            });
        }
        return rows.Count > 0 ? rows : this.Message("messages.none");
    }

    /// <summary>한 주민과의 대화방을 열고 읽음 처리한다.</summary>
    /// <param name="onAnswered">답을 보내거나 보상을 받은 뒤 할 일.</param>
    public List<PhoneRow> OpenChat(string npcName, Action<NPC> onGift, Action onAnswered)
    {
        this.Chats.MarkRead(npcName);

        NPC? npc = Game1.getCharacterFromName(npcName);
        var rows = new List<PhoneRow>();
        int? day = null;
        foreach (ChatMessage message in this.Chats.GetChat(npcName))
        {
            if (message.Day != day)
                rows.Add(new PhoneRow { Text = FormatDate(message.Day), Style = RowStyle.Date });
            day = message.Day;

            if (message.Photo is not null)
                rows.Add(new PhoneRow { Photo = message.Photo, Style = RowStyle.Photo });
            if (message.Text == "")
                continue;
            rows.Add(new PhoneRow
            {
                Text = message.Text,
                // 보상은 아이콘 때문에 말풍선이 넓어 시각을 붙일 자리가 없다
                Detail = !message.FromMe && message.ItemId is not null ? null : this.FormatTime(message.Time),
                ItemId = message.ItemId,
                Npc = message.FromMe ? null : npc,
                Style = message.FromMe ? RowStyle.Sent : RowStyle.Received
            });
        }
        if (npc is not null)
        {
            foreach (Quest quest in this.Errands.GetAccepted().Where(quest => quest.HasMoneyReward() && Errands.GetClient(quest) == npc))
                rows.Add(this.GetRewardButton(quest, onAnswered));
            foreach ((string text, Action send) in this.Conversation.GetChoices(npc))
                rows.Add(new PhoneRow { Text = text, Style = RowStyle.Choice, OnClick = () => { send(); onAnswered(); } });
        }
        if (this.HasGifts && npc is not null)
            rows.Add(new PhoneRow { Text = this.Translation.Get("friends.gift"), Style = RowStyle.Button, OnClick = () => onGift(npc) });
        return rows;
    }

    /// <summary>받은 의뢰와 게시판의 새 의뢰.</summary>
    /// <param name="onOpen">새 의뢰를 눌렀을 때 할 일.</param>
    /// <param name="onRewarded">주민이 없는 의뢰의 보상을 받은 뒤 할 일.</param>
    /// <param name="onFinished">의뢰를 끝내거나 보상을 받은 뒤 할 일. 의뢰한 주민의 이름을 받는다.</param>
    public List<PhoneRow> GetErrands(Action<Quest> onOpen, Action onRewarded, Action<string> onFinished)
    {
        this.Chats.LastErrandDay = Game1.Date.TotalDays;

        // 새 의뢰는 많을 수 있어 받은 의뢰를 먼저 보여준다
        var rows = new List<PhoneRow>();
        List<Quest> accepted = this.Errands.GetAccepted();
        if (accepted.Count > 0)
            rows.Add(new PhoneRow { Text = this.Translation.Get("errands.accepted"), Style = RowStyle.Header });
        List<Storage> storages = Storage.GetAll();
        foreach (Quest quest in accepted)
            this.AddErrand(rows, quest, storages, onRewarded, onFinished);

        rows.Add(new PhoneRow { Text = this.Translation.Get("errands.board"), Style = RowStyle.Header });
        List<Quest> offers = this.Errands.GetNew();
        if (offers.Count == 0)
            rows.AddRange(this.Message("errands.no-new"));
        rows.AddRange(offers.Select(offer => new PhoneRow
        {
            Text = offer.questTitle,
            SubText = FormatDescription(offer.questDescription),
            Detail = this.Errands.Locate(offer, storages) is null ? null : this.Translation.Get("errands.have").ToString(),
            Npc = Errands.GetClient(offer),
            OnClick = () => onOpen(offer)
        }));
        return rows;
    }

    /// <summary>받은 의뢰의 할 일과 기한.</summary>
    private PhoneRow GetErrandRow(Quest quest, string? subText, Action? onClick)
    {
        string deadline = quest.HasMoneyReward()
            ? this.Translation.Get("errands.done")
            : Errands.IsLastDay(quest)
                ? this.Translation.Get("errands.last-day")
                : this.Translation.Get("errands.days-left", new { days = quest.GetDaysLeft() });
        return new PhoneRow
        {
            Text = quest.HasMoneyReward() ? quest.questTitle : quest.currentObjective,
            SubText = subText,
            Detail = deadline,
            Npc = Errands.GetClient(quest),
            OnClick = onClick
        };
    }

    /// <summary>게시판에 붙은 의뢰 한 장.</summary>
    public List<PhoneRow> GetErrand(Quest offer, Action onAccepted)
    {
        var rows = new List<PhoneRow>
        {
            new() { Text = offer.questTitle, Style = RowStyle.Header, Npc = Errands.GetClient(offer) },
            new() { Text = FormatDescription(offer.questDescription) }
        };
        if (this.Errands.Locate(offer, Storage.GetAll()) is { } place)
            rows.Add(new PhoneRow { Text = place, IsHighlighted = true });
        rows.Add(new PhoneRow
        {
            Text = this.Translation.Get("errands.accept"),
            Style = RowStyle.Button,
            OnClick = () =>
            {
                this.Errands.Accept(offer);
                onAccepted();
            }
        });
        return rows;
    }

    private void AddErrand(List<PhoneRow> rows, Quest quest, List<Storage> storages, Action onRewarded, Action<string> onFinished)
    {
        NPC? client = Errands.GetClient(quest);
        bool hasReward = quest.HasMoneyReward();
        bool canFinish = Errands.CanFinish(quest);
        bool isMissing = quest is ItemDeliveryQuest && !hasReward && !canFinish;
        string? place = isMissing ? this.Errands.Locate(quest, storages) : null;
        rows.Add(this.GetErrandRow(quest, isMissing && place is null ? this.Translation.Get("errands.no-item").ToString() : null, null));
        if (place is not null)
            rows.Add(new PhoneRow { Text = place, IsHighlighted = true });

        if (hasReward)
            rows.Add(this.GetRewardButton(quest, client is null ? onRewarded : () => onFinished(client.Name)));
        else if (canFinish)
        {
            rows.Add(new PhoneRow
            {
                Text = this.Translation.Get(quest is ItemDeliveryQuest ? "errands.send" : "errands.tell"),
                Style = RowStyle.Button,
                OnClick = () =>
                {
                    this.Errands.Finish(quest);
                    onFinished(client!.Name);
                }
            });
        }
    }

    private PhoneRow GetRewardButton(Quest quest, Action onRewarded)
    {
        return new PhoneRow
        {
            Text = this.Translation.Get("errands.reward", new { money = quest.GetMoneyReward() }),
            Style = RowStyle.Button,
            OnClick = () =>
            {
                this.Errands.TakeReward(quest);
                onRewarded();
            }
        };
    }

    /// <summary>마을 소식. 최근 글부터 보여준다.</summary>
    public List<PhoneRow> GetNews(Action<NewsPost> onOpen)
    {
        this.News.MarkSeen();

        var rows = new List<PhoneRow>();
        foreach (NewsPost post in this.News.GetPosts())
            this.AddPost(rows, post, () => onOpen(post));
        return rows.Count > 0 ? rows : this.Message("news.none");
    }

    /// <summary>글 하나와 답글.</summary>
    public List<PhoneRow> GetPost(NewsPost post, Action onLiked)
    {
        var rows = new List<PhoneRow>();
        this.AddPost(rows, post, null);
        if (post.NpcName != "" && !post.Liked)
        {
            rows.Add(new PhoneRow
            {
                Text = this.Translation.Get("news.like"),
                Style = RowStyle.Button,
                OnClick = () =>
                {
                    this.News.Like(post);
                    onLiked();
                }
            });
        }

        rows.Add(new PhoneRow { Text = this.Translation.Get("news.comments"), Style = RowStyle.Header });
        List<NewsComment> comments = VillageNews.GetComments(post);
        if (comments.Count == 0)
            rows.AddRange(this.Message("news.no-comments"));
        rows.AddRange(comments.Select(comment => new PhoneRow
        {
            Text = comment.Text,
            SubText = $"{GetDisplayName(comment.NpcName)}, {this.FormatTime(comment.Time)}",
            Npc = Game1.getCharacterFromName(comment.NpcName)
        }));
        return rows;
    }

    private void AddPost(List<PhoneRow> rows, NewsPost post, Action? onClick)
    {
        int comments = VillageNews.GetComments(post).Count;
        rows.Add(new PhoneRow
        {
            Text = post.NpcName == "" ? Game1.player.Name : GetDisplayName(post.NpcName),
            SubText = $"{FormatDate(post.Day)}, {this.FormatTime(post.Time)}",
            Hearts = post.Liked ? 1 : 0,
            Detail = comments > 0 ? this.Translation.Get("news.count", new { count = comments }).ToString() : null,
            Npc = Game1.getCharacterFromName(post.NpcName),
            Style = RowStyle.Header,
            OnClick = onClick
        });
        if (post.Photo is not null)
            rows.Add(new PhoneRow { Photo = post.Photo, Style = RowStyle.Photo, OnClick = onClick });
        rows.Add(new PhoneRow { Text = post.Text, OnClick = onClick });
    }

    /// <summary>받은 사진과 내가 찍은 사진 목록.</summary>
    public List<PhoneRow> GetAlbum(Action<string, ChatMessage> onOpen)
    {
        List<PhoneRow> rows = this.Chats.GetPhotos()
            .Select(entry => new PhoneRow
            {
                Text = entry.Message.FromMe ? entry.Message.Text : GetDisplayName(entry.NpcName),
                SubText = FormatDate(entry.Message.Day),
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
            new() { Text = GetDisplayName(npcName), Detail = FormatDate(message.Day), Style = RowStyle.Header, Npc = Game1.getCharacterFromName(npcName) },
            new() { Photo = message.Photo, Style = RowStyle.Photo },
            new() { Text = message.Text },
            this.GetWallpaperButton(message.Photo!, onWallpaperChanged),
            new() { Text = this.Translation.Get("album.open-chat"), Style = RowStyle.Button, OnClick = onOpenChat }
        };
    }

    /// <summary>카메라로 찍은 사진 한 장.</summary>
    /// <param name="onWallpaperChanged">배경화면으로 정하거나 해제한 뒤 할 일.</param>
    public List<PhoneRow> GetMyPhoto(ChatMessage entry, Action onWallpaperChanged, Action onSend, Action<NewsPost> onPosted, Action onDeleted)
    {
        var rows = new List<PhoneRow>
        {
            new() { Text = entry.Text, Detail = FormatDate(entry.Day), Style = RowStyle.Header },
            new() { Photo = entry.Photo, Style = RowStyle.Photo }
        };
        if (entry.Photo!.People.Count > 0)
            rows.Add(new PhoneRow { Text = this.Translation.Get("album.people", new { names = string.Join(", ", entry.Photo.People.Select(GetDisplayName)) }) });
        rows.Add(new PhoneRow { Text = this.Translation.Get("album.send"), Style = RowStyle.Button, OnClick = onSend });
        if (!this.News.IsPosted(entry.Photo))
            rows.Add(new PhoneRow { Text = this.Translation.Get("album.post"), Style = RowStyle.Button, OnClick = () => onPosted(this.News.PostMyPhoto(entry)) });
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
    private string Summarize(ChatMessage message)
    {
        if (message.FromMe && message.ItemId is not null)
            return this.Translation.Get("messages.sent", new { item = message.Text });
        return message.Text == "" ? this.Translation.Get("messages.photo") : message.Text;
    }

    private static string GetDisplayName(string npcName)
    {
        return Game1.getCharacterFromName(npcName)?.displayName ?? npcName;
    }

    private static string FormatDate(int day)
    {
        return SDate.From(WorldDate.ForDaysPlayed(day)).ToLocaleString(withYear: false);
    }

    /// <summary>게시판 글에서 종이에 맞춘 빈칸과 빈 줄을 없앤다.</summary>
    private static string FormatDescription(string text)
    {
        IEnumerable<string> lines = text.Split('\n').Select(line => Regex.Replace(line, @"\s+", " ").Trim());
        return string.Join("\n", lines.Where(line => line.Length > 0));
    }

    /// <summary>오전과 오후를 붙인 시각.</summary>
    private string FormatTime(int time)
    {
        // 게임의 시각은 새벽에 2400, 2500으로 이어진다
        string key = time % 2400 < 1200 ? "time.am" : "time.pm";
        return this.Translation.Get(key, new { time = Game1.getTimeOfDayString(time) });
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
