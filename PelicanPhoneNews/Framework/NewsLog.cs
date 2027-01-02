using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.PelicanPhoneNews.Framework;

/// <summary>마을 소식을 플레이어의 <c>modData</c>에 보관한다.</summary>
internal sealed class NewsLog
{
    /// <summary>소식이 휴대폰 모드에 들어 있던 0.12.0까지의 저장 위치.</summary>
    private const string OldKey = "EugeneCha.PelicanPhone/State";

    private static readonly JsonSerializerOptions JsonOptions = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

    private readonly string Key;
    private readonly IMonitor Monitor;

    /// <summary>마지막으로 읽은 글과 내용. 분할 화면에서는 플레이어마다 다르다.</summary>
    private readonly PerScreen<(string? Json, NewsState State)> Cache = new(() => (null, new NewsState()));

    /// <summary>친구마다 마지막으로 읽은 글과 내용.</summary>
    private readonly PerScreen<Dictionary<long, (string Json, NewsState State)>> Friends = new(() => new());

    public NewsLog(string modId, IMonitor monitor)
    {
        this.Key = $"{modId}/State";
        this.Monitor = monitor;
    }

    /// <summary>고친 뒤에는 <see cref="Save"/>를 부른다.</summary>
    /// <remarks>저장된 글이 바뀌었을 때만 다시 읽는다. 다른 세이브를 불러와도 여기서 갱신된다.</remarks>
    public NewsState State
    {
        get
        {
            Game1.player.modData.TryGetValue(this.Key, out string? json);
            if (json == this.Cache.Value.Json)
                return this.Cache.Value.State;

            NewsState state = json is null ? new NewsState() : this.Read(json, Game1.player);
            this.Cache.Value = (json, state);
            return state;
        }
    }

    public void Save()
    {
        NewsState state = this.Cache.Value.State;
        string json = JsonSerializer.Serialize(state, JsonOptions);
        this.Cache.Value = (json, state);
        Game1.player.modData[this.Key] = json;
    }

    /// <summary>다른 플레이어의 소식. 게임이 <c>modData</c>를 서로 전해 주어서, 접속하지 않은 친구의 것도 있다.</summary>
    public List<(Writer Friend, NewsState State)> GetFriends()
    {
        var friends = new List<(Writer, NewsState)>();
        foreach (Farmer farmer in Game1.getAllFarmers())
        {
            long id = farmer.UniqueMultiplayerID;
            if (id == Game1.player.UniqueMultiplayerID || !farmer.modData.TryGetValue(this.Key, out string? json))
                continue;
            if (!this.Friends.Value.TryGetValue(id, out (string Json, NewsState State) cached) || cached.Json != json)
                this.Friends.Value[id] = cached = (json, this.Read(json, farmer));
            friends.Add((new Writer(id, farmer.Name), cached.State));
        }
        return friends;
    }

    private NewsState Read(string json, Farmer farmer)
    {
        var state = new NewsState();
        this.TryRead("the village news", farmer, () => state = JsonSerializer.Deserialize<NewsState>(json, JsonOptions) ?? state);
        return state;
    }

    /// <summary>휴대폰 모드에 남아 있는 옛 소식을 가져온다. 가져온 뒤에는 그쪽에서 지운다.</summary>
    public void MoveOldNews()
    {
        if (Game1.player.modData.ContainsKey(this.Key) || !Game1.player.modData.TryGetValue(OldKey, out string? json))
            return;

        this.TryRead("the old village news", Game1.player, () =>
        {
            JsonObject phone = JsonNode.Parse(json)!.AsObject();
            if (phone["News"] is not JsonObject news)
                return;

            // 사진은 이제 글로 보관한다
            foreach (JsonNode? post in news["Posts"]?.AsArray() ?? new JsonArray())
            {
                if (post!["Photo"] is { } photo)
                    post["Photo"] = photo.ToJsonString();
            }
            phone.Remove("News");
            Game1.player.modData[this.Key] = news.ToJsonString();
            Game1.player.modData[OldKey] = phone.ToJsonString();
        });
    }

    private void TryRead(string what, Farmer farmer, Action read)
    {
        try
        {
            read();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            this.Monitor.Log($"Can't read {what} for {farmer.Name}.\n{ex}", LogLevel.Error);
        }
    }
}
