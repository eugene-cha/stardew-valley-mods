using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using SObject = StardewValley.Object;

namespace EugeneCha.GiftDelivery.Framework;

/// <summary>누구에게 무엇을 언제 보낼 수 있는지 판단한다.</summary>
internal sealed class GiftRules
{
    /// <summary>단순한 선물이 아니라 관계나 이벤트를 바꾸는 아이템.</summary>
    private static readonly HashSet<string> SpecialItems = new()
    {
        "(O)277", // 시든 꽃다발
        "(O)458", // 꽃다발
        "(O)460", // 인어의 펜던트
        "(O)808", // 공허의 유령 펜던트
        "(O)809"  // 영화표
    };

    private readonly ITranslationHelper Translation;

    public GiftRules(ITranslationHelper translation)
    {
        this.Translation = translation;
    }

    public static bool IsGiftable(Item? item)
    {
        return item is SObject obj
            && obj.canBeGivenAsGift()
            && !obj.questItem.Value
            && !obj.HasContextTag("not_giftable")
            && !SpecialItems.Contains(obj.QualifiedItemId);
    }

    /// <summary>플레이어가 이미 만났고 선물을 받을 수 있는 주민 목록.</summary>
    public static List<NPC> GetRecipients(Farmer player)
    {
        var recipients = new List<NPC>();
        foreach (string name in player.friendshipData.Keys)
        {
            NPC? npc = Game1.getCharacterFromName(name);
            if (npc is not null && CanEverReceive(player, npc))
                recipients.Add(npc);
        }
        return recipients;
    }

    public static bool IsBirthday(NPC npc, int totalDays)
    {
        WorldDate date = WorldDate.ForDaysPlayed(totalDays);
        return npc.Birthday_Season == date.SeasonKey && npc.Birthday_Day == date.DayOfMonth;
    }

    /// <summary>선물이 도착할 때 게임의 횟수 제한에 걸리는지 확인한다.</summary>
    public static bool IsOverLimitToday(Farmer player, NPC npc)
    {
        if (!player.friendshipData.TryGetValue(npc.Name, out Friendship friendship))
            return true;

        return friendship.GiftsToday >= 1
            || (friendship.GiftsThisWeek >= NPC.maxGiftsPerWeek && !IsWeeklyLimitExempt(player, npc, Game1.Date.TotalDays));
    }

    /// <summary>보낼 수 없는 이유를 구한다. 보낼 수 있으면 <c>null</c>이다.</summary>
    public string? GetBlockReason(Farmer player, PlayerState state, NPC npc, Item item, int daysAhead, GiftChannel channel)
    {
        if (!IsGiftable(item))
            return this.Translation.Get("block.item");
        if (!CanEverReceive(player, npc))
            return this.Translation.Get("block.npc");
        if (HasRejection(npc, item))
            return this.Translation.Get("block.rejects-item");

        int now = DeliverySchedule.ToMinutes(Game1.timeOfDay);
        if (channel == GiftChannel.Phone && now > DeliverySchedule.LastPhoneSend)
            return this.Translation.Get("block.phone-closed");
        if (channel == GiftChannel.Mailbox && daysAhead == 0 && now > DeliverySchedule.SameDayCutoff)
            return this.Translation.Get("block.same-day-closed");

        // 이미 준 선물과 배송 중인 선물을 함께 센다
        Friendship friendship = player.friendshipData[npc.Name];
        int today = Game1.Date.TotalDays;
        int arrivalDay = today + daysAhead;
        int week = DeliverySchedule.GetGiftWeek(arrivalDay);
        List<Parcel> inTransit = state.Parcels.FindAll(p => p.NpcName == npc.Name && !p.Delivered);

        if ((daysAhead == 0 && friendship.GiftsToday >= 1) || inTransit.Exists(p => p.ArrivalDay == arrivalDay))
            return this.Translation.Get("block.daily-limit");

        int weekCount = inTransit.Count(p => DeliverySchedule.GetGiftWeek(p.ArrivalDay) == week);
        if (week == DeliverySchedule.GetGiftWeek(today))
            weekCount += friendship.GiftsThisWeek;
        if (weekCount >= NPC.maxGiftsPerWeek && !IsWeeklyLimitExempt(player, npc, arrivalDay))
            return this.Translation.Get("block.weekly-limit");

        return null;
    }

    private static bool IsWeeklyLimitExempt(Farmer player, NPC npc, int totalDays)
    {
        return player.spouse == npc.Name || IsBirthday(npc, totalDays);
    }

    private static bool CanEverReceive(Farmer player, NPC npc)
    {
        return npc is not Child
            && npc.CanReceiveGifts()
            && player.friendshipData.TryGetValue(npc.Name, out Friendship friendship)
            && !friendship.IsDivorced()
            && (!npc.SpeaksDwarvish() || player.canUnderstandDwarves);
    }

    private static bool HasRejection(NPC npc, Item item)
    {
        return npc.TryGetDialogue($"RejectItem_{item.QualifiedItemId}") is not null
            || npc.TryGetDialogue($"RejectItem_{item.ItemId}") is not null;
    }
}
