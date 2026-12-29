using EugeneCha.GiftDelivery.Framework;
using StardewValley;

namespace EugeneCha.GiftDelivery;

/// <inheritdoc />
public sealed class GiftDeliveryApi : IGiftDeliveryApi
{
    private readonly GiftService Service;

    /// <inheritdoc />
    public event Action<string> ReplyReceived
    {
        add => this.Service.PhoneReplyReceived += value;
        remove => this.Service.PhoneReplyReceived -= value;
    }

    internal GiftDeliveryApi(GiftService service)
    {
        this.Service = service;
    }

    /// <inheritdoc />
    public bool CanSend(NPC npc, Item item, out string? reason)
    {
        reason = this.Service.Rules.GetBlockReason(Game1.player, this.Service.GetState(), npc, item, daysAhead: 0, GiftChannel.Phone);
        return reason is null;
    }

    /// <inheritdoc />
    public bool TrySend(NPC npc, Item item, out string? reason)
    {
        reason = this.Service.Send(npc, item, daysAhead: 0, GiftChannel.Phone);
        return reason is null;
    }

    /// <inheritdoc />
    public string[] GetUnreadReplies()
    {
        return this.Service.GetState().PhoneReplies.Select(reply => reply.Id).ToArray();
    }

    /// <inheritdoc />
    public bool TryGetReply(string id, out string npcName, out string text)
    {
        PhoneReply? reply = this.Service.GetState().PhoneReplies.Find(p => p.Id == id);
        npcName = reply?.NpcName ?? "";
        text = reply?.Text ?? "";
        return reply is not null;
    }

    /// <inheritdoc />
    public bool TryGetReplyGift(string id, out string itemId, out string mood)
    {
        PhoneReply? reply = this.Service.GetState().PhoneReplies.Find(p => p.Id == id);
        itemId = reply?.ItemId ?? "";
        mood = reply?.Mood ?? "";
        return itemId != "";
    }

    /// <inheritdoc />
    public void MarkRead(string id)
    {
        this.Service.MarkPhoneReplyRead(id);
    }
}
