using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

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
    public Photo? Photo { get; set; }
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

/// <summary>주민들이 글과 사진을 올리는 마을 소식.</summary>
/// <remarks>글은 번역 키 <c>post.주민.종류</c>, 답글은 <c>post.주민.종류.답글주민</c>에 있다. 전용 글이 없는 주민은 <c>post.any.종류</c>를 쓴다.</remarks>
internal sealed class VillageNews
{
    public const int MaxPosts = 24;

    /// <summary>다시 쓰지 않고 기억할 글의 수. 한 달 남짓이다.</summary>
    private const int MaxRecentLines = 90;

    /// <summary>플레이어의 사진에 답글을 달 만한 호감도 (하트 2개).</summary>
    private const int MinCommenterFriendship = 500;

    private const int MaxPlayerComments = 4;
    private const int GiftPostChance = 40;

    /// <summary>전용 글이 없는 주민까지 넣어 글쓴이를 고를 확률.</summary>
    private const int AnyAuthorChance = 15;

    private sealed record Line(string Key, string Author, string Kind, string Text, string? PhotoTag, List<(string NpcName, string Text)> Comments);

    private readonly List<Line> Lines = new();
    private readonly ITranslationHelper Translation;
    private readonly ChatLog Chats;
    private readonly VillagerLines VillagerLines;
    private readonly Conversation Conversation;

    private NewsState State => this.Chats.News;

    public VillageNews(ITranslationHelper translation, ChatLog chats, VillagerLines villagerLines, Conversation conversation)
    {
        this.Translation = translation;
        this.Chats = chats;
        this.VillagerLines = villagerLines;
        this.Conversation = conversation;
    }

    /// <summary>지금까지 올라온 글을 최근 것부터 가져온다.</summary>
    public List<NewsPost> GetPosts()
    {
        return this.State.Posts
            .Where(post => IsPast(post.Day, post.Time))
            .OrderByDescending(post => post.Day)
            .ThenByDescending(post => post.Time)
            .ToList();
    }

    public static List<NewsComment> GetComments(NewsPost post)
    {
        return post.Comments
            .Where(comment => IsPast(comment.Day, comment.Time))
            .OrderBy(comment => comment.Day)
            .ThenBy(comment => comment.Time)
            .ToList();
    }

    /// <summary>아직 보지 않은 주민의 글과, 내 글에 달린 답글 수.</summary>
    public int CountNew()
    {
        bool IsNew(int day, int time) => IsPast(day, time) && Compare(day, time, this.State.SeenDay, this.State.SeenTime) > 0;
        return this.State.Posts.Sum(post => post.NpcName == ""
            ? post.Comments.Count(comment => IsNew(comment.Day, comment.Time))
            : IsNew(post.Day, post.Time) ? 1 : 0);
    }

    public void MarkSeen()
    {
        this.State.SeenDay = Game1.Date.TotalDays;
        this.State.SeenTime = Game1.timeOfDay;
        this.Chats.SaveNews();
    }

    /// <summary>방금 내 글에 답글을 단 주민들.</summary>
    public List<string> GetNewCommenters()
    {
        return this.State.Posts
            .Where(post => post.NpcName == "")
            .SelectMany(post => post.Comments)
            .Where(comment => comment.Day == Game1.Date.TotalDays && comment.Time == Game1.timeOfDay)
            .Select(comment => comment.NpcName)
            .Distinct()
            .ToList();
    }

    public void Like(NewsPost post)
    {
        post.Liked = true;
        this.Chats.SaveNews();
        if (Game1.getCharacterFromName(post.NpcName) is { } npc)
            this.Conversation.AddBonus(npc);
    }

    public bool IsPosted(Photo photo)
    {
        return this.State.Posts.Any(post => post.NpcName == "" && post.Photo?.IsSame(photo) == true);
    }

    /// <summary>카메라로 찍은 사진을 올린다. 찍힌 주민과 친한 주민이 차례로 답글을 단다.</summary>
    public NewsPost PostMyPhoto(ChatMessage entry)
    {
        Photo photo = entry.Photo!;
        var post = new NewsPost { Text = entry.Text, Photo = photo, Day = Game1.Date.TotalDays, Time = Game1.timeOfDay };
        List<NPC> commenters = GetWriters()
            .Where(npc => Game1.player.friendshipData[npc.Name].Points >= MinCommenterFriendship)
            .OrderByDescending(npc => photo.People.Contains(npc.Name))
            .ThenBy(_ => Game1.random.Next())
            .Take(Game1.random.Next(2, MaxPlayerComments + 1))
            .ToList();

        int minutes = 0;
        foreach (NPC npc in commenters)
        {
            minutes += Game1.random.Next(1, 9) * 10;
            (int day, int time) = AddMinutes(post.Day, post.Time, minutes);
            string text = this.VillagerLines.Pick(npc, "photo", photo.People.Contains(npc.Name) ? "me" : "any");
            post.Comments.Add(new NewsComment { NpcName = npc.Name, Text = text, Day = day, Time = time });
        }
        this.Add(post);
        return post;
    }

    /// <summary>휴대폰으로 보낸 선물이 아주 마음에 들었으면 가끔 자랑한다.</summary>
    public void OnGiftReply(string npcName, string itemId, string mood)
    {
        if (mood is not ("love" or "birthday") || Game1.random.Next(100) >= GiftPostChance)
            return;
        Line? line = this.Lines.Find(line => line.Author == npcName && line.Kind == "gift");
        if (line is null || this.State.RecentLines.Contains(line.Key))
            return;

        (int day, int time) = AddMinutes(Game1.Date.TotalDays, Game1.timeOfDay, Game1.random.Next(3, 16) * 10);
        var photo = new Photo { Kind = Game1.random.Next(2) == 0 ? Photo.Scene.Home : Photo.Scene.Gift, NpcName = npcName, ItemId = itemId, IsHappy = true };
        this.AddLine(line, npcName, day, time, photo, Game1.random, new HashSet<string>());
    }

    /// <summary>아침에 오늘 올라올 글을 정한다. 같은 날을 다시 불러와도 결과가 같다.</summary>
    public void PlanDay()
    {
        // 모드가 켜질 때는 게임의 언어가 아직 정해지지 않아 아침마다 읽는다
        this.LoadLines();

        int today = Game1.Date.TotalDays;
        List<NPC> writers = GetWriters();
        if (this.State.LastPlannedDay == today || writers.Count == 0)
            return;

        this.State.LastPlannedDay = today;
        Random random = Utility.CreateDaySaveRandom(2718);
        HashSet<string> names = writers.Select(npc => npc.Name).ToHashSet();
        int count = random.Next(2, 4);

        // 축제와 생일 이야기는 빠뜨리지 않는다
        string date = $"{Game1.Date.SeasonKey}{Game1.Date.DayOfMonth}";
        foreach (Line line in this.Lines.Where(line => names.Contains(line.Author) && (line.Kind == date || IsBirthday(line, names))))
        {
            this.AddLine(line, line.Author, today, PickTime(random, 7, 10), null, random, names);
            count--;
        }

        List<string> recentAuthors = this.State.Posts.Where(post => post.Day >= today - 2).Select(post => post.NpcName).ToList();
        for (; count > 0; count--)
        {
            List<(string Author, List<Line> Lines)> candidates = writers
                .Where(npc => !recentAuthors.Contains(npc.Name))
                .Select(npc => (Author: npc.Name, Lines: this.GetFreshLines(npc.Name)))
                .Where(candidate => candidate.Lines.Count > 0)
                .ToList();
            List<(string Author, List<Line> Lines)> regulars = candidates.Where(candidate => candidate.Lines[0].Author != "any").ToList();
            if (regulars.Count > 0 && random.Next(100) >= AnyAuthorChance)
                candidates = regulars;
            if (candidates.Count == 0)
                break;

            (string author, List<Line> lines) = candidates[random.Next(candidates.Count)];
            recentAuthors.Add(author);
            this.AddLine(lines[random.Next(lines.Count)], author, today, PickTime(random, 9, 22), null, random, names);
        }
        this.Chats.SaveNews();
    }

    /// <summary>이 계절이나 평소에 쓰는 글 중 최근에 쓰지 않은 것.</summary>
    private List<Line> GetFreshLines(string npcName)
    {
        string owner = this.Lines.Exists(line => line.Author == npcName) ? npcName : "any";
        return this.Lines
            .Where(line => line.Author == owner && (line.Kind == Game1.Date.SeasonKey || line.Kind.StartsWith("daily")) && !this.State.RecentLines.Contains(line.Key))
            .ToList();
    }

    private void AddLine(Line line, string author, int day, int time, Photo? photo, Random random, HashSet<string> commenters)
    {
        var post = new NewsPost { NpcName = author, Text = InsertName(line.Text), Photo = photo ?? TakePhoto(line.PhotoTag, author, time), Day = day, Time = time };
        foreach ((string npcName, string text) in line.Comments.Where(comment => commenters.Contains(comment.NpcName)))
        {
            (int commentDay, int commentTime) = AddMinutes(day, time, random.Next(1, 13) * 10);
            post.Comments.Add(new NewsComment { NpcName = npcName, Text = InsertName(text), Day = commentDay, Time = commentTime });
        }

        List<string> recent = this.State.RecentLines;
        recent.Remove(line.Key);
        recent.Add(line.Key);
        if (recent.Count > MaxRecentLines)
            recent.RemoveAt(0);
        this.Add(post);
    }

    private void Add(NewsPost post)
    {
        List<NewsPost> posts = this.State.Posts;
        posts.Add(post);
        if (posts.Count > MaxPosts)
            posts.RemoveAt(0);
        this.Chats.SaveNews();
    }

    /// <summary>번역에서 글과 답글을 모은다. 글 뒤의 <c>| 사진</c>은 selfie, home 또는 물건 ID다.</summary>
    private void LoadLines()
    {
        this.Lines.Clear();
        var comments = new List<(string PostKey, string NpcName, string Text)>();
        foreach (Translation entry in this.Translation.GetTranslations().Where(entry => entry.Key.StartsWith("post.")))
        {
            string[] key = entry.Key.Split('.');
            string[] text = entry.ToString().Split('|', StringSplitOptions.TrimEntries);
            if (key.Length == 4)
                comments.Add((string.Join('.', key[..3]), key[3], text[0]));
            else
                this.Lines.Add(new Line(entry.Key, key[1], key[2], text[0], text.Length > 1 ? text[1] : null, new List<(string, string)>()));
        }
        foreach (var comment in comments)
            this.Lines.Find(line => line.Key == comment.PostKey)?.Comments.Add((comment.NpcName, comment.Text));
    }

    /// <summary>글을 쓸 수 있는 주민.</summary>
    private static List<NPC> GetWriters()
    {
        return Friends.GetAll().Where(npc => !npc.SpeaksDwarvish() || Game1.player.canUnderstandDwarves).ToList();
    }

    private static bool IsBirthday(Line line, HashSet<string> names)
    {
        return line.Kind.StartsWith("birthday-")
            && line.Kind["birthday-".Length..] is var name
            && names.Contains(name)
            && Friends.GetDaysToBirthday(Game1.getCharacterFromName(name)) == 0;
    }

    private static Photo? TakePhoto(string? tag, string npcName, int time)
    {
        return tag switch
        {
            null => null,
            "selfie" when !Game1.isRaining => Photo.TakeSelfie(npcName, time),
            "selfie" or "home" => new Photo { Kind = Photo.Scene.Home, NpcName = npcName },
            _ => new Photo { Kind = Photo.Scene.Gift, NpcName = npcName, ItemId = tag }
        };
    }

    private static string InsertName(string text)
    {
        return text.Replace("@", Game1.player.Name);
    }

    private static int PickTime(Random random, int firstHour, int lastHour)
    {
        return random.Next(firstHour, lastHour) * 100 + random.Next(6) * 10;
    }

    /// <summary>게임 시각에 분을 더한다. 자정을 넘기면 다음 날 아침 7시부터 이어진다.</summary>
    private static (int Day, int Time) AddMinutes(int day, int time, int minutes)
    {
        int total = time / 100 * 60 + time % 100 + minutes;
        if (total >= 24 * 60)
            (day, total) = (day + 1, 7 * 60 + total % 60);
        return (day, total / 60 * 100 + total % 60);
    }

    private static bool IsPast(int day, int time)
    {
        return Compare(day, time, Game1.Date.TotalDays, Game1.timeOfDay) <= 0;
    }

    private static int Compare(int day, int time, int otherDay, int otherTime)
    {
        return day != otherDay ? day.CompareTo(otherDay) : time.CompareTo(otherTime);
    }
}
