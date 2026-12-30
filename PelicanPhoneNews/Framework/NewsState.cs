namespace EugeneCha.PelicanPhoneNews.Framework;

/// <summary>마을 소식에 달린 답글.</summary>
public sealed class NewsComment
{
    public string NpcName { get; set; } = "";
    public string Text { get; set; } = "";
    public int Day { get; set; }
    public int Time { get; set; }
}

/// <summary>마을 소식에 올라온 글 하나.</summary>
public sealed class NewsPost
{
    /// <summary>글쓴이. 플레이어가 올렸으면 비어 있다.</summary>
    public string NpcName { get; set; } = "";

    public string Text { get; set; } = "";

    /// <summary>휴대폰 모드가 만든 사진.</summary>
    public string? Photo { get; set; }
    public int Day { get; set; }
    public int Time { get; set; }
    public bool Liked { get; set; }
    public List<NewsComment> Comments { get; set; } = new();
}

/// <summary>마을 소식의 저장 데이터.</summary>
public sealed class NewsState
{
    /// <summary>오래된 글이 앞에 온다. 아직 시간이 되지 않은 글과 답글도 들어 있다.</summary>
    public List<NewsPost> Posts { get; set; } = new();

    /// <summary>최근에 쓴 글의 번역 키. 한동안 다시 쓰지 않는다.</summary>
    public List<string> RecentLines { get; set; } = new();

    /// <summary>주민의 글을 정한 마지막 날.</summary>
    public int LastPlannedDay { get; set; }

    /// <summary>앱을 마지막으로 열어 본 날과 시각.</summary>
    public int SeenDay { get; set; }
    public int SeenTime { get; set; }
}
