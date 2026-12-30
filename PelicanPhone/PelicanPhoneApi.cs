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
    private readonly Action<string> NotifyWithKey;

    public event Action<string, string, string>? GiftReplyReceived;

    internal PelicanPhoneApi(Extensions extensions, ChatLog chats, VillagerLines lines, Conversation conversation, PhoneText text, Action<string> notifyWithKey)
    {
        this.Extensions = extensions;
        this.Chats = chats;
        this.Lines = lines;
        this.Conversation = conversation;
        this.Text = text;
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

    public string GetPhotoReaction(string npcName, string photo)
    {
        return this.Lines.PickPhotoReaction(Game1.getCharacterFromName(npcName), Photo.Parse(photo));
    }

    public void AddFriendshipBonus(string npcName)
    {
        if (Game1.getCharacterFromName(npcName) is { } npc)
            this.Conversation.AddBonus(npc);
    }

    public string TakeSelfie(string npcName, int time)
    {
        return Photo.TakeSelfie(npcName, time).Serialize();
    }

    public string TakePhotoAtHome(string npcName, string? itemId = null)
    {
        return new Photo { Kind = Photo.Scene.Home, NpcName = npcName, ItemId = itemId, IsHappy = itemId is not null }.Serialize();
    }

    public string TakePhotoOfItem(string npcName, string itemId)
    {
        return new Photo { Kind = Photo.Scene.Gift, NpcName = npcName, ItemId = itemId }.Serialize();
    }

    public string[] GetPeople(string photo)
    {
        return Photo.Parse(photo).People.ToArray();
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
