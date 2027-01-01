using System.Globalization;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhoneRecap.Framework;

/// <summary>결산 앱의 화면을 채운다.</summary>
internal sealed class RecapPages
{
    private const int MaxPhotos = 3;

    private readonly ITranslationHelper Translation;
    private readonly IPelicanPhoneApi Phone;
    private readonly RecapLog Log;

    public RecapPages(ITranslationHelper translation, IPelicanPhoneApi phone, RecapLog log)
    {
        this.Translation = translation;
        this.Phone = phone;
        this.Log = log;
    }

    /// <summary>이번 계절, 지난 계절들, 처음부터의 기록.</summary>
    public void BuildApp(IPhoneScreen screen)
    {
        this.Log.Update();
        this.Log.MarkSeen();

        screen.AddHeader(this.Translation.Get("recap.this-season"));
        this.AddSeason(screen, Recap.GetSeason(Game1.Date.TotalDays));

        screen.AddHeader(this.Translation.Get("recap.past"));
        List<Recap> past = this.Log.GetPastSeasons();
        foreach (Recap recap in past)
            this.AddSeason(screen, recap.Season);
        if (past.Count == 0)
            screen.AddRow(this.Translation.Get("recap.no-past"));

        screen.AddHeader(this.Translation.Get("recap.all"));
        this.AddSeason(screen, null);
    }

    public string FormatSeason(int season)
    {
        return this.Translation.Get("season", new { year = season / 4 + 1, season = this.Translation.Get($"season.{season % 4}").ToString() });
    }

    /// <summary>눌러서 여는 계절 한 줄.</summary>
    private void AddSeason(IPhoneScreen screen, int? season)
    {
        Recap mine = this.Log.Get(Game1.player, season)!;
        screen.AddRow(this.FormatTitle(season), this.GetPeriod(mine, season), this.FormatMoney(this.GetFarmRecap(mine, season).Money),
            onClick: () => screen.Open(this.Translation.Get("app.recap"), page => this.BuildRecap(page, mine, season)));
    }

    private void BuildRecap(IPhoneScreen screen, Recap mine, int? season)
    {
        Recap farm = this.GetFarmRecap(mine, season);
        screen.AddHeader(this.FormatTitle(season), this.GetPeriod(mine, season));
        screen.AddRow(this.Translation.Get(farm.IsOwnMoney ? "recap.my-money" : "recap.farm-money"), detail: this.FormatMoney(farm.Money), isHighlighted: true);
        if (this.CompareToLastSeason(farm, season) is { } comparison)
            screen.AddRow(comparison, isSmall: true);

        this.AddItems(screen, farm.IsOwnMoney ? "recap.my-shipped" : "recap.farm-shipped", farm.Shipped);
        this.AddFriends(screen, mine, season);
        this.AddItems(screen, "recap.fish", mine.Fish);

        string[] names = Totals.CountNames.Where(mine.Counts.ContainsKey).ToArray();
        if (names.Length > 0)
            screen.AddHeader(this.Translation.Get("recap.counts"));
        foreach (string name in names)
            screen.AddRow(this.Translation.Get($"count.{name}"), detail: FormatNumber(mine.Counts[name]));

        if (season is not null)
            this.AddPhotos(screen, season.Value);
        this.AddPlayers(screen, mine, season);
    }

    /// <summary>같은 계절의 기록이 있는 다른 플레이어.</summary>
    private void AddPlayers(IPhoneScreen screen, Recap mine, int? season)
    {
        List<Farmer> others = Game1.getAllFarmers().Where(farmer => farmer.UniqueMultiplayerID != Game1.player.UniqueMultiplayerID && this.Log.Get(farmer, season) is not null).ToList();
        if (others.Count > 0)
            screen.AddHeader(this.Translation.Get("recap.players"));
        if (others.Count > 1)
            screen.AddRow(this.Translation.Get("recap.ranking"), this.Translation.Get("recap.ranking-hint", new { count = others.Count + 1 }), isHighlighted: true, onClick: () => screen.Open(this.Translation.Get("app.recap"), page => this.BuildRanking(page, others.Prepend(Game1.player), season)));
        foreach (Farmer other in others)
            screen.AddRow(other.Name, this.Translation.Get("recap.compare"), onClick: () => screen.Open(this.Translation.Get("app.recap"), page => this.BuildComparison(page, mine, other, season)));
    }

    /// <summary>셋 이상이 함께할 때, 한 일마다 누가 가장 많이 했는지. 누르면 모두의 순위가 나온다.</summary>
    private void BuildRanking(IPhoneScreen screen, IEnumerable<Farmer> farmers, int? season)
    {
        List<(Farmer Farmer, Recap Recap)> players = farmers.Select(farmer => (farmer, this.Log.Get(farmer, season)!)).ToList();
        screen.AddHeader(this.FormatTitle(season));
        if (players.All(player => player.Recap.IsOwnMoney))
            this.AddRanking(screen, "recap.money", players.Select(player => (player.Farmer, player.Recap.Money)));
        foreach (string name in Totals.CountNames.Where(name => players.Any(player => player.Recap.Counts.ContainsKey(name))))
            this.AddRanking(screen, $"count.{name}", players.Select(player => (player.Farmer, (long)player.Recap.Counts.GetValueOrDefault(name))));
        if (this.IsGoing(season))
            screen.AddRow(this.Translation.Get("recap.as-of-morning"), isSmall: true);
    }

    private void AddRanking(IPhoneScreen screen, string titleKey, IEnumerable<(Farmer Farmer, long Count)> counts)
    {
        // 같은 수이면 같은 등수다
        List<(Farmer Farmer, long Count)> sorted = counts.OrderByDescending(entry => entry.Count).ToList();
        int GetRank(long count) => sorted.Count(entry => entry.Count > count) + 1;
        bool IsMe(Farmer farmer) => farmer.UniqueMultiplayerID == Game1.player.UniqueMultiplayerID;

        int myRank = GetRank(sorted.Find(entry => IsMe(entry.Farmer)).Count);
        bool isShared = GetRank(sorted[1].Count) == 1;
        screen.AddRow(
            this.Translation.Get(titleKey),
            this.Translation.Get("recap.my-rank", new { rank = myRank }),
            $"{(isShared ? this.Translation.Get("recap.shared-first").ToString() : sorted[0].Farmer.Name)} {FormatNumber(sorted[0].Count)}",
            isHighlighted: myRank == 1,
            onClick: () => screen.Open(this.Translation.Get("app.recap"), page =>
            {
                page.AddHeader(this.Translation.Get(titleKey));
                foreach ((Farmer farmer, long count) in sorted)
                    page.AddRow(this.Translation.Get("recap.rank", new { rank = GetRank(count), name = farmer.Name }), detail: FormatNumber(count), isHighlighted: IsMe(farmer));
            }));
    }

    /// <summary>나와 다른 플레이어의 기록을 나란히 놓는다.</summary>
    private void BuildComparison(IPhoneScreen screen, Recap mine, Farmer other, int? season)
    {
        Recap theirs = this.Log.Get(other, season)!;
        screen.AddHeader(this.FormatTitle(season), detail: $"{Game1.player.Name} : {other.Name}");

        // 지갑을 함께 쓰면 번 돈은 누구의 것인지 알 수 없다
        if (mine.IsOwnMoney && theirs.IsOwnMoney)
            screen.AddRow(this.Translation.Get("recap.my-money"), detail: $"{FormatNumber(mine.Money)} : {FormatNumber(theirs.Money)}");
        foreach (string name in Totals.CountNames.Where(name => mine.Counts.ContainsKey(name) || theirs.Counts.ContainsKey(name)))
            screen.AddRow(this.Translation.Get($"count.{name}"), detail: $"{FormatNumber(mine.Counts.GetValueOrDefault(name))} : {FormatNumber(theirs.Counts.GetValueOrDefault(name))}");
        if (this.IsGoing(season))
            screen.AddRow(this.Translation.Get("recap.as-of-morning"), isSmall: true);
        if (season is not null && mine.FirstDay != theirs.FirstDay)
            screen.AddRow(this.Translation.Get("recap.their-start", new { name = other.Name, first = theirs.FirstDay % 28 + 1 }), isSmall: true);

        this.AddFriends(screen, theirs, season, other);
        this.AddItems(screen, "recap.their-fish", theirs.Fish, other);
    }

    private void AddItems(IPhoneScreen screen, string titleKey, List<RankedItem> items, Farmer? owner = null)
    {
        if (items.Count > 0)
            screen.AddHeader(this.Translation.Get(titleKey, new { name = owner?.Name }));
        foreach (RankedItem item in items)
            screen.AddItem(item.Id, $"x{FormatNumber(item.Count)}");
    }

    private void AddFriends(IPhoneScreen screen, Recap recap, int? season, Farmer? owner = null)
    {
        // 모드를 빼서 사라진 주민은 건너뛴다
        List<(NPC Npc, int Points)> friends = recap.Friends.Where(friend => Game1.getCharacterFromName(friend.Id) is not null).Select(friend => (Game1.getCharacterFromName(friend.Id), friend.Count)).ToList();
        if (friends.Count > 0)
            screen.AddHeader(this.Translation.Get(owner is null ? "recap.friends" : "recap.their-friends", new { name = owner?.Name }));
        foreach ((NPC npc, int points) in friends)
        {
            string hearts = season is null ? (points / NPC.friendshipPointsPerHeartLevel).ToString() : ((double)points / NPC.friendshipPointsPerHeartLevel).ToString("+0.0", CultureInfo.InvariantCulture);
            screen.AddRow(npc.displayName, detail: this.Translation.Get("recap.hearts", new { hearts }), npcName: npc.Name);
        }
    }

    /// <summary>사진첩에 있는 그 계절의 사진을 처음과 끝이 들어가게 고른다.</summary>
    private void AddPhotos(IPhoneScreen screen, int season)
    {
        string[] photos = this.Phone.GetAlbumPhotos(Recap.GetFirstDay(season), Recap.GetLastDay(season));
        if (photos.Length == 0)
            return;

        screen.AddHeader(this.Translation.Get("recap.photos"), detail: this.Translation.Get("recap.photo-count", new { count = photos.Length }));
        int shown = Math.Min(photos.Length, MaxPhotos);
        for (int i = 0; i < shown; i++)
            screen.AddPhoto(photos[shown == 1 ? 0 : i * (photos.Length - 1) / (shown - 1)]);
    }

    /// <summary>번 돈과 출하한 물건을 읽을 기록. 지갑을 함께 쓰면 늘 접속해 있는 방장의 것이 정확하다.</summary>
    private Recap GetFarmRecap(Recap mine, int? season)
    {
        return mine.IsOwnMoney ? mine : this.Log.Get(Game1.MasterPlayer, season) ?? mine;
    }

    /// <summary>지난 계절보다 얼마나 더 벌었는지. 둘 중 하나라도 다 기록하지 못했으면 비교하지 않는다.</summary>
    private string? CompareToLastSeason(Recap farm, int? season)
    {
        if (season is null || season == Recap.GetSeason(Game1.Date.TotalDays) || this.Log.Get(Game1.player, season - 1) is not { } mine)
            return null;

        Recap last = this.GetFarmRecap(mine, season - 1);
        if (!farm.IsWhole() || !last.IsWhole() || farm.IsOwnMoney != last.IsOwnMoney || farm.Money == last.Money)
            return null;
        return this.Translation.Get(farm.Money > last.Money ? "recap.more" : "recap.less", new { money = FormatNumber(Math.Abs(farm.Money - last.Money)) });
    }

    /// <summary>아직 늘고 있는 기록인지.</summary>
    private bool IsGoing(int? season)
    {
        return season is null || season == Recap.GetSeason(Game1.Date.TotalDays);
    }

    private string FormatTitle(int? season)
    {
        return season is null ? this.Translation.Get("recap.all-title").ToString() : this.FormatSeason(season.Value);
    }

    /// <summary>기록한 기간. 다 끝난 계절을 1일부터 기록했으면 쓸 것이 없다.</summary>
    private string? GetPeriod(Recap recap, int? season)
    {
        if (season is null)
            return null;

        int first = recap.FirstDay % 28 + 1;
        if (season == Recap.GetSeason(Game1.Date.TotalDays))
            return this.Translation.Get("recap.until-today", new { first });
        return recap.IsWhole() ? null : this.Translation.Get("recap.from", new { first }).ToString();
    }

    private string FormatMoney(long money)
    {
        return this.Translation.Get("money", new { money = FormatNumber(money) });
    }

    private static string FormatNumber(long number)
    {
        return number.ToString("N0", CultureInfo.InvariantCulture);
    }
}
