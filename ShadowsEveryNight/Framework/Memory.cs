using System.Text.Json;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>그림자가 플레이어에 대해 기억하는 것. 플레이어마다 따로이고 세이브에 함께 저장된다.</summary>
internal sealed class MemoryState
{
    /// <summary>최근에 한 말. 같은 말을 되풀이하지 않게 한다.</summary>
    public List<string> RecentLines { get; set; } = new();

    /// <summary>보낸 편지의 이름과 글. 나중에 다시 읽을 수 있게 남긴다.</summary>
    public Dictionary<string, string> Letters { get; set; } = new();

    /// <summary>마지막 편지가 도착한 날.</summary>
    public int LastLetterDay { get; set; } = -10;

    /// <summary>마지막으로 이야기한 날.</summary>
    public int LastTalkDay { get; set; } = -10;

    /// <summary>이야기를 나눈 밤의 수. 그림자가 세고 있다.</summary>
    public int NightsMet { get; set; }

    /// <summary>밤에 마지막으로 밖에 있던 날.</summary>
    public int LastOutsideDay { get; set; } = -10;

    /// <summary>그날 밤 마지막으로 있던 바깥의 이름.</summary>
    public string? LastPlace { get; set; }

    /// <summary>답을 고르며 쌓인 가까움. 단계는 <see cref="Bond.Stage"/>가 정한다.</summary>
    public int Closeness { get; set; }

    /// <summary>마지막으로 답을 고른 날, 밀어낸 날, 함께 밤을 보낸 날.</summary>
    public int LastAskDay { get; set; } = -10;
    public int LastRefusedDay { get; set; } = -10;
    public int LastNightDay { get; set; } = -10;

    /// <summary>그림자에게 마지막으로 선물한 날. 가까움은 하루 한 번만 오른다.</summary>
    public int LastGiftDay { get; set; } = -10;

    /// <summary>배우자나 연인이 수상한 사람 이야기를 마지막으로 한 날.</summary>
    public int LastWitnessDay { get; set; } = -10;

    /// <summary>배우자와 연인마다의 의심과 상처 (<see cref="Romance"/>).</summary>
    public Dictionary<string, PartnerState> Partners { get; set; } = new();
}

/// <summary><see cref="MemoryState"/>를 플레이어의 <c>modData</c>에 읽고 쓴다.</summary>
internal sealed class Memory
{
    private readonly string Key;
    private readonly IMonitor Monitor;
    private readonly PerScreen<(string? Json, MemoryState State)> Cache = new(() => (null, new MemoryState()));

    public Memory(string key, IMonitor monitor)
    {
        this.Key = key;
        this.Monitor = monitor;
    }

    public MemoryState Get()
    {
        Game1.player.modData.TryGetValue(this.Key, out string? json);
        if (json == this.Cache.Value.Json)
            return this.Cache.Value.State;

        MemoryState state = new();
        if (json is not null)
        {
            try
            {
                state = JsonSerializer.Deserialize<MemoryState>(json) ?? new();
            }
            catch (JsonException ex)
            {
                this.Monitor.Log($"Can't read {this.Key} for {Game1.player.Name}, so it was reset.\n{ex}", LogLevel.Error);
            }
        }
        this.Cache.Value = (json, state);
        return state;
    }

    public void Save()
    {
        MemoryState state = this.Cache.Value.State;
        string json = JsonSerializer.Serialize(state);
        Game1.player.modData[this.Key] = json;
        this.Cache.Value = (json, state);
    }
}
