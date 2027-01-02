using System.Text.Json.Serialization;

namespace EugeneCha.PelicanPhoneNews.Framework;

/// <summary>마을 소식에 달린 답글.</summary>
public sealed class NewsComment
{
    /// <summary>글쓴이. 플레이어가 썼으면 비어 있다.</summary>
    public string NpcName { get; set; } = "";

    public string Text { get; set; } = "";
    public int Day { get; set; }
    public int Time { get; set; }

    /// <summary>플레이어가 쓴 답글에만 있다.</summary>
    public string Id { get; set; } = "";

    /// <summary>친구의 글에 달았으면 그 글의 <see cref="NewsPost.Id"/>.</summary>
    public string PostId { get; set; } = "";

    /// <summary>이 답글을 쓴 플레이어. 읽을 때 채운다.</summary>
    [JsonIgnore]
    public Writer? Writer { get; set; }
}

/// <summary>글이나 답글을 쓴 플레이어.</summary>
public sealed record Writer(long Id, string Name);

/// <summary>마을 소식에 올라온 글 하나.</summary>
public sealed class NewsPost
{
    /// <summary>광고이면 글쓴이가 이렇게 시작하고, 뒤에 광고주가 온다.</summary>
    public const string AdPrefix = "ad.";

    /// <summary>글쓴이. 플레이어가 올렸으면 비어 있다.</summary>
    public string NpcName { get; set; } = "";

    public string Text { get; set; } = "";

    /// <summary>휴대폰 모드가 만든 사진.</summary>
    public string? Photo { get; set; }
    public int Day { get; set; }
    public int Time { get; set; }
    public bool Liked { get; set; }
    public List<NewsComment> Comments { get; set; } = new();

    /// <summary>플레이어가 쓴 글에만 있다. 친구가 이 번호로 답글을 단다.</summary>
    public string Id { get; set; } = "";

    /// <summary>이 글을 쓴 친구. 읽을 때 채우고, 내 글과 주민의 글에는 없다.</summary>
    [JsonIgnore]
    public Writer? Friend { get; set; }

    [JsonIgnore]
    public bool IsMine => this.NpcName == "" && this.Friend is null;

    [JsonIgnore]
    public bool IsAd => this.NpcName.StartsWith(AdPrefix);
}

/// <summary>마을 소식의 저장 데이터.</summary>
public sealed class NewsState
{
    /// <summary>오래된 글이 앞에 온다. 아직 시간이 되지 않은 글과 답글도 들어 있고, 친구의 글은 없다.</summary>
    public List<NewsPost> Posts { get; set; } = new();

    /// <summary>내가 친구의 글에 단 답글. 친구가 여기서 읽어 간다.</summary>
    public List<NewsComment> FriendComments { get; set; } = new();

    /// <summary>앱을 열어 본, 친구의 글과 답글의 번호. 시각으로는 방금 올린 것을 가려낼 수 없다.</summary>
    public List<string> SeenFriendIds { get; set; } = new();

    /// <summary>최근에 쓴 글의 번역 키. 한동안 다시 쓰지 않는다.</summary>
    public List<string> RecentLines { get; set; } = new();

    /// <summary>이미 이야기한 집안일 (예: <c>wedding:Leah</c>). 아직 확인한 적이 없으면 <c>null</c>.</summary>
    public List<string>? Family { get; set; }

    /// <summary>지금까지 나온 광고의 번역 키. 광고주의 것을 다 쓰면 지우고 다시 쓴다.</summary>
    public List<string> RecentAds { get; set; } = new();
    public int LastAdDay { get; set; }

    /// <summary>주민의 글을 정한 마지막 날.</summary>
    public int LastPlannedDay { get; set; }

    /// <summary>앱을 마지막으로 열어 본 날과 시각.</summary>
    public int SeenDay { get; set; }
    public int SeenTime { get; set; }
}
