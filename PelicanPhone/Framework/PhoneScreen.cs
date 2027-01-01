using Microsoft.Xna.Framework;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <inheritdoc cref="IPhoneScreen"/>
public sealed class PhoneScreen : IPhoneScreen
{
    private readonly PhoneMenu Menu;
    private readonly Action Reopen;

    internal List<PhoneRow> Rows { get; } = new();

    /// <param name="reopen">이 화면을 처음부터 다시 여는 일.</param>
    internal PhoneScreen(PhoneMenu menu, Action reopen)
    {
        this.Menu = menu;
        this.Reopen = reopen;
    }

    public void AddHeader(string text, string? subText = null, string? detail = null, string? npcName = null, int hearts = 0, Action? onClick = null)
    {
        this.Rows.Add(new PhoneRow { Text = text, SubText = subText, Detail = detail, Npc = GetNpc(npcName), Hearts = hearts, Style = RowStyle.Header, OnClick = onClick });
    }

    public void AddRow(string text, string? subText = null, string? detail = null, string? npcName = null, bool isHighlighted = false, Action? onClick = null, bool isSmall = false)
    {
        this.Rows.Add(new PhoneRow { Text = text, SubText = subText, Detail = detail, Npc = GetNpc(npcName), IsHighlighted = isHighlighted, IsSmall = isSmall, OnClick = onClick });
    }

    public void AddItem(string itemId, string? detail = null)
    {
        this.Rows.Add(new PhoneRow { Text = ItemRegistry.GetDataOrErrorItem(itemId).DisplayName, Detail = detail, ItemId = itemId });
    }

    public void AddButton(string text, Action onClick)
    {
        this.Rows.Add(new PhoneRow { Text = text, Style = RowStyle.Button, OnClick = onClick });
    }

    public void AddSmallButton(string text, Rectangle? icon = null, Action? onClick = null, bool isActive = false)
    {
        this.Rows.Add(new PhoneRow { Text = text, CursorIcon = icon, IsHighlighted = isActive, Style = RowStyle.Pill, OnClick = onClick });
    }

    public void AddPhoto(string photo, Action? onClick = null)
    {
        this.Rows.Add(new PhoneRow { Photo = Photo.Parse(photo), Style = RowStyle.Photo, OnClick = onClick });
    }

    public void AddPhotoChoice(string photo, Action onClick)
    {
        this.Rows.Add(new PhoneRow { Photo = Photo.Parse(photo), Style = RowStyle.Thumbnail, OnClick = onClick });
    }

    public void AddTextInput(string text, string hint, int maxLength, Action<string> onChanged)
    {
        this.Rows.Add(new PhoneRow
        {
            Text = text == "" ? hint : text,
            SubText = $"{text.Length}/{maxLength}",
            TypedText = text,
            MaxLength = maxLength,
            OnTyped = newText =>
            {
                onChanged(newText);
                this.Refresh();
            },
            OnClick = this.Menu.SelectKeyboard
        });
    }

    public void AddSaveButton(string photo, string text, int day, int time)
    {
        this.Rows.Add(this.Menu.GetSaveButton(new ChatMessage { Photo = Photo.Parse(photo), Text = text, Day = day, Time = time }, this.Refresh));
    }

    public void Open(string title, Action<IPhoneScreen> build)
    {
        this.Menu.OpenScreen(title, build, this.Reopen);
    }

    public void OpenApp(string id)
    {
        this.Menu.OpenApp(id);
    }

    public void OpenChat(string npcName)
    {
        this.Menu.OpenChat(npcName, this.Reopen);
    }

    public void GoBack()
    {
        this.Menu.GoBack?.Invoke();
    }

    public void Refresh()
    {
        this.Menu.KeepScroll(this.Reopen);
    }

    private static NPC? GetNpc(string? name)
    {
        return name is null ? null : Game1.getCharacterFromName(name);
    }
}
