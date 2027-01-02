using System.Text.RegularExpressions;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Locations;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>플레이어가 오늘 한 일. 그림자가 밤에 말을 걸거나 편지를 쓸 때 꺼낸다.</summary>
/// <remarks>글의 키는 <c>종류.today-한 일.번호</c>이고, 많이 가까워진 뒤에만 할 말은 <c>종류.today-한 일-close.번호</c>이다. <c>{{name}}</c>에는 주민, <c>{{item}}</c>에는 선물한 물건이 들어간다. 다녀온 곳(<c>today-trail</c>)에는 <c>{{place}}</c>, <c>{{time}}</c>, <c>{{until}}</c>, <c>{{minutes}}</c>와 편지의 <c>{{log}}</c>가 들어간다.</remarks>
internal sealed class Diary
{
    /// <summary>배우자나 연인과 있었던 일을 꺼낼 확률과, 다른 일을 꺼낼 확률.</summary>
    private const int PartnerChance = 85;
    private const int OtherChance = 70;

    /// <summary>편지에 그날 한 일을 쓸 확률.</summary>
    private const int LetterChance = 50;

    /// <summary>오늘 다녀온 곳을 시각까지 읊을 확률, 그러려면 머물러야 하는 시간 (분), 편지에 적는 곳의 수.</summary>
    private const int TrailChance = 50;
    private const int MinStay = 20;
    private const int VisitsInLetter = 3;

    /// <summary>외도를 의식하게 하는 말을 하는 단계 (<see cref="Bond.Stage"/>).</summary>
    public const int CloseStage = 2;

    /// <summary>이만큼은 해야 이야기한다.</summary>
    private const int ManyVillagers = 6;
    private const int ManyFish = 5;
    private const int ManyMonsters = 15;

    private static readonly Regex Particle = new("{{name}}(이|은|을)(?![가-힣])");

    /// <param name="Kind">번역 키에 쓰는 이름.</param>
    /// <param name="NpcName">함께한 주민.</param>
    private sealed record Moment(string Kind, string? NpcName = null, string? ItemId = null, Visit? Visit = null);

    /// <summary>오늘 들른 곳과 시각. 시각은 게임처럼 1430으로 적는다.</summary>
    private sealed class Visit
    {
        public readonly string Place;
        public readonly int From = Game1.timeOfDay;
        public int Until = Game1.timeOfDay;
        public int Minutes => Utility.ConvertTimeToMinutes(this.Until) - Utility.ConvertTimeToMinutes(this.From);

        public Visit(string place)
        {
            this.Place = place;
        }
    }

    private sealed class DayState
    {
        /// <summary>아침까지의 기록. 지금과 비교해 오늘 한 일을 안다.</summary>
        public Dictionary<string, Dictionary<string, int>> GiftedItems = new();
        public uint Fish;
        public uint Monsters;
        public uint TrashCans;

        public readonly HashSet<string> Kissed = new();
        public readonly HashSet<string> Places = new();
        public readonly List<Visit> Visits = new();

        /// <summary>지금 있는 곳. 집과 농장, 광산에 있으면 <c>null</c>.</summary>
        public Visit? Here;

        /// <summary>오늘 이미 이야기한 일.</summary>
        public readonly HashSet<Moment> Mentioned = new();
    }

    private readonly Lines Lines;
    private readonly Bond Bond;
    private readonly Romance Romance;
    private readonly PerScreen<DayState> Screen = new(() => new());

    public Diary(Lines lines, Bond bond, Romance romance)
    {
        this.Romance = romance;
        this.Lines = lines;
        this.Bond = bond;
    }

    public void StartDay()
    {
        Farmer player = Game1.player;
        this.Screen.Value = new DayState
        {
            GiftedItems = player.giftedItems.ToDictionary(pair => pair.Key, pair => new Dictionary<string, int>(pair.Value)),
            Fish = player.stats.FishCaught,
            Monsters = player.stats.MonstersKilled,
            TrashCans = player.stats.Get("trashCansChecked")
        };
    }

    /// <summary>나중에 알 수 없는 일을 그때그때 적어 둔다. 1초에 세 번 호출한다.</summary>
    public void Update()
    {
        if (Game1.currentLocation is not { } location)
            return;

        DayState day = this.Screen.Value;
        FollowTrail(day, location);
        if (location.Name?.StartsWith("UndergroundMine") == true)
            day.Places.Add("mine");
        else if (location.Name == "BathHouse_Pool")
            day.Places.Add("bath");
        else if (location.Name == "Saloon")
            day.Places.Add("saloon");

        // 멀티플레이에서는 다른 장소의 주민이 어떤지 바로 전해지지 않으므로, 같은 장소에 있을 때 본다
        foreach (NPC npc in location.characters)
        {
            if (npc.hasBeenKissedToday.Value && IsPartner(npc.Name))
                day.Kissed.Add(npc.Name);
        }
    }

    /// <summary>어디에 언제 들어가서 언제 나왔는지 적는다.</summary>
    private static void FollowTrail(DayState day, GameLocation location)
    {
        // 집과 농장은 늘 있는 곳이고, 광산은 층마다 다른 장소이다
        string? place = location.GetRootLocation() is Farm || location is FarmHouse or MineShaft or VolcanoDungeon || Game1.eventUp ? null : location.DisplayName;
        if (place != day.Here?.Place)
        {
            day.Here = place is null ? null : new Visit(place);
            if (day.Here is not null)
                day.Visits.Add(day.Here);
        }
        if (day.Here is not null)
            day.Here.Until = Game1.timeOfDay;
    }

    /// <summary>플레이어의 배우자와 연인. 함께 사는 친구는 아니다.</summary>
    public static List<string> GetPartners()
    {
        return Game1.player.friendshipData.Keys.Where(IsPartner).ToList();
    }

    /// <summary>오늘 한 일에 대한 말을 가끔 고른다. 배우자나 연인과 있었던 일부터 이야기하고, 같은 일을 되풀이하지 않는다.</summary>
    /// <param name="type">말의 종류 (<c>talk</c>, <c>bubble</c>, <c>letter</c>).</param>
    /// <returns>키와 글. 할 말이 없으면 <c>null</c>.</returns>
    public (string Key, string Text)? Pick(string type)
    {
        HashSet<Moment> mentioned = this.Screen.Value.Mentioned;
        // 편지는 그날을 통틀어 쓰므로 밤에 나눈 이야기를 다시 꺼내도 된다
        List<Moment> moments = this.GetMoments().Where(moment => type == "letter" || !mentioned.Contains(moment)).ToList();
        if (moments.Count == 0)
            return null;

        List<Moment> trail = moments.Where(moment => moment.Visit is not null).ToList();
        bool isTrail = trail.Count > 0 && Game1.random.Next(100) < TrailChance;
        List<Moment> withPartner = moments.Where(moment => moment.Kind is "kiss" or "gift-partner" || moment.NpcName is not null && moment.Kind == this.Romance.GetEventToday(moment.NpcName)).ToList();
        if (!isTrail && Game1.random.Next(100) >= (type == "letter" ? LetterChance : withPartner.Count > 0 ? PartnerChance : OtherChance))
            return null;
        List<Moment> candidates = isTrail ? trail : withPartner.Count > 0 ? withPartner : moments;
        Moment picked = candidates[Game1.random.Next(candidates.Count)];

        string key = $"{type}.today-{picked.Kind}";
        string[] prefixes = this.Bond.Stage >= CloseStage ? new[] { $"{key}.", $"{key}-close." } : new[] { $"{key}." };
        if (this.Lines.PickFrom(prefixes, text => picked.ItemId is not null || !text.Contains("{{item}}")) is not { } line)
            return null;

        if (type != "letter")
            mentioned.Add(picked);
        string text = line.Text;
        if (picked.NpcName is not null)
            text = InsertName(text, Game1.getCharacterFromName(picked.NpcName)?.displayName ?? picked.NpcName);
        if (picked.ItemId is not null)
            text = text.Replace("{{item}}", ItemRegistry.GetDataOrErrorItem(picked.ItemId).DisplayName);
        if (picked.Visit is { } visit)
            text = text.Replace("{{place}}", visit.Place).Replace("{{time}}", Game1.getTimeOfDayString(visit.From)).Replace("{{until}}", Game1.getTimeOfDayString(visit.Until))
                .Replace("{{minutes}}", visit.Minutes.ToString()).Replace("{{log}}", this.GetLog());
        return (line.Key, text);
    }

    private IEnumerable<Moment> GetMoments()
    {
        Farmer player = Game1.player;
        DayState day = this.Screen.Value;
        int talked = 0;
        foreach (string name in player.friendshipData.Keys)
        {
            Friendship friendship = player.friendshipData[name];
            if (friendship.TalkedToToday)
                talked++;

            bool hasGift = friendship.GiftsToday > 0;
            if (IsPartner(name))
            {
                if (this.Romance.GetEventToday(name) is { } happened)
                    yield return new Moment(happened, name);
                bool isKissed = day.Kissed.Contains(name);
                if (isKissed)
                    yield return new Moment("kiss", name);
                if (hasGift)
                    yield return new Moment("gift-partner", name, this.FindGift(name));
                if (!isKissed && !hasGift)
                    yield return new Moment(friendship.TalkedToToday ? "talk-partner" : "ignored", name);
                yield return new Moment("partner", name);
            }
            // 아이들 이야기는 꺼내지 않는다
            else if (hasGift && Game1.getCharacterFromName(name) is { } npc and not Child && npc.Age != NPC.child)
                yield return new Moment("gift", name, this.FindGift(name));
        }

        // 지금 있는 곳에 아까 머문 일은 이야기하지 않는다
        foreach (Visit visit in this.GetStays().Where(visit => visit.Place != day.Here?.Place))
            yield return new Moment("trail", Visit: visit);
        if (talked >= ManyVillagers)
            yield return new Moment("crowd");
        foreach (string place in day.Places)
            yield return new Moment(place);
        if (player.stats.FishCaught - day.Fish >= ManyFish)
            yield return new Moment("fish");
        if (player.stats.MonstersKilled - day.Monsters >= ManyMonsters)
            yield return new Moment("monsters");
        if (player.stats.Get("trashCansChecked") > day.TrashCans)
            yield return new Moment("trash");
    }

    /// <summary>지나치지 않고 머문 곳들.</summary>
    private IEnumerable<Visit> GetStays()
    {
        return this.Screen.Value.Visits.Where(visit => visit.Minutes >= MinStay);
    }

    /// <summary>편지에 적는 하루. 오래 머문 곳을 골라 들른 차례대로 한 줄씩 쓴다.</summary>
    private string GetLog()
    {
        IEnumerable<string> lines = this.GetStays().OrderByDescending(visit => visit.Minutes).Take(VisitsInLetter).OrderBy(visit => visit.From)
            .Select(visit => $"{Game1.getTimeOfDayString(visit.From)}, {visit.Place}");
        return string.Join("^", lines);
    }

    /// <summary>오늘 그 주민에게 준 물건.</summary>
    private string? FindGift(string npcName)
    {
        if (!Game1.player.giftedItems.TryGetValue(npcName, out var items))
            return null;
        Dictionary<string, int>? before = this.Screen.Value.GiftedItems.GetValueOrDefault(npcName);
        return items.Keys.FirstOrDefault(id => items[id] > (before?.GetValueOrDefault(id) ?? 0));
    }

    /// <summary>주민의 이름을 넣는다. 글에는 "이", "은", "을"로 쓰고, 받침이 없는 이름이면 "가", "는", "를"로 바꾼다.</summary>
    public static string InsertName(string text, string name)
    {
        bool hasFinal = name[^1] is >= '가' and <= '힣' && (name[^1] - '가') % 28 > 0;
        if (!hasFinal)
            text = Particle.Replace(text, match => "{{name}}" + match.Groups[1].Value switch { "이" => "가", "은" => "는", _ => "를" });
        return text.Replace("{{name}}", name);
    }

    /// <summary>배우자이거나 연인인지. 함께 사는 친구는 아니다.</summary>
    public static bool IsPartner(string npcName)
    {
        return Game1.player.friendshipData.TryGetValue(npcName, out Friendship friendship)
            && !friendship.IsRoommate()
            && (friendship.IsDating() || friendship.IsEngaged() || friendship.IsMarried());
    }
}
