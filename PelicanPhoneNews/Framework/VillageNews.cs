using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;

namespace EugeneCha.PelicanPhoneNews.Framework;

/// <summary>주민들이 글과 사진을 올리는 마을 소식.</summary>
/// <remarks>글은 번역 키 <c>post.주민.종류</c>, 답글은 <c>post.주민.종류.답글주민</c>에 있다. 전용 글이 없는 주민은 <c>post.any.종류</c>를 쓴다.</remarks>
internal sealed class VillageNews
{
    public const int MaxPosts = 24;

    /// <summary>다시 쓰지 않고 기억할 글의 수. 한 달 남짓이다.</summary>
    private const int MaxRecentLines = 90;

    /// <summary>플레이어의 사진에 답글을 달거나 큰일을 이야기할 만한 호감도 (하트 2개).</summary>
    private const int MinCommenterFriendship = 500;

    private const int MaxPlayerComments = 4;
    private const int GiftPostChance = 40;

    /// <summary>사진 표시가 없는 글에도 사진이 붙을 확률.</summary>
    private const int ExtraPhotoChance = 65;

    /// <summary>전용 글이 없는 주민까지 넣어 글쓴이를 고를 확률.</summary>
    private const int AnyAuthorChance = 15;

    /// <summary>플레이어의 큰일을 이야기하는 글의 수.</summary>
    private const int MaxLifePosts = 2;

    /// <summary>배우자가 올린 집안일에 답글을 다는 주민의 수.</summary>
    private const int MaxFamilyComments = 3;

    /// <summary>집안일을 이야기하는 글의 종류 앞에 붙는다.</summary>
    private const string Family = "family-";

    /// <summary>친구의 글에 단 답글을 보관할 수. 친구의 오래된 글은 사라진다.</summary>
    private const int MaxFriendComments = 60;

    private const string GreenRain = "green";

    private sealed record Line(string Key, string Author, string Kind, string Text, string? PhotoTag, bool IsSunny, List<(string NpcName, string Text)> Comments);

    private readonly List<Line> Lines = new();
    private readonly ITranslationHelper Translation;
    private readonly IPelicanPhoneApi Phone;
    private readonly NewsLog Log;
    private readonly CommentWriter Comments;
    private readonly Ads Ads;

    private NewsState State => this.Log.State;

    public VillageNews(ITranslationHelper translation, IPelicanPhoneApi phone, NewsLog log)
    {
        this.Translation = translation;
        this.Phone = phone;
        this.Log = log;
        this.Comments = new CommentWriter(translation, phone);
        this.Ads = new Ads(translation, phone);
    }

    /// <summary>친구가 답글을 달 수 있게, 0.8.0까지 쓴 내 글에도 번호를 붙인다.</summary>
    public void AddMissingIds()
    {
        List<NewsPost> posts = this.State.Posts.Where(post => post.IsMine && post.Id == "").ToList();
        if (posts.Count == 0)
            return;
        posts.ForEach(post => post.Id = MakeId());
        this.Log.Save();
    }

    private static string MakeId()
    {
        return Guid.NewGuid().ToString("N")[..12];
    }

    /// <summary>친구들이 직접 쓴 글. 주민의 글은 플레이어마다 따로다.</summary>
    public IEnumerable<NewsPost> GetFriendPosts()
    {
        foreach ((Writer friend, NewsState state) in this.Log.GetFriends())
        {
            foreach (NewsPost post in state.Posts.Where(post => post.NpcName == ""))
            {
                post.Friend = friend;
                yield return post;
            }
        }
    }

    /// <summary>친구가 그사이 고쳤을 수 있는 글을 다시 찾는다. 지웠으면 <c>null</c>이다.</summary>
    public NewsPost? Refresh(NewsPost post)
    {
        return post.Friend is null ? post : this.GetFriendPosts().FirstOrDefault(other => other.Id == post.Id && other.Friend!.Id == post.Friend.Id);
    }

    /// <summary>지금까지 올라온 글을 친구의 글과 함께 최근 것부터 가져온다. 같은 시각이면 나중에 올린 것이 먼저다.</summary>
    public List<NewsPost> GetPosts()
    {
        return this.GetFriendPosts().Concat(this.State.Posts).Reverse()
            .Where(post => IsPast(post.Day, post.Time))
            .OrderByDescending(post => post.Day)
            .ThenByDescending(post => post.Time)
            .ToList();
    }

    /// <summary>글에 달린 답글. 친구의 글에 단 것은 단 사람이 보관하므로 모두에게서 모은다.</summary>
    public List<NewsComment> GetComments(NewsPost post)
    {
        var me = new Writer(Game1.player.UniqueMultiplayerID, Game1.player.Name);
        foreach (NewsComment comment in post.Comments)
            comment.Writer = comment.NpcName == "" ? post.Friend ?? me : null;

        IEnumerable<NewsComment> comments = post.Comments;
        if (post.Id != "")
        {
            foreach ((Writer writer, NewsState state) in this.Log.GetFriends().Append((me, this.State)))
            {
                List<NewsComment> written = state.FriendComments.Where(comment => comment.PostId == post.Id).ToList();
                written.ForEach(comment => comment.Writer = writer);
                comments = comments.Concat(written);
            }
        }
        return comments
            .Where(comment => IsPast(comment.Day, comment.Time))
            .OrderBy(comment => comment.Day)
            .ThenBy(comment => comment.Time)
            .ToList();
    }

    /// <summary>아직 보지 않은 주민과 친구의 글, 나에게 단 답글 수.</summary>
    public int CountNew()
    {
        bool IsNew(int day, int time) => IsPast(day, time) && Compare(day, time, this.State.SeenDay, this.State.SeenTime) > 0;
        return this.State.Posts.Count(post => !post.IsMine && !post.IsAd && IsNew(post.Day, post.Time))
            + this.GetAnswers().Count(comment => IsNew(comment.Day, comment.Time))
            + this.GetUnseenFriendItems().Count;
    }

    public void MarkSeen()
    {
        this.State.SeenDay = Game1.Date.TotalDays;
        this.State.SeenTime = Game1.timeOfDay;
        this.State.SeenFriendIds = this.GetFriendItems().Select(item => item.Id).ToList();
        this.Log.Save();
    }

    /// <summary>주민이 내 글에 단 답글과, 제 글에 달린 내 답글에 답한 것. 아직 시간이 되지 않은 것도 있다.</summary>
    private IEnumerable<NewsComment> GetAnswers()
    {
        return this.State.Posts.SelectMany(post => post.Comments.Where(comment => comment.NpcName != "" && (post.IsMine || comment.NpcName == post.NpcName)));
    }

    /// <summary>그 뒤로 오늘 나에게 답글을 단 주민들.</summary>
    /// <param name="since">지난번에 확인한 시각. 멀티플레이에서는 10분보다 길게 건너뛰기도 한다.</param>
    public List<string> GetNewCommenters(int since)
    {
        return this.GetAnswers()
            .Where(comment => comment.Day == Game1.Date.TotalDays && comment.Time > since && comment.Time <= Game1.timeOfDay)
            .Select(comment => comment.NpcName)
            .Distinct()
            .ToList();
    }

    /// <summary>아직 앱에서 보지 않은 친구의 글과, 나에게 단 친구의 답글.</summary>
    public List<(string Id, string FriendName, bool IsPost)> GetUnseenFriendItems()
    {
        return this.GetFriendItems().Where(item => !this.State.SeenFriendIds.Contains(item.Id)).ToList();
    }

    /// <summary>친구의 글 모두와, 내 글이나 내가 답글을 단 글에 친구가 단 답글.</summary>
    private List<(string Id, string FriendName, bool IsPost)> GetFriendItems()
    {
        long me = Game1.player.UniqueMultiplayerID;
        List<NewsPost> friendPosts = this.GetFriendPosts().Where(post => post.Id != "").ToList();
        List<(string, string, bool)> items = friendPosts.Select(post => (post.Id, post.Friend!.Name, true)).ToList();
        foreach (NewsPost post in friendPosts.Concat(this.State.Posts.Where(post => post.IsMine)))
        {
            List<NewsComment> comments = this.GetComments(post);
            if (post.IsMine || comments.Exists(comment => comment.Writer?.Id == me))
                items.AddRange(comments.Where(comment => comment.Writer is not null && comment.Writer.Id != me).Select(comment => (comment.Id, comment.Writer!.Name, false)));
        }
        return items;
    }

    /// <summary>좋아요를 누르거나 취소한다. 취소해도 이미 오른 호감도는 그대로고, 하루에 한 번만 오른다.</summary>
    public void ToggleLike(NewsPost post)
    {
        post.Liked = !post.Liked;
        this.Log.Save();
        if (post.Liked)
            this.Phone.AddFriendshipBonus(post.NpcName);
    }

    public bool IsPosted(string photo)
    {
        return this.State.Posts.Any(post => post.NpcName == "" && post.Photo == photo);
    }

    /// <summary>내가 쓴 글이나 사진을 올린다. 사진에 찍히거나 글에 이름이 나온 주민부터, 친한 주민이 차례로 답글을 단다.</summary>
    /// <param name="photo">카메라로 찍은 사진.</param>
    /// <param name="place">글이 없을 때 대신 보여줄, 사진을 찍은 장소.</param>
    public NewsPost PostMine(string text, string? photo, string place = "")
    {
        string[] people = photo is null ? Array.Empty<string>() : this.Phone.GetPeople(photo);
        var post = new NewsPost { Id = MakeId(), Text = text == "" ? place : text, Photo = photo, Day = Game1.Date.TotalDays, Time = Game1.timeOfDay };
        List<NPC> commenters = GetWriters()
            .Where(npc => Game1.player.friendshipData[npc.Name].Points >= MinCommenterFriendship)
            .OrderByDescending(npc => people.Contains(npc.Name) || CommentWriter.IsMentioned(npc, text))
            .ThenBy(_ => Game1.random.Next())
            .Take(Game1.random.Next(2, MaxPlayerComments + 1))
            .ToList();

        // 최근에 달린 답글은 되풀이하지 않는다
        HashSet<string> used = this.State.Posts.Where(other => other.NpcName == "").SelectMany(other => other.Comments).Select(comment => comment.Text).ToHashSet();
        int minutes = 0;
        foreach (NPC npc in commenters)
        {
            minutes += Game1.random.Next(1, 9) * 10;
            (int day, int time) = AddMinutes(post.Day, post.Time, minutes);
            string comment = this.Comments.Write(npc, text, photo, people.Contains(npc.Name), used);
            used.Add(comment);
            post.Comments.Add(new NewsComment { NpcName = npc.Name, Text = comment, Day = day, Time = time });
        }
        this.Add(post);
        return post;
    }

    /// <summary>내 글을 지운다. 친구의 휴대폰에서도 사라진다.</summary>
    public void Remove(NewsPost post)
    {
        this.State.Posts.Remove(post);
        this.Log.Save();
    }

    /// <summary>답글을 단다. 주민의 글이면 그 주민이 하루에 한 번 답하고 호감도가 조금 오른다.</summary>
    public void AddComment(NewsPost post, string text)
    {
        int today = Game1.Date.TotalDays;
        var comment = new NewsComment { Id = MakeId(), Text = text, Day = today, Time = Game1.timeOfDay };
        if (post.Friend is not null)
        {
            comment.PostId = post.Id;
            List<NewsComment> comments = this.State.FriendComments;
            comments.Add(comment);
            if (comments.Count > MaxFriendComments)
                comments.RemoveAt(0);
        }
        else
        {
            post.Comments.Add(comment);
            if (!post.IsMine && Game1.getCharacterFromName(post.NpcName) is { } npc)
            {
                if (!this.GetAnswers().Any(answer => answer.NpcName == npc.Name && answer.Day >= today && post.Comments.Contains(answer)))
                {
                    (int day, int time) = AddMinutes(today, comment.Time, Game1.random.Next(1, 7) * 10);
                    HashSet<string> used = this.GetAnswers().Select(answer => answer.Text).ToHashSet();
                    post.Comments.Add(new NewsComment { NpcName = npc.Name, Text = this.Comments.WriteAnswer(npc, text, used), Day = day, Time = time });
                }
                this.Phone.AddFriendshipBonus(npc.Name);
            }
        }
        this.Log.Save();
    }

    /// <summary>내가 단 답글을 지운다. 남은 내 답글이 없으면 주민이 한 답도 함께 사라진다.</summary>
    public void RemoveComment(NewsPost post, NewsComment comment)
    {
        this.State.FriendComments.Remove(comment);
        if (post.Comments.Remove(comment) && !post.IsMine && !post.Comments.Exists(other => other.NpcName == ""))
            post.Comments.RemoveAll(other => other.NpcName == post.NpcName);
        this.Log.Save();
    }

    /// <summary>친구의 글에 붙은 사진을 받아 둔다.</summary>
    public void FetchPhotos()
    {
        foreach (NewsPost post in this.GetFriendPosts().Where(post => post.Photo is not null))
            this.Phone.FetchPhoto(post.Photo!, post.Friend!.Id);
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
        string photo = this.Phone.TakePhoto(npcName, "item", time, itemId);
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
        int count = Game1.isGreenRain ? 4 : random.Next(2, 4);

        // 축제와 생일 이야기는 빠뜨리지 않는다
        string date = $"{Game1.Date.SeasonKey}{Game1.Date.DayOfMonth}";
        foreach (Line line in this.Lines.Where(line => names.Contains(line.Author) && (line.Kind == date || IsBirthday(line, names))))
        {
            this.AddLine(line, line.Author, today, PickTime(random, 7, 10), null, random, names);
            count--;
        }

        // 플레이어의 큰일은 친한 주민들이 이야기한다. 연인이나 배우자는 뺀다.
        string? life = this.Phone.GetLifeEvent();
        if (life is not null)
        {
            foreach (NPC npc in writers.Where(npc => IsGoodFriend(npc.Name)).OrderBy(_ => random.Next()).Take(MaxLifePosts))
            {
                Line? line = this.Lines.Find(line => line.Author == npc.Name && line.Kind == life) ?? this.Lines.Find(line => line.Author == "any" && line.Kind == life);
                if (line is null)
                    continue;
                this.AddLine(line, npc.Name, today, PickTime(random, 9, 20), null, random, names);
                count--;
            }
        }

        // 배우자는 집안일을 직접 올린다
        foreach (FamilyEvent item in FamilyNews.Check(this.State).Where(item => names.Contains(item.NpcName)))
            this.AddFamilyPost(item, writers, random);

        if (this.Ads.TryWrite(this.State, random, names, PickTime(random, 9, 21)) is { } ad)
            this.Add(ad);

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
            Line line = lines[random.Next(lines.Count)];
            this.AddLine(line, author, today, PickTime(random, line), null, random, names);
        }
        this.Log.Save();
    }

    private void AddFamilyPost(FamilyEvent item, List<NPC> writers, Random random)
    {
        Line? line = this.Lines.Find(line => line.Author == item.NpcName && line.Kind == Family + item.Kind) ?? this.Lines.Find(line => line.Author == "any" && line.Kind == Family + item.Kind);
        if (line is null)
            return;

        int day = Game1.Date.TotalDays;
        int time = PickTime(random, 9, 14);
        string? photo = item.ChildName is not null && item.CanWalk ? this.Phone.TakePhoto(item.NpcName, "selfie", time, locationName: "Town", friendName: item.ChildName)
            : item.Kind == "wedding" ? this.Phone.TakePhoto(item.NpcName, "selfie", time, locationName: "Town")
            : item.Kind is "baby" or "engaged" or "anniversary" ? this.Phone.TakePhoto(item.NpcName, "selfie", time)
            : null;
        // 주민과 이름이 같은 아이는 게임이 이름 뒤에 빈칸을 붙여 둔다
        string text = item.ChildName is null ? line.Text : InsertChild(line.Text, item.ChildName.Trim());
        var post = new NewsPost { NpcName = item.NpcName, Text = InsertName(text), Photo = photo, Day = day, Time = time };

        HashSet<string> used = new();
        foreach (NPC npc in writers.Where(npc => IsGoodFriend(npc.Name)).OrderBy(_ => random.Next()))
        {
            if (post.Comments.Count >= MaxFamilyComments)
                break;
            if (this.Comments.WriteToFamily(npc, used) is not { } comment)
                continue;
            used.Add(comment);
            (int commentDay, int commentTime) = AddMinutes(day, time, random.Next(1, 19) * 10);
            post.Comments.Add(new NewsComment { NpcName = npc.Name, Text = comment, Day = commentDay, Time = commentTime });
        }
        this.Add(post);
    }

    /// <summary>아이의 이름을 넣는다. 글은 받침이 있는 이름에 맞춰 쓰고("이", "은", "이야"), 받침이 없으면 바꾼다.</summary>
    private static string InsertChild(string text, string name)
    {
        if (name[^1] is not (>= '가' and <= '힣') || (name[^1] - '가') % 28 == 0)
        {
            text = Regex.Replace(text, @"(?<=\{\{child\}\})(이야|이에요|이란다|이래요|이다|이|은|을)(?!\p{L})", match => match.Value switch
            {
                "이" => "가",
                "은" => "는",
                "을" => "를",
                "이에요" => "예요",
                _ => match.Value[1..]
            });
        }
        return text.Replace("{{child}}", name);
    }

    /// <summary>플레이어의 일을 제 일처럼 이야기할 만한 사이인지. 연인과 배우자는 아니다.</summary>
    private static bool IsGoodFriend(string npcName)
    {
        Friendship friendship = Game1.player.friendshipData[npcName];
        return friendship.Points >= MinCommenterFriendship && !friendship.IsDating() && !friendship.IsEngaged() && !friendship.IsMarried();
    }

    /// <summary>이 계절이나 평소에 쓰는 글 중 최근에 쓰지 않은 것. 녹색 비가 오는 날에는 모두 그 이야기만 한다.</summary>
    private List<Line> GetFreshLines(string npcName)
    {
        string owner = this.Lines.Exists(line => line.Author == npcName) ? npcName : "any";
        return this.Lines
            .Where(line => line.Author == owner && !this.State.RecentLines.Contains(line.Key))
            .Where(line => Game1.isGreenRain ? line.Kind == GreenRain : line.Kind == Game1.Date.SeasonKey || line.Kind.StartsWith("daily"))
            .Where(line => !line.IsSunny || !IsWet())
            .Where(line => CanTakePhoto(line.PhotoTag))
            .ToList();
    }

    private void AddLine(Line line, string author, int day, int time, string? photo, Random random, HashSet<string> commenters)
    {
        var post = new NewsPost { NpcName = author, Text = InsertName(line.Text), Photo = photo ?? this.TakePhoto(line, author, time), Day = day, Time = time };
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
        this.Log.Save();
    }

    /// <summary>번역에서 글과 답글을 모은다. 글 뒤의 <c>| 사진</c>은 selfie, home, any 또는 물건 ID이고, 뒤에 장소와 시간대(day, evening, night)를 붙일 수 있다. 맑은 날에만 어울리는 글은 끝에 <c>| sunny</c>를 붙인다. <c>@</c>로 시작하는 장소는 하늘이나 먼 풍경이라 맑은 날에만 올린다.</summary>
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
                this.Lines.Add(new Line(entry.Key, key[1], key[2], text[0], text.Length > 1 && text[1] != "" ? text[1] : null, text[^1] == "sunny", new List<(string, string)>()));
        }
        foreach (var comment in comments)
            this.Lines.Find(line => line.Key == comment.PostKey)?.Comments.Add((comment.NpcName, comment.Text));
    }

    /// <summary>만난 주민 중 글을 쓸 수 있는 주민.</summary>
    private static List<NPC> GetWriters()
    {
        Farmer player = Game1.player;
        return player.friendshipData.Keys
            .Select(name => Game1.getCharacterFromName(name))
            .Where(npc => npc is not null and not Child
                && npc.CanReceiveGifts()
                && !player.friendshipData[npc.Name].IsDivorced()
                && (!npc.SpeaksDwarvish() || player.canUnderstandDwarves))
            .ToList();
    }

    private static bool IsBirthday(Line line, HashSet<string> names)
    {
        return line.Kind.StartsWith("birthday-")
            && line.Kind["birthday-".Length..] is var name
            && names.Contains(name)
            && Game1.getCharacterFromName(name) is var npc
            && npc.Birthday_Season == Game1.Date.SeasonKey
            && npc.Birthday_Day == Game1.Date.DayOfMonth;
    }

    /// <summary>글에 붙일 사진을 찍는다. 사진 표시가 없는 글도 생일이면 둘이 함께, 평소에는 가끔 찍는다.</summary>
    private string? TakePhoto(Line line, string npcName, int time)
    {
        if (line.PhotoTag is not null)
        {
            string[] tag = line.PhotoTag.Split(' ');
            string? location = tag.Length > 1 ? tag[1] : null;
            return tag[0].StartsWith('(')
                ? this.Phone.TakePhoto(npcName, "item", time, tag[0], location)
                : this.Phone.TakePhoto(npcName, tag[0], time, null, location);
        }

        if (line.Kind.StartsWith("birthday-"))
        {
            string friendName = line.Kind["birthday-".Length..];
            return IsNeighbor(npcName, friendName) ? this.Phone.TakePhoto(npcName, "selfie", time, friendName: friendName) : null;
        }
        bool isEveryday = line.Kind is GreenRain or "dating" or "wedding" or "baby" || line.Kind == Game1.Date.SeasonKey || line.Kind.StartsWith("daily");
        return isEveryday && Game1.random.Next(100) < ExtraPhotoChance ? this.Phone.TakePhoto(npcName, "any", time) : null;
    }

    /// <summary>같은 마을에 살아 함께 사진을 찍을 만한지. 숨어 사는 주민은 아니다.</summary>
    private static bool IsNeighbor(string npcName, string otherName)
    {
        string? region = Game1.getCharacterFromName(npcName)?.GetData()?.HomeRegion;
        return region is not (null or "Other") && Game1.getCharacterFromName(otherName)?.GetData()?.HomeRegion == region;
    }

    private static string InsertName(string text)
    {
        return text.Replace("@", Game1.player.Name);
    }

    /// <summary>하늘과 풍경은 맑은 날에만, 푸른 산은 봄과 여름에만 찍는다.</summary>
    private static bool CanTakePhoto(string? tag)
    {
        if (tag?.Contains('@') != true)
            return true;
        bool isGreen = tag.Contains("@hills") || tag.Contains("@mountains") || tag.Contains("@valley");
        return !IsWet() && (!isGreen || Game1.season is Season.Spring or Season.Summer);
    }

    private static bool IsWet()
    {
        return Game1.isRaining || Game1.isSnowing;
    }

    /// <summary>하늘 이야기는 정해진 시간대에, 나머지는 낮이나 저녁에 올린다.</summary>
    private static int PickTime(Random random, Line line)
    {
        return line.PhotoTag?.Split(' ')[^1] switch
        {
            "day" => PickTime(random, 9, 17),
            "evening" => PickTime(random, 18, 20),
            "night" => PickTime(random, 20, 24),
            _ => PickTime(random, 9, 22)
        };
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
