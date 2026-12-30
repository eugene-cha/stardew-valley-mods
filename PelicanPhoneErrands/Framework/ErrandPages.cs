using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Quests;

namespace EugeneCha.PelicanPhoneErrands.Framework;

/// <summary>의뢰 앱의 화면을 채우고, 할 일과 대화방에 의뢰를 더한다.</summary>
internal sealed class ErrandPages
{
    private readonly ITranslationHelper Translation;
    private readonly Errands Errands;

    public ErrandPages(ITranslationHelper translation, Errands errands)
    {
        this.Translation = translation;
        this.Errands = errands;
    }

    /// <summary>받은 의뢰와 게시판의 새 의뢰.</summary>
    public void BuildApp(IPhoneScreen screen)
    {
        this.Errands.MarkSeen();

        // 새 의뢰는 많을 수 있어 받은 의뢰를 먼저 보여준다
        List<Quest> accepted = this.Errands.GetAccepted();
        if (accepted.Count > 0)
            screen.AddHeader(this.Translation.Get("errands.accepted"));
        List<Storage> storages = Storage.GetAll();
        foreach (Quest quest in accepted)
            this.AddAccepted(screen, quest, storages);

        screen.AddHeader(this.Translation.Get("errands.board"));
        List<Quest> offers = this.Errands.GetNew();
        foreach (Quest offer in offers)
        {
            screen.AddRow(
                offer.questTitle,
                FormatDescription(offer.questDescription),
                this.Errands.Locate(offer, storages) is null ? null : this.Translation.Get("errands.have").ToString(),
                Errands.GetClient(offer)?.Name,
                onClick: () => screen.Open(this.Translation.Get("app.errands"), page => this.BuildOffer(page, offer)));
        }
        if (offers.Count == 0)
            screen.AddRow(this.Translation.Get("errands.no-new"));
    }

    /// <summary>할 일 앱에 보여줄 받은 의뢰.</summary>
    public void BuildTasks(IPhoneScreen screen)
    {
        List<Quest> accepted = this.Errands.GetAccepted();
        if (accepted.Count > 0)
            screen.AddHeader(this.Translation.Get("errands.accepted"));
        foreach (Quest quest in accepted)
            this.AddQuest(screen, quest, null, () => screen.OpenApp("errands"));
    }

    /// <summary>대화방에 보여줄, 그 주민에게 받을 보상.</summary>
    public void BuildChat(IPhoneScreen screen, string npcName)
    {
        foreach (Quest quest in this.Errands.GetAccepted().Where(quest => quest.HasMoneyReward() && Errands.GetClient(quest)?.Name == npcName))
            this.AddRewardButton(screen, quest, screen.Refresh);
    }

    /// <summary>게시판에 붙은 의뢰 한 장.</summary>
    private void BuildOffer(IPhoneScreen screen, Quest offer)
    {
        screen.AddHeader(offer.questTitle, npcName: Errands.GetClient(offer)?.Name);
        screen.AddRow(FormatDescription(offer.questDescription));
        if (this.Errands.Locate(offer, Storage.GetAll()) is { } place)
            screen.AddRow(place, isHighlighted: true);
        screen.AddButton(this.Translation.Get("errands.accept"), () =>
        {
            this.Errands.Accept(offer);
            screen.GoBack();
        });
    }

    /// <summary>받은 의뢰와, 지금 할 수 있는 일.</summary>
    private void AddAccepted(IPhoneScreen screen, Quest quest, List<Storage> storages)
    {
        string? client = Errands.GetClient(quest)?.Name;
        bool hasReward = quest.HasMoneyReward();
        bool canFinish = Errands.CanFinish(quest);
        bool isMissing = quest is ItemDeliveryQuest && !hasReward && !canFinish;
        string? place = isMissing ? this.Errands.Locate(quest, storages) : null;
        this.AddQuest(screen, quest, isMissing && place is null ? this.Translation.Get("errands.no-item").ToString() : null, null);
        if (place is not null)
            screen.AddRow(place, isHighlighted: true);

        if (hasReward)
            this.AddRewardButton(screen, quest, client is null ? screen.Refresh : () => screen.OpenChat(client));
        else if (canFinish)
        {
            screen.AddButton(this.Translation.Get(quest is ItemDeliveryQuest ? "errands.send" : "errands.tell"), () =>
            {
                this.Errands.Finish(quest);
                screen.OpenChat(client!);
            });
        }
    }

    /// <summary>받은 의뢰의 할 일과 기한.</summary>
    private void AddQuest(IPhoneScreen screen, Quest quest, string? subText, Action? onClick)
    {
        string deadline = quest.HasMoneyReward()
            ? this.Translation.Get("errands.done")
            : Errands.IsLastDay(quest)
                ? this.Translation.Get("errands.last-day")
                : this.Translation.Get("errands.days-left", new { days = quest.GetDaysLeft() });
        screen.AddRow(quest.HasMoneyReward() ? quest.questTitle : quest.currentObjective, subText, deadline, Errands.GetClient(quest)?.Name, onClick: onClick);
    }

    private void AddRewardButton(IPhoneScreen screen, Quest quest, Action onRewarded)
    {
        screen.AddButton(this.Translation.Get("errands.reward", new { money = quest.GetMoneyReward() }), () =>
        {
            this.Errands.TakeReward(quest);
            onRewarded();
        });
    }

    /// <summary>게시판 글에서 종이에 맞춘 빈칸과 빈 줄을 없앤다.</summary>
    private static string FormatDescription(string text)
    {
        IEnumerable<string> lines = text.Split('\n').Select(line => Regex.Replace(line, @"\s+", " ").Trim());
        return string.Join("\n", lines.Where(line => line.Length > 0));
    }
}
