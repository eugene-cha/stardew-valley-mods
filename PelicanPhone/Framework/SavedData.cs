using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>플레이어의 <c>modData</c>에 글로 보관하는 값. 통째로 다시 쓰므로 자주 바뀌는 것과 큰 것은 나눠 둔다.</summary>
internal sealed class SavedData<T> where T : class, new()
{
    /// <summary>한글을 <c>\uXXXX</c>로 바꾸지 않고 그대로 써서 세이브를 작게 한다.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string Key;
    private readonly IMonitor Monitor;

    /// <summary>읽지 못한 글을 옮겨 둔 자리. 나중에 되살릴 수 있게 남긴다.</summary>
    private string BrokenKey => $"{this.Key}/Broken";

    /// <summary>읽지 못해서 새로 시작한 적이 있는지.</summary>
    public bool WasBroken => Game1.player.modData.ContainsKey(this.BrokenKey);

    /// <summary>마지막으로 읽은 글과 내용. 분할 화면에서는 플레이어마다 다르다.</summary>
    private readonly PerScreen<(string? Json, T Value)> Cache = new(() => (null, new T()));

    public SavedData(string key, IMonitor monitor)
    {
        this.Key = key;
        this.Monitor = monitor;
    }

    /// <summary>저장된 글이 바뀌었을 때만 다시 읽는다. 다른 세이브를 불러와도 여기서 갱신된다.</summary>
    public T Load()
    {
        Game1.player.modData.TryGetValue(this.Key, out string? json);
        if (json == this.Cache.Value.Json)
            return this.Cache.Value.Value;

        var value = new T();
        if (json is not null)
        {
            try
            {
                value = JsonSerializer.Deserialize<T>(json, JsonOptions) ?? value;
            }
            catch (JsonException ex)
            {
                Game1.player.modData[this.BrokenKey] = json;
                this.Monitor.Log($"Can't read {this.Key} for {Game1.player.Name}, so it was reset. The old text is kept in {this.BrokenKey}.\n{ex}", LogLevel.Error);
            }
        }
        this.Cache.Value = (json, value);
        return value;
    }

    /// <summary><see cref="Load"/>로 얻은 값을 고친 뒤 부른다.</summary>
    public void Save()
    {
        T value = this.Cache.Value.Value;
        string json = JsonSerializer.Serialize(value, JsonOptions);
        this.Cache.Value = (json, value);
        Game1.player.modData[this.Key] = json;
    }
}
