using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>휴대폰 화면의 한 줄.</summary>
internal sealed class PhoneRow
{
    public string Text { get; init; } = "";

    /// <summary>오른쪽에 흐리게 보여줄 말.</summary>
    public string? Detail { get; init; }

    /// <summary>장소 이름 같은 제목 줄인지.</summary>
    public bool IsHeader { get; init; }

    /// <summary>눈에 띄게 보여줄 줄인지 (오늘 생일 등).</summary>
    public bool IsHighlighted { get; init; }

    public string? ItemId { get; init; }
    public NPC? Npc { get; init; }

    /// <summary>답장에 붙은 사진. 있으면 글 대신 사진을 보여준다.</summary>
    public Photo? Photo { get; init; }

    /// <summary>줄을 누르면 할 일. 없으면 누를 수 없다.</summary>
    public Action? OnClick { get; init; }
}
