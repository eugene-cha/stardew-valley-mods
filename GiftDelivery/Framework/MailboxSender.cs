using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.GiftDelivery.Framework;

/// <summary>우편함에서 받는 사람과 도착일을 고르는 과정을 맡는다.</summary>
internal sealed class MailboxSender
{
    private const string CancelKey = "cancel";

    private readonly GiftService Service;
    private readonly ITranslationHelper Translation;

    public MailboxSender(GiftService service, ITranslationHelper translation)
    {
        this.Service = service;
        this.Translation = translation;
    }

    /// <summary>선물할 수 있는 물건을 들고 있으면 받는 사람 선택 화면을 연다.</summary>
    /// <returns>화면을 열었는지 여부.</returns>
    public bool TryOpen()
    {
        Farmer player = Game1.player;
        Item? item = player.ActiveObject;
        if (item is null || !GiftRules.IsGiftable(item))
            return false;

        PlayerState state = this.Service.GetState();
        List<Recipient> recipients = GiftRules.GetRecipients(player)
            .Select(npc => (Npc: npc, DaysToBirthday: GetDaysToBirthday(npc)))
            .OrderBy(entry => entry.DaysToBirthday ?? int.MaxValue)
            .ThenByDescending(entry => player.friendshipData[entry.Npc.Name].Points)
            .Select(entry => new Recipient(entry.Npc, this.GetBlockReasonForAllDays(player, state, entry.Npc, item), this.GetBirthdayNote(entry.DaysToBirthday)))
            .ToList();
        if (recipients.Count == 0)
            return false;

        Game1.playSound("bigSelect");
        Game1.activeClickableMenu = new RecipientMenu(
            this.Translation.Get("menu.title", new { item = item.DisplayName }),
            recipients,
            npc => this.AskArrivalDay(npc, item)
        );
        return true;
    }

    private void AskArrivalDay(NPC npc, Item item)
    {
        Farmer player = Game1.player;
        PlayerState state = this.Service.GetState();
        var responses = new List<Response>();
        for (int days = 0; days <= DeliverySchedule.MaxDaysAhead; days++)
        {
            if (this.Service.Rules.GetBlockReason(player, state, npc, item, days, GiftChannel.Mailbox) is not null)
                continue;

            string label = this.Translation.Get($"day.{days}", new { date = SDate.Now().AddDays(days).ToLocaleString(withYear: false) });
            if (GiftRules.IsBirthday(npc, Game1.Date.TotalDays + days))
                label += " " + this.Translation.Get("day.birthday");
            responses.Add(new Response(days.ToString(), label));
        }
        responses.Add(new Response(CancelKey, this.Translation.Get("day.cancel")));

        Game1.currentLocation.createQuestionDialogue(
            this.Translation.Get("day.question", new { npc = npc.displayName }),
            responses.ToArray(),
            (_, answer) =>
            {
                if (int.TryParse(answer, out int days))
                    this.Send(npc, item, days);
            }
        );
    }

    private void Send(NPC npc, Item item, int daysAhead)
    {
        string itemName = item.DisplayName;
        string? error = this.Service.Send(npc, item, daysAhead, GiftChannel.Mailbox);
        if (error is null)
            Game1.playSound("Ship");
        Game1.drawObjectDialogue(error ?? this.Translation.Get("sent", new { npc = npc.displayName, item = itemName }));
    }

    /// <summary>고를 수 있는 날이 하루도 없을 때만 이유를 돌려준다.</summary>
    private string? GetBlockReasonForAllDays(Farmer player, PlayerState state, NPC npc, Item item)
    {
        string? reason = null;
        for (int days = 0; days <= DeliverySchedule.MaxDaysAhead; days++)
        {
            reason = this.Service.Rules.GetBlockReason(player, state, npc, item, days, GiftChannel.Mailbox);
            if (reason is null)
                return null;
        }
        return reason;
    }

    private static int? GetDaysToBirthday(NPC npc)
    {
        for (int days = 0; days <= DeliverySchedule.MaxDaysAhead; days++)
        {
            if (GiftRules.IsBirthday(npc, Game1.Date.TotalDays + days))
                return days;
        }
        return null;
    }

    private string? GetBirthdayNote(int? days)
    {
        return days switch
        {
            null => null,
            0 => this.Translation.Get("birthday.today"),
            _ => this.Translation.Get("birthday.upcoming", new { days })
        };
    }
}
