namespace EugeneCha.GiftDelivery.Framework;

/// <summary>선물을 보낸 경로. 답장도 같은 경로로 온다.</summary>
public enum GiftChannel
{
    Mailbox,
    Phone
}

/// <summary>배송 중이거나 답장을 기다리는 선물. 물건 자체는 <see cref="GiftStorage"/>에 있다.</summary>
public sealed class Parcel
{
    public string Id { get; set; } = "";
    public string NpcName { get; set; } = "";
    public GiftChannel Channel { get; set; }
    public int ArrivalDay { get; set; }
    public int ArrivalTime { get; set; }
    public int ReplyTime { get; set; }
    public bool Delivered { get; set; }
}

/// <summary>아직 읽지 않은 편지.</summary>
public sealed class Letter
{
    public string Text { get; set; } = "";

    /// <summary>편지를 닫을 때 돌려줄 소포 ID (반송 편지만).</summary>
    public string? ReturnedParcelId { get; set; }
}

/// <summary>아직 읽지 않은 휴대폰 답장.</summary>
public sealed class PhoneReply
{
    public string Id { get; set; } = "";
    public string NpcName { get; set; } = "";
    public string Text { get; set; } = "";

    /// <summary>답장을 받은 선물. 0.3.0 전에 온 답장은 비어 있다.</summary>
    public string ItemId { get; set; } = "";
    public string Mood { get; set; } = "";
}

/// <summary>플레이어 한 명의 저장 데이터.</summary>
public sealed class PlayerState
{
    public List<Parcel> Parcels { get; set; } = new();
    public Dictionary<string, Letter> Letters { get; set; } = new();
    public List<PhoneReply> PhoneReplies { get; set; } = new();

    /// <summary>주민마다 마지막으로 보낸 답장. 같은 말을 연달아 하지 않게 하는 데 쓴다.</summary>
    public Dictionary<string, string> LastReplies { get; set; } = new();

    /// <summary>자는 동안 새 편지가 도착해 아침에 알려야 하는지.</summary>
    public bool NotifyInMorning { get; set; }
}
