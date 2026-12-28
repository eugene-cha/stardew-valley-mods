using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using SObject = StardewValley.Object;

namespace EugeneCha.GiftDelivery.Framework;

/// <summary>발송, 도착, 답장으로 이어지는 선물의 전체 과정을 처리한다.</summary>
internal sealed class GiftService
{
    private const int ReplyVariants = 3;

    private readonly IModHelper Helper;
    private readonly IMonitor Monitor;
    private readonly GiftStorage Storage;
    private readonly string LetterPrefix;

    public GiftRules Rules { get; }

    /// <summary>휴대폰 답장이 도착하면 답장 ID와 함께 발생한다.</summary>
    public event Action<string>? PhoneReplyReceived;

    public GiftService(string modId, IModHelper helper, IMonitor monitor)
    {
        this.Helper = helper;
        this.Monitor = monitor;
        this.Storage = new GiftStorage(modId, monitor);
        this.Rules = new GiftRules(helper.Translation);
        this.LetterPrefix = $"{modId}_";
    }

    public PlayerState GetState()
    {
        return this.Storage.Load(Game1.player);
    }

    /// <summary>가방의 물건 하나를 보낸다.</summary>
    /// <returns>실패한 이유. 성공하면 <c>null</c>이다.</returns>
    public string? Send(NPC npc, Item item, int daysAhead, GiftChannel channel)
    {
        Farmer player = Game1.player;
        PlayerState state = this.Storage.Load(player);

        int slot = player.Items.IndexOf(item);
        if (slot < 0)
            return this.Helper.Translation.Get("block.item");
        if (this.Rules.GetBlockReason(player, state, npc, item, daysAhead, channel) is { } reason)
            return reason;

        int now = DeliverySchedule.ToMinutes(Game1.timeOfDay);
        int arrival = channel == GiftChannel.Phone
            ? now
            : DeliverySchedule.PickParcelArrival(daysAhead, now, Game1.random);
        var parcel = new Parcel
        {
            Id = Guid.NewGuid().ToString("N"),
            NpcName = npc.Name,
            Channel = channel,
            ArrivalDay = Game1.Date.TotalDays + daysAhead,
            ArrivalTime = arrival,
            ReplyTime = DeliverySchedule.PickReply(arrival, Game1.random)
        };

        this.Storage.StoreItem(player, parcel.Id, item.getOne());
        player.Items[slot] = item.ConsumeStack(1);
        state.Parcels.Add(parcel);
        this.Storage.Save(player, state);

        // 휴대폰 선물은 바로 도착 처리해서 횟수에 반영한다
        if (channel == GiftChannel.Phone)
            this.Process(endOfDay: false);
        return null;
    }

    /// <summary>시간이 된 도착과 답장을 처리한다.</summary>
    /// <param name="endOfDay">하루가 끝나는 중이면 오늘 몫을 모두 앞당겨 처리한다. 생일은 날짜가 바뀌기 전에 판정해야 하기 때문이다.</param>
    public void Process(bool endOfDay)
    {
        Farmer player = Game1.player;
        PlayerState state = this.Storage.Load(player);
        if (state.Parcels.Count == 0)
            return;

        int today = Game1.Date.TotalDays;
        int now = endOfDay ? int.MaxValue : DeliverySchedule.ToMinutes(Game1.timeOfDay);
        bool IsDue(Parcel parcel, int time) => parcel.ArrivalDay < today || (parcel.ArrivalDay == today && time <= now);

        bool changed = false;
        int newLetters = 0;
        var phoneReplies = new List<string>();

        foreach (Parcel parcel in state.Parcels.ToArray())
        {
            if (!IsDue(parcel, parcel.ArrivalTime))
                continue;

            NPC? npc = Game1.getCharacterFromName(parcel.NpcName);
            var gift = this.Storage.GetItem(player, parcel.Id) as SObject;

            if (gift is null)
            {
                this.Monitor.Log($"The gift for {parcel.NpcName} is missing, so its parcel was removed.", LogLevel.Warn);
                state.Parcels.Remove(parcel);
                changed = true;
                continue;
            }

            if (!parcel.Delivered)
            {
                changed = true;
                if (npc is null || GiftRules.IsOverLimitToday(player, npc))
                {
                    this.AddReturnLetter(player, state, parcel, npc, gift);
                    state.Parcels.Remove(parcel);
                    newLetters++;
                    continue;
                }

                // 호감도는 답장 때 오르지만, 횟수는 도착할 때 차감한다
                Friendship friendship = player.friendshipData[npc.Name];
                friendship.GiftsToday++;
                friendship.GiftsThisWeek++;
                friendship.LastGiftDate = new WorldDate(Game1.Date);
                parcel.Delivered = true;
            }

            if (!IsDue(parcel, parcel.ReplyTime))
                continue;

            changed = true;
            state.Parcels.Remove(parcel);
            this.Storage.TakeItem(player, parcel.Id);
            if (npc is null)
                continue;

            string text = this.PickReplyText(npc, gift);
            this.ApplyFriendship(player, npc, gift);

            if (parcel.Channel == GiftChannel.Phone)
            {
                state.PhoneReplies.Add(new PhoneReply { Id = parcel.Id, NpcName = npc.Name, Text = text });
                phoneReplies.Add(parcel.Id);
            }
            else
            {
                this.AddReplyLetter(player, state, parcel.Id, npc.displayName, text);
                newLetters++;
            }
        }

        if (!changed)
            return;

        if (endOfDay && newLetters > 0)
            state.NotifyInMorning = true;
        this.Storage.Save(player, state);

        if (newLetters > 0)
        {
            this.InvalidateMail();
            if (!endOfDay)
                this.NotifyMail();
        }
        foreach (string id in phoneReplies)
            this.PhoneReplyReceived?.Invoke(id);
    }

    /// <summary>아침에 밤사이 온 편지를 알리고, 읽어줄 휴대폰 모드가 없으면 휴대폰 답장을 편지로 바꾼다.</summary>
    public void StartDay()
    {
        Farmer player = Game1.player;
        PlayerState state = this.Storage.Load(player);
        bool convertReplies = this.PhoneReplyReceived is null && state.PhoneReplies.Count > 0;

        if (convertReplies)
        {
            foreach (PhoneReply reply in state.PhoneReplies)
            {
                string name = Game1.getCharacterFromName(reply.NpcName)?.displayName ?? reply.NpcName;
                this.AddReplyLetter(player, state, reply.Id, name, reply.Text);
            }
            state.PhoneReplies.Clear();
            this.InvalidateMail();
        }

        if (convertReplies || state.NotifyInMorning)
        {
            state.NotifyInMorning = false;
            this.Storage.Save(player, state);
            this.NotifyMail();
        }
    }

    /// <summary>모든 플레이어의 읽지 않은 편지를 게임의 편지 데이터에 넣는다.</summary>
    public void AddLettersTo(IDictionary<string, string> mail)
    {
        if (!Context.IsWorldReady)
            return;

        foreach (Farmer player in Game1.getAllFarmers())
        {
            foreach ((string id, Letter letter) in this.Storage.Load(player).Letters)
                mail[id] = letter.Text;
        }
    }

    /// <summary>편지를 닫으면 기록을 지우고, 반송 편지면 물건을 돌려준다.</summary>
    public void OnLetterClosed(LetterViewerMenu menu)
    {
        string? id = menu.mailTitle;
        if (id is null || !id.StartsWith(this.LetterPrefix))
            return;

        Farmer player = Game1.player;
        PlayerState state = this.Storage.Load(player);
        if (!state.Letters.Remove(id, out Letter? letter))
            return;

        this.Storage.Save(player, state);
        player.mailReceived.Remove(id);
        if (letter.ReturnedParcelId is not null && this.Storage.TakeItem(player, letter.ReturnedParcelId) is { } item)
            Game1.PerformActionWhenPlayerFree(() => player.addItemByMenuIfNecessary(item));
    }

    public void InvalidateMail()
    {
        this.Helper.GameContent.InvalidateCache(asset => asset.NameWithoutLocale.IsEquivalentTo("Data/mail"));
    }

    public void MarkPhoneReplyRead(string id)
    {
        PlayerState state = this.GetState();
        if (state.PhoneReplies.RemoveAll(reply => reply.Id == id) > 0)
            this.Storage.Save(Game1.player, state);
    }

    /// <summary>게임의 원래 선물 처리를 그대로 써서 취향, 품질, 생일, 배우자 보정을 적용한다. 횟수는 이미 도착할 때 반영했다.</summary>
    private void ApplyFriendship(Farmer player, NPC npc, SObject gift)
    {
        try
        {
            npc.receiveGift(gift, player, updateGiftLimitInfo: false, friendshipChangeMultiplier: 1, showResponse: false);
            player.completeQuest("25"); // 튜토리얼 퀘스트: 누군가에게 선물하기
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"Failed to apply the gift for {npc.Name}.\n{ex}", LogLevel.Error);
        }
    }

    private string PickReplyText(NPC npc, SObject gift)
    {
        string mood = npc.getGiftTasteForThisItem(gift) switch
        {
            NPC.gift_taste_love or 7 => "love", // 7: 스타드롭 차
            NPC.gift_taste_like => "like",
            NPC.gift_taste_dislike => "dislike",
            NPC.gift_taste_hate => "hate",
            _ => "neutral"
        };
        if (mood is not ("dislike" or "hate") && GiftRules.IsBirthday(npc, Game1.Date.TotalDays))
            mood = "birthday";

        int variant = Game1.random.Next(ReplyVariants) + 1;
        return this.Helper.Translation.Get($"reply.{mood}.{variant}", new { item = gift.DisplayName });
    }

    private void AddReplyLetter(Farmer player, PlayerState state, string id, string npcName, string text)
    {
        this.AddLetter(player, state, id, new Letter
        {
            Text = this.Helper.Translation.Get("letter.reply", new { npc = npcName, text })
        });
    }

    private void AddReturnLetter(Farmer player, PlayerState state, Parcel parcel, NPC? npc, SObject gift)
    {
        this.AddLetter(player, state, parcel.Id, new Letter
        {
            Text = this.Helper.Translation.Get("letter.return", new { npc = npc?.displayName ?? parcel.NpcName, item = gift.DisplayName }),
            ReturnedParcelId = parcel.Id
        });
    }

    private void AddLetter(Farmer player, PlayerState state, string id, Letter letter)
    {
        string mailId = this.LetterPrefix + id;
        state.Letters[mailId] = letter;
        player.mailbox.Add(mailId);
    }

    private void NotifyMail()
    {
        Game1.addHUDMessage(new HUDMessage(this.Helper.Translation.Get("hud.new-letter"), HUDMessage.newQuest_type));
    }
}
