using StardewValley;

namespace EugeneCha.PelicanPhone;

/// <summary>Gift Delivery 모드가 제공하는 API. GiftDelivery/IGiftDeliveryApi.cs와 같게 유지한다.</summary>
public interface IGiftDeliveryApi
{
    /// <summary>답장이 도착하면 답장 ID와 함께 발생한다.</summary>
    event Action<string> ReplyReceived;

    /// <summary>지금 보낼 수 있는지 확인한다.</summary>
    /// <param name="reason">보낼 수 없는 이유 (번역된 문장).</param>
    bool CanSend(NPC npc, Item item, out string? reason);

    /// <summary>플레이어 가방에 있는 물건 하나를 바로 보낸다.</summary>
    /// <param name="reason">실패한 이유 (번역된 문장).</param>
    bool TrySend(NPC npc, Item item, out string? reason);

    /// <summary>읽지 않은 답장의 ID를 오래된 순서로 가져온다.</summary>
    string[] GetUnreadReplies();

    /// <summary>답장 내용을 가져온다.</summary>
    bool TryGetReply(string id, out string npcName, out string text);

    /// <summary>답장을 받은 선물이 무엇이고 마음에 들었는지 가져온다.</summary>
    /// <param name="itemId">선물의 전체 아이템 ID.</param>
    /// <param name="mood"><c>love</c>, <c>like</c>, <c>neutral</c>, <c>dislike</c>, <c>hate</c> 또는 <c>birthday</c>.</param>
    bool TryGetReplyGift(string id, out string itemId, out string mood);

    /// <summary>답장을 읽음 처리한다. 읽은 답장은 삭제된다.</summary>
    void MarkRead(string id);
}
