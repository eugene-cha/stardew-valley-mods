using Microsoft.Xna.Framework;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

internal enum RowStyle
{
    Normal,

    /// <summary>장소 이름 같은 제목.</summary>
    Header,

    /// <summary>대화방의 날짜. 글 없이 보낸 사진의 시각도 이렇게 쓴다.</summary>
    Date,

    /// <summary>주민이 보낸 말풍선.</summary>
    Received,

    /// <summary>내가 보낸 말풍선.</summary>
    Sent,

    /// <summary>폭을 가득 채운 사진.</summary>
    Photo,

    /// <summary>사진첩의 격자에 세 장씩 놓는 작은 사진.</summary>
    Thumbnail,

    /// <summary>누르는 버튼.</summary>
    Button,

    /// <summary>글 아래에 옆으로 늘어놓는 작은 버튼.</summary>
    Pill,

    /// <summary>골라서 보낼 답.</summary>
    Choice,

    /// <summary>답 고르기의 제목. 오른쪽의 <see cref="PhoneRow.Detail"/>을 누르면 다른 답이 나온다.</summary>
    ReplyTitle,

    /// <summary>대화방 아래의 버튼. 이어지면 폭을 나눠 옆으로 놓는다.</summary>
    Action,

    /// <summary><c>&lt;</c>와 <c>&gt;</c>로 값을 바꾸는 줄. 값은 <see cref="PhoneRow.Detail"/>이다.</summary>
    Stepper,

    /// <summary>달력의 날짜. 한 줄에 일곱 칸씩 놓는다.</summary>
    Cell
}

/// <summary>글 없이 아이콘만 있는 작은 버튼의 그림.</summary>
internal enum PillIcon
{
    None,

    /// <summary>사진첩에 저장.</summary>
    Save,

    /// <summary>저장됨.</summary>
    Saved
}

/// <summary>휴대폰 화면의 한 줄.</summary>
internal sealed class PhoneRow
{
    public RowStyle Style { get; init; }
    public string Text { get; init; } = "";

    /// <summary>아래에 한 줄로 흐리게 보여줄 말. 길면 줄인다.</summary>
    public string? SubText { get; init; }

    /// <summary>오른쪽에 흐리게 보여줄 말. 말풍선에서는 옆에 붙는 시각이다.</summary>
    public string? Detail { get; init; }

    /// <summary><see cref="Detail"/> 위에 그릴 커서 그림. 있으면 글씨는 작게 쓴다.</summary>
    public Rectangle? DetailIcon { get; init; }

    /// <summary>지금은 할 수 없는 일이라 <see cref="DetailIcon"/>을 흐리게 보여줄지.</summary>
    public bool IsFaded { get; init; }

    /// <summary><see cref="RowStyle.Pill"/>을 글 대신 아이콘만 있는 둥근 버튼으로 그릴 때의 그림.</summary>
    public PillIcon PillIcon { get; init; }

    /// <summary>글을 조금 작게 쓸지. 긴 본문에 쓴다.</summary>
    public bool IsSmall { get; init; }

    /// <summary>글 앞에 다시 고르기 화살표를 그릴지.</summary>
    public bool HasRefreshIcon { get; init; }

    /// <summary>눈에 띄게 보여줄 줄인지 (오늘 생일, 새 메시지, 좋아요를 누른 버튼 등).</summary>
    public bool IsHighlighted { get; init; }

    /// <summary><see cref="SubText"/> 앞에 그릴 하트 수.</summary>
    public int Hearts { get; init; }

    public string? ItemId { get; init; }
    public NPC? Npc { get; init; }

    /// <summary>아이콘으로 쓸 게임 커서 그림 안의 위치.</summary>
    public Rectangle? CursorIcon { get; init; }

    /// <summary>사진. <see cref="RowStyle.Photo"/>가 아니면 왼쪽에 작게 보여준다.</summary>
    public Photo? Photo { get; init; }

    /// <summary><see cref="RowStyle.Stepper"/>에서 값을, <see cref="RowStyle.Photo"/>에서 사진을 앞뒤로 바꾸는 일. 더 바꿀 수 없으면 없다.</summary>
    public Action? OnPrevious { get; init; }
    public Action? OnNext { get; init; }

    /// <summary>키보드로 글을 쓰는 줄에서 글이 바뀌면 할 일. 지금까지 쓴 글은 <see cref="TypedText"/>이고, 비어 있으면 <see cref="Text"/>에 안내를 쓴다.</summary>
    public Action<string>? OnTyped { get; init; }
    public string TypedText { get; init; } = "";
    public int MaxLength { get; init; }

    /// <summary>줄을 누르면 할 일. 없으면 누를 수 없다.</summary>
    public Action? OnClick { get; init; }
}
