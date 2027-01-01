using System.Text.Json;
using System.Text.Json.Serialization;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhoneRecap.Framework;

/// <summary>끝난 계절의 기록.</summary>
public sealed class PastRecaps
{
    /// <summary>오래된 계절이 앞에 온다.</summary>
    public List<Recap> Seasons { get; set; } = new();

    /// <summary>아직 앱에서 보지 않은 계절의 수.</summary>
    public int NewCount { get; set; }
}

/// <summary>지금 계절과 처음부터의 기록. 날마다 바뀐다.</summary>
public sealed class CurrentRecaps
{
    public Recap Season { get; set; } = new();
    public Recap All { get; set; } = new();
}

/// <summary>결산을 플레이어의 <c>modData</c>에 보관한다.</summary>
/// <remarks>게임이 <c>modData</c>를 모든 플레이어에게 전하므로, 접속하지 않은 친구의 기록도 읽을 수 있다. 바뀔 때마다 전해지니 자주 바뀌는 것만 나눠 둔다.</remarks>
internal sealed class RecapLog
{
    private static readonly JsonSerializerOptions JsonOptions = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

    private readonly string StartKey;
    private readonly string CurrentKey;
    private readonly string PastKey;
    private readonly IMonitor Monitor;

    public RecapLog(string modId, IMonitor monitor)
    {
        this.StartKey = $"{modId}/Start";
        this.CurrentKey = $"{modId}/Current";
        this.PastKey = $"{modId}/Past";
        this.Monitor = monitor;
    }

    /// <summary>지금까지의 기록을 다시 세고, 계절이 바뀌었으면 지난 계절을 마무리한다.</summary>
    /// <returns>방금 마무리한 계절. 없으면 <c>null</c>.</returns>
    /// <remarks>1일 아침에 마무리해야 28일 밤에 출하한 돈까지 들어간다.</remarks>
    public Recap? Update()
    {
        Totals now = Totals.Read();
        bool isOwnMoney = Game1.player.useSeparateWallets;
        Totals? start = this.Read<Totals>(Game1.player, this.StartKey);
        Recap? finished = null;
        int season = Recap.GetSeason(now.Day);

        if (start is not null && Recap.GetSeason(start.Day) < season)
        {
            finished = Recap.Between(start, now, isOwnMoney);
            PastRecaps past = this.GetPast(Game1.player);
            past.Seasons.Add(finished);
            past.NewCount++;
            this.Write(this.PastKey, past);

            // 접속하지 않은 동안에는 기록이 늘지 않으므로, 친구가 며칠 늦게 들어와도 1일부터의 기록이다
            start = now;
            start.Day = Recap.GetFirstDay(season);
            this.Write(this.StartKey, start);
        }
        else if (start is null)
        {
            start = now;
            this.Write(this.StartKey, start);
        }

        this.Write(this.CurrentKey, new CurrentRecaps { Season = Recap.Between(start, now, isOwnMoney), All = Recap.Between(new Totals(), now, isOwnMoney) });
        return finished;
    }

    public int CountNew()
    {
        return this.GetPast(Game1.player).NewCount;
    }

    public void MarkSeen()
    {
        PastRecaps past = this.GetPast(Game1.player);
        if (past.NewCount == 0)
            return;

        past.NewCount = 0;
        this.Write(this.PastKey, past);
    }

    /// <summary>끝난 계절을 최근 것부터.</summary>
    public List<Recap> GetPastSeasons()
    {
        return this.GetPast(Game1.player).Seasons.AsEnumerable().Reverse().ToList();
    }

    /// <summary>이 플레이어의 한 계절. 이 모드가 없거나 그 계절의 기록이 없으면 <c>null</c>.</summary>
    /// <param name="season">지난 계절 수. <c>null</c>이면 처음부터 지금까지.</param>
    public Recap? Get(Farmer farmer, int? season)
    {
        CurrentRecaps? current = this.Read<CurrentRecaps>(farmer, this.CurrentKey);
        if (season is null)
            return current?.All;
        return current?.Season.Season == season ? current.Season : this.GetPast(farmer).Seasons.Find(recap => recap.Season == season);
    }

    private PastRecaps GetPast(Farmer farmer)
    {
        return this.Read<PastRecaps>(farmer, this.PastKey) ?? new PastRecaps();
    }

    private T? Read<T>(Farmer farmer, string key) where T : class
    {
        if (!farmer.modData.TryGetValue(key, out string? json))
            return null;

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            this.Monitor.LogOnce($"Can't read {key} for {farmer.Name}.\n{ex}", LogLevel.Error);
            return null;
        }
    }

    private void Write<T>(string key, T value)
    {
        Game1.player.modData[key] = JsonSerializer.Serialize(value, JsonOptions);
    }
}
