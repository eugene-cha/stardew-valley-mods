using Microsoft.Xna.Framework;

namespace EugeneCha.PelicanPhoneErrands;

/// <summary>Pelican Phone 모드가 제공하는 API. PelicanPhone/IPelicanPhoneApi.cs와 같게 유지한다.</summary>
/// <remarks>사진은 내용을 알 필요 없는 글로 주고받는다. 같은 사진은 같은 글이다.</remarks>
public interface IPelicanPhoneApi
{
    /// <summary>휴대폰으로 보낸 선물의 답장이 오면 주민 이름, 아이템 ID, 기분과 함께 발생한다.</summary>
    event Action<string, string, string> GiftReplyReceived;

    /// <summary>홈 화면에 앱을 더한다.</summary>
    /// <param name="icon">게임 커서 그림(LooseSprites/Cursors) 안의 아이콘 위치.</param>
    /// <param name="getBadge">아이콘에 붙일 수. 0이면 붙이지 않는다.</param>
    /// <param name="build">앱의 첫 화면을 채운다.</param>
    void AddApp(string id, Func<string> getName, Color color, Rectangle icon, Func<int> getBadge, Action<IPhoneScreen> build);

    /// <summary>할 일 앱의 맨 위에 내용을 더한다.</summary>
    void AddTasks(Action<IPhoneScreen> build);

    /// <summary>대화방의 말풍선 아래에 내용을 더한다. 주민 이름을 받는다.</summary>
    void AddChatRows(Action<IPhoneScreen, string> build);

    /// <summary>카메라로 찍은 사진 화면에 버튼을 더한다.</summary>
    /// <param name="isAvailable">이 사진에 버튼을 보여줄지.</param>
    /// <param name="onClick">화면, 사진, 찍은 장소를 받는다.</param>
    void AddPhotoAction(Func<string> getText, Func<string, bool> isAvailable, Action<IPhoneScreen, string, string> onClick);

    /// <summary>할 일을 알리는 시각에 함께 알릴 말을 더한다. 알릴 것이 없으면 <c>null</c>을 돌려준다.</summary>
    void AddReminder(Func<string?> getText);

    /// <summary>사진첩에서 지워도 남겨둘 사진을 알려준다.</summary>
    void KeepPhotos(Func<IEnumerable<string>> getPhotos);

    /// <summary>화면 왼쪽 아래에 알린다. 휴대폰을 여는 키가 뒤에 붙는다.</summary>
    void Notify(string text);

    /// <summary>대화방에 말풍선을 더한다.</summary>
    /// <param name="itemId">함께 보여줄 물건의 전체 아이템 ID.</param>
    void AddMessage(string npcName, string text, bool fromPlayer, string? itemId = null);

    /// <summary>플레이어가 이 주민에게 반말을 쓰는지.</summary>
    bool IsCasual(string npcName);

    /// <summary>오늘 주민들이 이야기할 플레이어의 큰일: <c>dating</c>(연애 시작), <c>wedding</c>(결혼), <c>baby</c>(아이). 없으면 <c>null</c>.</summary>
    string? GetLifeEvent();

    /// <summary>카메라로 찍은 사진을 본 주민의 말.</summary>
    string GetPhotoReaction(string npcName, string photo);

    /// <summary>오늘 아직 오르지 않았으면 호감도를 조금 올린다.</summary>
    void AddFriendshipBonus(string npcName);

    /// <summary>주민이 있는 곳에서 사진을 찍는다. 같은 종류라도 장소와 구도가 그때그때 다르다.</summary>
    /// <param name="kind"><c>selfie</c>(셀카나 전신사진), <c>home</c>(집), <c>item</c>(물건 자랑), <c>any</c>(풍경까지 아무거나).</param>
    /// <param name="time">찍는 시각. 주민의 일정과 하늘이 달라진다.</param>
    /// <param name="locationName">찍을 장소. 없으면 그 시각에 주민이 있을 곳이다. <c>@stars</c>처럼 <c>@</c>를 붙이면 하늘이나 먼 풍경이다.</param>
    /// <param name="friendName">함께 찍을 주민이나 플레이어의 아이.</param>
    string TakePhoto(string npcName, string kind, int time, string? itemId = null, string? locationName = null, string? friendName = null);

    /// <summary>사진첩에 있는 사진 가운데 이 기간의 것. 최근 것이 앞에 온다.</summary>
    string[] GetAlbumPhotos(int firstDay, int lastDay);

    /// <summary>사진첩에 있는 사진 가운데 카메라로 찍은 것. 최근 것이 앞에 온다.</summary>
    string[] GetMyPhotos();

    /// <summary>카메라로 찍은 사진에 나온 주민의 이름.</summary>
    string[] GetPeople(string photo);

    /// <summary>멀티플레이에서 친구가 카메라로 찍은 사진의 그림이 이 컴퓨터에 없으면 받아 온다. 그동안은 하늘 그림이 대신 나온다.</summary>
    /// <param name="playerId">사진을 찍은 친구의 ID.</param>
    void FetchPhoto(string photo, long playerId);

    string FormatDate(int day);

    string FormatTime(int time);
}

/// <summary>휴대폰의 한 화면. 위에서부터 차례로 채운다.</summary>
public interface IPhoneScreen
{
    /// <param name="hearts"><paramref name="subText"/> 앞에 그릴 하트 수.</param>
    void AddHeader(string text, string? subText = null, string? detail = null, string? npcName = null, int hearts = 0, Action? onClick = null);

    /// <param name="subText">아래에 한 줄로 흐리게 보여줄 말.</param>
    /// <param name="detail">오른쪽에 흐리게 보여줄 말.</param>
    /// <param name="isSmall">글을 조금 작게 쓸지. 긴 본문에 쓴다.</param>
    void AddRow(string text, string? subText = null, string? detail = null, string? npcName = null, bool isHighlighted = false, Action? onClick = null, bool isSmall = false);

    /// <summary>물건의 아이콘과 이름이 나오는 줄.</summary>
    /// <param name="itemId">전체 아이템 ID.</param>
    /// <param name="detail">오른쪽에 흐리게 보여줄 말.</param>
    void AddItem(string itemId, string? detail = null);

    void AddButton(string text, Action onClick);

    /// <summary>글 아래에 옆으로 늘어놓는 작은 버튼. 이어서 부르면 옆에 놓인다.</summary>
    /// <param name="icon">글씨 앞에 그릴, 게임 커서 그림(LooseSprites/Cursors) 안의 아이콘 위치.</param>
    /// <param name="isActive">좋아요를 누른 것처럼 켜진 버튼인지.</param>
    void AddSmallButton(string text, Rectangle? icon = null, Action? onClick = null, bool isActive = false);

    void AddPhoto(string photo, Action? onClick = null);

    /// <summary>여러 장 가운데 고를 작은 사진. 이어서 부르면 한 줄에 세 장씩 놓인다.</summary>
    void AddPhotoChoice(string photo, Action onClick);

    /// <summary>키보드로 글을 쓰는 줄. 한 화면에 하나만 둔다. 글이 바뀌면 화면을 다시 채운다.</summary>
    /// <param name="text">지금까지 쓴 글.</param>
    /// <param name="hint">비어 있을 때 흐리게 보여줄 말.</param>
    void AddTextInput(string text, string hint, int maxLength, Action<string> onChanged);

    /// <summary>주민의 사진을 사진첩에 저장하거나 빼는 작은 아이콘 버튼. <see cref="AddSmallButton"/>과 이어서 부르면 옆에 놓인다.</summary>
    /// <param name="text">사진과 함께 남길 글.</param>
    void AddSaveButton(string photo, string text, int day, int time);

    /// <summary>다음 화면을 연다. 뒤로 가면 지금 화면으로 온다.</summary>
    void Open(string title, Action<IPhoneScreen> build);

    void OpenApp(string id);

    void OpenChat(string npcName);

    void GoBack();

    /// <summary>지금 화면을 다시 채운다.</summary>
    void Refresh();
}
