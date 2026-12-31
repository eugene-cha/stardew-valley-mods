using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>대화방의 말풍선 하나.</summary>
public sealed class ChatMessage
{
    /// <summary>게임을 시작한 뒤 지난 날 수.</summary>
    public int Day { get; set; }

    public int Time { get; set; }

    /// <summary>플레이어가 보낸 선물인지.</summary>
    public bool FromMe { get; set; }

    public string Text { get; set; } = "";

    /// <summary>보낸 선물이나 의뢰의 보상.</summary>
    public string? ItemId { get; set; }

    public Photo? Photo { get; set; }

    /// <summary>답을 기다리는 연락의 종류 (<c>hello</c>, <c>rain</c> 등). 답하면 비운다.</summary>
    public string? Topic { get; set; }

    public bool Unread { get; set; }
}

/// <summary>플레이어 한 명의 저장 데이터.</summary>
public sealed class PhoneState
{
    /// <summary>주민 이름과 대화. 오래된 말풍선이 앞에 온다.</summary>
    public Dictionary<string, List<ChatMessage>> Chats { get; set; } = new();

    /// <summary>대화방에서는 지워졌지만 사진첩에 남기는, 주민이 보낸 사진.</summary>
    public List<ChatMessage> OldPhotos { get; set; } = new();

    /// <summary>카메라로 찍은 사진. 오래된 것이 앞에 온다.</summary>
    public List<ChatMessage> MyPhotos { get; set; } = new();

    /// <summary>배경화면으로 고른 사진.</summary>
    public Photo? Wallpaper { get; set; }

    /// <summary>설정 앱에서 고른 플레이어의 생일 (예: <c>spring 14</c>). 없음을 골랐으면 빈 글, 고른 적이 없으면 <c>null</c>.</summary>
    public string? Birthday { get; set; }

    /// <summary>주민이 먼저 연락한 마지막 날. 하루에 두 번 오지 않게 한다.</summary>
    public int LastGreetingDay { get; set; }

    /// <summary>답이나 사진으로 호감도가 오른 마지막 날.</summary>
    public int LastBonusDay { get; set; }

    /// <summary>예전 버전에 저장된 다른 값. 마을 소식 모드가 여기서 옛 글을 가져간다.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Others { get; set; }
}

/// <summary>주고받은 메시지와 사진을 플레이어의 <c>modData</c>에 보관한다.</summary>
internal sealed class ChatLog
{
    /// <summary>주민마다 남겨둘 말풍선 수. 넘으면 오래된 것부터 지우고, 주민이 보낸 사진은 사진첩에 남긴다.</summary>
    public const int MaxMessages = 40;

    /// <summary>한글을 <c>\uXXXX</c>로 바꾸지 않고 그대로 써서 세이브를 작게 한다.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string Key;
    private readonly IMonitor Monitor;

    /// <summary>마지막으로 읽은 글과 내용. 분할 화면에서는 플레이어마다 다르다.</summary>
    private readonly PerScreen<(string? Json, PhoneState State)> Cache = new(() => (null, new PhoneState()));

    public ChatLog(string modId, IMonitor monitor)
    {
        this.Key = $"{modId}/State";
        this.Monitor = monitor;
    }

    /// <summary>이 세이브에서 생일을 고르지 않았을 때 쓸 생일.</summary>
    public string DefaultBirthday { get; set; } = "";

    /// <summary>생일을 새로 고르면 발생한다.</summary>
    public event Action? BirthdayChanged;

    /// <summary>플레이어의 생일 (예: <c>spring 14</c>). 없으면 빈 글.</summary>
    public string Birthday
    {
        get => this.Load().Birthday ?? this.DefaultBirthday;
        set
        {
            this.Load().Birthday = value;
            this.Save();
            this.BirthdayChanged?.Invoke();
        }
    }

    public Photo? Wallpaper
    {
        get => this.Load().Wallpaper;
        set
        {
            this.Load().Wallpaper = value;
            this.Save();
        }
    }

    public int LastGreetingDay
    {
        get => this.Load().LastGreetingDay;
        set
        {
            this.Load().LastGreetingDay = value;
            this.Save();
        }
    }

    public int LastBonusDay
    {
        get => this.Load().LastBonusDay;
        set
        {
            this.Load().LastBonusDay = value;
            this.Save();
        }
    }

    public void AddGift(string npcName, Item item)
    {
        this.Add(npcName, new ChatMessage { FromMe = true, Text = item.DisplayName, ItemId = item.QualifiedItemId });
    }

    /// <param name="topic">플레이어가 답할 수 있는 연락이면 그 종류.</param>
    public void AddMessage(string npcName, string text, Photo? photo, string? topic = null)
    {
        if (topic is not null)
            this.ClearTopic(npcName);
        this.Add(npcName, new ChatMessage { Text = text, Photo = photo, Topic = topic, Unread = true });
    }

    /// <summary>플레이어가 보낸 글이나 사진.</summary>
    public void AddMine(string npcName, string text, Photo? photo)
    {
        this.Add(npcName, new ChatMessage { FromMe = true, Text = text, Photo = photo });
    }

    /// <summary>아직 답하지 않은 연락.</summary>
    public ChatMessage? GetTopicMessage(string npcName)
    {
        return this.GetChat(npcName).LastOrDefault(message => message.Topic is not null);
    }

    public void ClearTopic(string npcName)
    {
        foreach (ChatMessage message in this.GetChat(npcName))
            message.Topic = null;
        this.Save();
    }

    /// <param name="place">찍은 장소.</param>
    public ChatMessage AddMyPhoto(string place, Photo photo)
    {
        List<ChatMessage> photos = this.Load().MyPhotos;
        var entry = new ChatMessage { Day = Game1.Date.TotalDays, Time = Game1.timeOfDay, FromMe = true, Text = place, Photo = photo };
        photos.Add(entry);
        this.Save();
        return entry;
    }

    public void RemoveMyPhoto(ChatMessage entry)
    {
        this.Load().MyPhotos.Remove(entry);
        this.Save();
    }

    /// <summary>사진첩, 대화방, 배경화면에서 쓰는 카메라 사진 파일.</summary>
    public HashSet<string> GetPhotoFiles()
    {
        PhoneState state = this.Load();
        return state.Chats.Values.SelectMany(chat => chat)
            .Concat(state.MyPhotos)
            .Select(message => message.Photo)
            .Append(state.Wallpaper)
            .Select(photo => photo?.File)
            .OfType<string>()
            .ToHashSet();
    }

    /// <summary>한 주민과의 대화. 없으면 빈 목록.</summary>
    public IReadOnlyList<ChatMessage> GetChat(string npcName)
    {
        return this.Load().Chats.TryGetValue(npcName, out List<ChatMessage>? chat) ? chat : Array.Empty<ChatMessage>();
    }

    /// <summary>모든 대화방을 최근 것부터 가져온다.</summary>
    public List<(string NpcName, List<ChatMessage> Messages)> GetChats()
    {
        return this.Load().Chats
            .Select(chat => (NpcName: chat.Key, Messages: chat.Value))
            .OrderByDescending(chat => chat.Messages[^1].Day)
            .ThenByDescending(chat => chat.Messages[^1].Time)
            .ToList();
    }

    /// <summary>받은 사진과 내가 찍은 사진을 최근 것부터 가져온다. 내 사진은 주민 이름이 비어 있다.</summary>
    public List<(string NpcName, ChatMessage Message)> GetPhotos()
    {
        return this.Load().Chats
            .SelectMany(chat => chat.Value.Select(message => (NpcName: chat.Key, Message: message)))
            .Where(entry => IsReceivedPhoto(entry.Message))
            .Concat(this.Load().OldPhotos.Select(message => (NpcName: message.Photo!.NpcName, Message: message)))
            .Concat(this.Load().MyPhotos.Select(message => (NpcName: "", Message: message)))
            .OrderByDescending(entry => entry.Message.Day)
            .ThenByDescending(entry => entry.Message.Time)
            .ToList();
    }

    public int CountUnread()
    {
        return this.Load().Chats.Values.Sum(chat => chat.Count(message => message.Unread));
    }

    public void MarkRead(string npcName)
    {
        List<ChatMessage> unread = this.GetChat(npcName).Where(message => message.Unread).ToList();
        if (unread.Count == 0)
            return;

        foreach (ChatMessage message in unread)
            message.Unread = false;
        this.Save();
    }

    /// <summary>말풍선을 지금 시각으로 더한다.</summary>
    public void Add(string npcName, ChatMessage message)
    {
        message.Day = Game1.Date.TotalDays;
        message.Time = Game1.timeOfDay;

        Dictionary<string, List<ChatMessage>> chats = this.Load().Chats;
        if (!chats.TryGetValue(npcName, out List<ChatMessage>? chat))
            chats[npcName] = chat = new List<ChatMessage>();
        chat.Add(message);
        if (chat.Count > MaxMessages)
        {
            int extra = chat.Count - MaxMessages;
            this.Load().OldPhotos.AddRange(chat.Take(extra).Where(IsReceivedPhoto));
            chat.RemoveRange(0, extra);
        }
        this.Save();
    }

    private static bool IsReceivedPhoto(ChatMessage message)
    {
        return message.Photo is not null && !message.FromMe;
    }

    /// <summary>저장된 글이 바뀌었을 때만 다시 읽는다. 다른 세이브를 불러와도 여기서 갱신된다.</summary>
    private PhoneState Load()
    {
        Game1.player.modData.TryGetValue(this.Key, out string? json);
        if (json == this.Cache.Value.Json)
            return this.Cache.Value.State;

        var state = new PhoneState();
        if (json is not null)
        {
            try
            {
                state = JsonSerializer.Deserialize<PhoneState>(json, JsonOptions) ?? state;
            }
            catch (JsonException ex)
            {
                this.Monitor.Log($"Can't read the phone data for {Game1.player.Name}, so it was reset.\n{ex}", LogLevel.Error);
            }
        }
        this.Cache.Value = (json, state);
        return state;
    }

    private void Save()
    {
        PhoneState state = this.Cache.Value.State;
        string json = JsonSerializer.Serialize(state, JsonOptions);
        this.Cache.Value = (json, state);
        Game1.player.modData[this.Key] = json;
    }
}
