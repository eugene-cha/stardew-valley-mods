using System.Text.Json;
using System.Text.Json.Serialization;
using StardewModdingAPI;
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

/// <summary>플레이어의 답이나 사진을 받고 주민이 나중에 보낼 답장. 할 말은 보낼 때 고른다.</summary>
public sealed class PendingReply
{
    public string NpcName { get; set; } = "";

    public int Day { get; set; }

    public int Time { get; set; }

    /// <summary>플레이어가 고른 답의 기분 (<c>warm</c>, <c>ask</c> 등). 사진을 보냈으면 빈 글.</summary>
    public string Mood { get; set; } = "";

    /// <summary>플레이어가 보낸 사진.</summary>
    public Photo? Photo { get; set; }
}

/// <summary>플레이어 한 명의 저장 데이터.</summary>
public sealed class PhoneState
{
    /// <summary>주민 이름과 대화. 오래된 말풍선이 앞에 온다.</summary>
    public Dictionary<string, List<ChatMessage>> Chats { get; set; } = new();

    /// <summary>아직 오지 않은 답장.</summary>
    public List<PendingReply> Replies { get; set; } = new();

    /// <summary>0.22까지 사진을 두던 자리. <see cref="PhotoState"/>로 옮기고 비운다.</summary>
    public List<ChatMessage>? OldPhotos { get; set; }
    public List<ChatMessage>? MyPhotos { get; set; }

    /// <summary>배경화면으로 고른 사진.</summary>
    public Photo? Wallpaper { get; set; }

    /// <summary>설정 앱에서 고른 플레이어의 생일 (예: <c>spring 14</c>). 없음을 골랐으면 빈 글, 고른 적이 없으면 <c>null</c>.</summary>
    public string? Birthday { get; set; }

    /// <summary>주민이 먼저 연락한 마지막 날. 하루에 두 번 오지 않게 한다.</summary>
    public int LastGreetingDay { get; set; }

    /// <summary>마지막으로 확인한 플레이어의 연인과 아이. 확인한 적이 없으면 <c>null</c>.</summary>
    public LifeState? Life { get; set; }

    /// <summary>답이나 사진으로 호감도가 오른 마지막 날.</summary>
    public int LastBonusDay { get; set; }

    /// <summary>예전 버전에 저장된 다른 값. 마을 소식 모드가 여기서 옛 글을 가져간다.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Others { get; set; }
}

/// <summary>플레이어 한 명의 사진첩. 계속 쌓이므로, 메시지마다 함께 다시 쓰지 않게 대화와 따로 저장한다.</summary>
public sealed class PhotoState
{
    /// <summary>플레이어가 저장한, 주민이 보낸 사진.</summary>
    public List<ChatMessage> Received { get; set; } = new();

    /// <summary>카메라로 찍은 사진. 오래된 것이 앞에 온다.</summary>
    public List<ChatMessage> Mine { get; set; } = new();
}

/// <summary>주고받은 메시지와 사진을 플레이어의 <c>modData</c>에 보관한다.</summary>
internal sealed class ChatLog
{
    /// <summary>주민마다 남겨둘 말풍선 수. 넘으면 오래된 것부터 지운다.</summary>
    public const int MaxMessages = 40;

    /// <summary>안부와 축하에 답할 수 있는 날 수. 날씨, 축제, 생일 이야기는 그날에만 답한다.</summary>
    private const int DaysToAnswer = 3;

    private readonly SavedData<PhoneState> State;
    private readonly SavedData<PhotoState> Photos;

    public ChatLog(string modId, IMonitor monitor)
    {
        this.State = new SavedData<PhoneState>($"{modId}/State", monitor);
        this.Photos = new SavedData<PhotoState>($"{modId}/Photos", monitor);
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

    public LifeState? Life
    {
        get => this.Load().Life;
        set
        {
            this.Load().Life = value;
            this.Save();
        }
    }

    /// <summary>대화나 사진첩을 읽지 못한 적이 있는지. 그러면 어느 사진 파일을 쓰는지 알 수 없다.</summary>
    public bool WasBroken => this.State.WasBroken || this.Photos.WasBroken;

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

    public IReadOnlyList<PendingReply> Replies => this.Load().Replies;

    public void AddReply(PendingReply reply)
    {
        this.Load().Replies.Add(reply);
        this.Save();
    }

    /// <summary>예약한 답장을 대화방에 넣는다. 자는 동안 왔으면 밤에 온 시각으로 남는다.</summary>
    public void ReceiveReply(PendingReply reply, string text)
    {
        this.Load().Replies.Remove(reply);
        bool wasAsleep = reply.Day < Game1.Date.TotalDays;
        this.Insert(reply.NpcName, new ChatMessage
        {
            Text = text,
            Unread = true,
            Day = wasAsleep ? reply.Day : Game1.Date.TotalDays,
            Time = wasAsleep ? reply.Time : Game1.timeOfDay
        });
    }

    /// <summary>주민이 없어져서 올 수 없는 답장을 지운다.</summary>
    public void CancelReply(PendingReply reply)
    {
        this.Load().Replies.Remove(reply);
        this.Save();
    }

    /// <summary>플레이어가 보낸 글이나 사진.</summary>
    public void AddMine(string npcName, string text, Photo? photo)
    {
        this.Add(npcName, new ChatMessage { FromMe = true, Text = text, Photo = photo });
    }

    /// <summary>아직 답하지 않은 연락. 너무 오래되어 답하기 어색하면 없다.</summary>
    public ChatMessage? GetTopicMessage(string npcName)
    {
        return this.GetChat(npcName).LastOrDefault(message => message.Topic is not null
            && Game1.Date.TotalDays - message.Day < (message.Topic is "hello" or PlayerLife.Dating or PlayerLife.Wedding or PlayerLife.Baby ? DaysToAnswer : 1));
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
        var entry = new ChatMessage { Day = Game1.Date.TotalDays, Time = Game1.timeOfDay, FromMe = true, Text = place, Photo = photo };
        this.LoadPhotos().Mine.Add(entry);
        this.Photos.Save();
        return entry;
    }

    /// <summary>주민이 보낸 사진을 사진첩에 남긴다. 저장하지 않은 사진은 오래된 대화와 함께 지워진다.</summary>
    public void SavePhoto(ChatMessage message)
    {
        this.LoadPhotos().Received.Add(new ChatMessage { Day = message.Day, Time = message.Time, Text = message.Text, Photo = message.Photo });
        this.Photos.Save();
    }

    /// <summary>대화방의 사진을 이미 저장했으면 사진첩에 있는 것.</summary>
    public ChatMessage? FindSaved(ChatMessage message)
    {
        return this.LoadPhotos().Received.Find(saved => saved.Day == message.Day && saved.Time == message.Time && saved.Photo!.IsSame(message.Photo!));
    }

    /// <summary>사진첩의 받은 사진이 아직 대화방에도 있는지. 오래됐거나 소식에서 저장한 사진은 없다.</summary>
    public bool IsInChat(string npcName, ChatMessage saved)
    {
        return this.GetChat(npcName).Any(message => message.Photo is not null && message.Day == saved.Day && message.Time == saved.Time && message.Photo.IsSame(saved.Photo!));
    }

    /// <summary>사진첩에서 지운다.</summary>
    public void RemovePhoto(ChatMessage entry)
    {
        this.RemovePhotos(new HashSet<ChatMessage> { entry });
    }

    /// <summary>사진첩에서 여러 장을 한 번에 지운다.</summary>
    public void RemovePhotos(HashSet<ChatMessage> entries)
    {
        PhotoState photos = this.LoadPhotos();
        photos.Mine.RemoveAll(entries.Contains);
        photos.Received.RemoveAll(entries.Contains);
        this.Photos.Save();
    }

    /// <summary>사진첩, 대화방, 배경화면에서 쓰는 카메라 사진 파일.</summary>
    public HashSet<string> GetPhotoFiles()
    {
        PhoneState state = this.Load();
        return state.Chats.Values.SelectMany(chat => chat)
            .Concat(this.LoadPhotos().Mine)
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

    /// <summary>저장한 받은 사진과 내가 찍은 사진을 최근 것부터 가져온다. 내 사진은 주민 이름이 비어 있다.</summary>
    public List<(string NpcName, ChatMessage Message)> GetPhotos()
    {
        PhotoState photos = this.LoadPhotos();
        return photos.Received
            .Select(message => (NpcName: message.Photo!.NpcName, Message: message))
            .Concat(photos.Mine.Select(message => (NpcName: "", Message: message)))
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
        this.Insert(npcName, message);
    }

    private void Insert(string npcName, ChatMessage message)
    {
        Dictionary<string, List<ChatMessage>> chats = this.Load().Chats;
        if (!chats.TryGetValue(npcName, out List<ChatMessage>? chat))
            chats[npcName] = chat = new List<ChatMessage>();
        chat.Add(message);
        if (chat.Count > MaxMessages)
            chat.RemoveRange(0, chat.Count - MaxMessages);
        this.Save();
    }

    private PhoneState Load()
    {
        return this.State.Load();
    }

    private void Save()
    {
        this.State.Save();
    }

    private PhotoState LoadPhotos()
    {
        PhotoState photos = this.Photos.Load();
        PhoneState state = this.Load();
        if (state.OldPhotos is null && state.MyPhotos is null)
            return photos;

        photos.Received.AddRange(state.OldPhotos ?? new());
        photos.Mine.AddRange(state.MyPhotos ?? new());
        state.OldPhotos = state.MyPhotos = null;
        this.Photos.Save();
        this.Save();
        return photos;
    }
}
