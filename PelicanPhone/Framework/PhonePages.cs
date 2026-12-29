using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰의 각 화면에 보여줄 내용을 만든다.</summary>
internal sealed class PhonePages
{
    private readonly ITranslationHelper Translation;
    private readonly IGiftDeliveryApi? Gifts;

    /// <summary>선물하기 기능을 쓸 수 있는지 (Gift Delivery가 설치됐는지).</summary>
    public bool HasGifts => this.Gifts is not null;

    public PhonePages(ITranslationHelper translation, IGiftDeliveryApi? gifts)
    {
        this.Translation = translation;
        this.Gifts = gifts;
    }

    public int CountUnreadReplies()
    {
        return this.Gifts?.GetUnreadReplies().Length ?? 0;
    }

    /// <summary>장소별 할 일.</summary>
    public List<PhoneRow> GetTasks()
    {
        List<LocationTasks> locations = TaskScanner.Scan();
        if (locations.Count == 0)
            return this.Message("tasks.none");

        var rows = new List<PhoneRow>();
        foreach (LocationTasks location in locations)
        {
            rows.Add(new PhoneRow { Text = location.Name, IsHeader = true });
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

        var rows = new List<PhoneRow> { new() { Text = this.Translation.Get("friends.birthdays"), IsHeader = true } };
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
            rows.Add(new PhoneRow { Text = this.Translation.Get("friends.all"), IsHeader = true });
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

    /// <summary>한 주민에게 보낼 수 있는 가방 속 물건.</summary>
    /// <param name="onSent">보낸 뒤 보여줄 안내 문장과 함께 호출된다.</param>
    public List<PhoneRow> GetGiftChoices(NPC npc, Action<string> onSent)
    {
        var rows = new List<PhoneRow> { new() { Text = this.Translation.Get("gift.title", new { npc = npc.displayName }), IsHeader = true, Npc = npc } };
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

            rows.Add(new PhoneRow
            {
                Text = $"{item.DisplayName} x{item.Stack}",
                Detail = this.Translation.Get("gift.send"),
                ItemId = item.QualifiedItemId,
                OnClick = () => onSent(this.Send(npc, item))
            });
        }

        if (rows.Count == 1)
            rows.Add(new PhoneRow { Text = blockReason ?? this.Translation.Get("gift.no-items") });
        return rows;
    }

    /// <summary>읽지 않은 답장 목록.</summary>
    public List<PhoneRow> GetReplies(Action<string> onOpen)
    {
        var rows = new List<PhoneRow>();
        foreach (string id in this.Gifts?.GetUnreadReplies() ?? Array.Empty<string>())
        {
            if (!this.Gifts!.TryGetReply(id, out string npcName, out _))
                continue;

            NPC? npc = Game1.getCharacterFromName(npcName);
            rows.Add(new PhoneRow
            {
                Text = npc?.displayName ?? npcName,
                Detail = this.Translation.Get(this.GetPhoto(id, npc) is null ? "replies.open" : "replies.photo"),
                Npc = npc,
                IsHighlighted = true,
                OnClick = () => onOpen(id)
            });
        }
        return rows.Count > 0 ? rows : this.Message("replies.none");
    }

    /// <summary>답장을 열고 읽음 처리한다.</summary>
    public List<PhoneRow> OpenReply(string id)
    {
        if (!this.Gifts!.TryGetReply(id, out string npcName, out string text))
            return this.Message("replies.none");

        NPC? npc = Game1.getCharacterFromName(npcName);
        var rows = new List<PhoneRow> { new() { Text = npc?.displayName ?? npcName, IsHeader = true, Npc = npc } };
        if (this.GetPhoto(id, npc) is { } photo)
            rows.Add(new PhoneRow { Photo = photo });
        rows.Add(new PhoneRow { Text = text });

        this.Gifts.MarkRead(id);
        return rows;
    }

    private Photo? GetPhoto(string replyId, NPC? npc)
    {
        return npc is not null && this.Gifts!.TryGetReplyGift(replyId, out string itemId, out string mood)
            ? Photo.TryCreate(replyId, npc, itemId, mood)
            : null;
    }

    private string Send(NPC npc, Item item)
    {
        string itemName = item.DisplayName;
        return this.Gifts!.TrySend(npc, item, out string? reason)
            ? this.Translation.Get("gift.sent", new { npc = npc.displayName, item = itemName })
            : reason ?? "";
    }

    private List<PhoneRow> Message(string key)
    {
        return new List<PhoneRow> { new() { Text = this.Translation.Get(key) } };
    }
}
