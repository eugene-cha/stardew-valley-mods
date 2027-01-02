using EugeneCha.PelicanPhone.Framework;
using Microsoft.Xna.Framework;
using StardewValley;

namespace EugeneCha.PelicanPhone;

/// <inheritdoc cref="IPelicanPhoneApi"/>
public sealed class PelicanPhoneApi : IPelicanPhoneApi
{
    private readonly Extensions Extensions;
    private readonly ChatLog Chats;
    private readonly VillagerLines Lines;
    private readonly Conversation Conversation;
    private readonly PhoneText Text;
    private readonly PhotoSharing PhotoSharing;
    private readonly Action<string> NotifyWithKey;

    public event Action<string, string, string>? GiftReplyReceived;

    internal PelicanPhoneApi(Extensions extensions, ChatLog chats, VillagerLines lines, Conversation conversation, PhoneText text, PhotoSharing photoSharing, Action<string> notifyWithKey)
    {
        this.Extensions = extensions;
        this.Chats = chats;
        this.Lines = lines;
        this.Conversation = conversation;
        this.Text = text;
        this.PhotoSharing = photoSharing;
        this.NotifyWithKey = notifyWithKey;
    }

    public void AddApp(string id, Func<string> getName, Color color, Rectangle icon, Func<int> getBadge, Action<IPhoneScreen> build)
    {
        this.Extensions.Apps.Add(new PhoneApp { Id = id, Color = color, CursorIcon = icon, Extension = new AppExtension(getName, getBadge, build) });
    }

    public void AddTasks(Action<IPhoneScreen> build)
    {
        this.Extensions.Tasks.Add(build);
    }

    public void AddChatRows(Action<IPhoneScreen, string> build)
    {
        this.Extensions.ChatRows.Add(build);
    }

    public void AddPhotoAction(Func<string> getText, Func<string, bool> isAvailable, Action<IPhoneScreen, string, string> onClick)
    {
        this.Extensions.PhotoActions.Add(new PhotoAction(getText, isAvailable, onClick));
    }

    public void AddReminder(Func<string?> getText)
    {
        this.Extensions.Reminders.Add(getText);
    }

    public void KeepPhotos(Func<IEnumerable<string>> getPhotos)
    {
        this.Extensions.KeptPhotos.Add(getPhotos);
    }

    public void Notify(string text)
    {
        this.NotifyWithKey(text);
    }

    public void AddMessage(string npcName, string text, bool fromPlayer, string? itemId = null)
    {
        this.Chats.Add(npcName, new ChatMessage { FromMe = fromPlayer, Text = text, ItemId = itemId, Unread = !fromPlayer });
    }

    public bool IsCasual(string npcName)
    {
        return Tone.IsCasual(Game1.getCharacterFromName(npcName));
    }

    public string? GetLifeEvent()
    {
        return PlayerLife.GetToday(this.Chats);
    }

    public string GetPhotoReaction(string npcName, string photo)
    {
        return this.Lines.PickPhotoReaction(Game1.getCharacterFromName(npcName), Photo.Parse(photo));
    }

    public void AddFriendshipBonus(string npcName)
    {
        if (Game1.getCharacterFromName(npcName) is { } npc)
            this.Conversation.AddBonus(npc);
    }

    public string TakePhoto(string npcName, string kind, int time, string? itemId = null, string? locationName = null, string? friendName = null)
    {
        return Photo.Take(npcName, kind, time, itemId, locationName, friendName).Serialize();
    }

    public string[] GetAlbumPhotos(int firstDay, int lastDay)
    {
        return this.Chats.GetPhotos().Select(entry => entry.Message).Where(message => message.Day >= firstDay && message.Day <= lastDay).Select(message => message.Photo!.Serialize()).ToArray();
    }

    public string[] GetMyPhotos()
    {
        return this.Chats.GetPhotos().Select(entry => entry.Message).Where(message => message.FromMe).Select(message => message.Photo!.Serialize()).ToArray();
    }

    public string[] GetPeople(string photo)
    {
        return Photo.Parse(photo).People.ToArray();
    }

    public void FetchPhoto(string photo, long playerId)
    {
        this.PhotoSharing.Fetch(Photo.Parse(photo), playerId);
    }

    public string FormatDate(int day)
    {
        return PhoneText.FormatDate(day);
    }

    public string FormatTime(int time)
    {
        return this.Text.FormatTime(time);
    }

    internal void OnGiftReply(string npcName, string itemId, string mood)
    {
        this.GiftReplyReceived?.Invoke(npcName, itemId, mood);
    }
}
