using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Quests;
using StardewValley.SpecialOrders;
using StardewValley.SpecialOrders.Objectives;

namespace EugeneCha.PelicanPhoneErrands.Framework;

/// <summary>의뢰 앱의 화면을 채우고, 할 일과 대화방에 의뢰를 더한다.</summary>
internal sealed class ErrandPages
{
    /// <summary>모드의 의뢰 중에는 기한을 없애려고 수만 일로 정한 것이 있다. 일 년보다 길면 기한이 없는 것으로 본다.</summary>
    private const int NoDeadline = 112;

    private readonly ITranslationHelper Translation;
    private readonly Errands Errands;
    private readonly ItemSources Sources;

    public ErrandPages(ITranslationHelper translation, Errands errands, ItemSources sources)
    {
        this.Sources = sources;
        this.Translation = translation;
        this.Errands = errands;
    }

    /// <summary>받은 의뢰와 특별 의뢰, 두 게시판의 새 의뢰.</summary>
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

        this.AddSpecialOrders(screen, "errands.special", Errands.GetSpecialOrders(), isAccepted: true);
        this.AddSpecialOrders(screen, "errands.special-board", Errands.GetNewSpecialOrders(), isAccepted: false);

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
        else
            this.AddSources(screen, offer);
        screen.AddButton(this.Translation.Get("errands.accept"), () =>
        {
            this.Errands.Accept(offer);
            screen.GoBack();
        });
    }

    private void AddSpecialOrders(IPhoneScreen screen, string titleKey, List<SpecialOrder> orders, bool isAccepted)
    {
        if (orders.Count > 0)
            screen.AddHeader(this.Translation.Get(titleKey));
        foreach (SpecialOrder order in orders)
        {
            string? goal = GetGoals(order).Where(goal => !goal.Objective.IsComplete()).Select(goal => $"{goal.Objective.GetCount()}/{goal.Objective.GetMaxCount()} {goal.Text}").FirstOrDefault();
            screen.AddRow(order.GetName(), isAccepted ? goal : FormatDescription(order.GetDescription()), this.GetDeadline(order), Errands.GetClient(order)?.Name,
                onClick: () => screen.Open(this.Translation.Get("errands.special"), page => this.BuildSpecialOrder(page, order, isAccepted)));
        }
    }

    /// <summary>특별 의뢰 하나와 할 일마다의 진행 상황.</summary>
    /// <param name="isAccepted">받은 의뢰인지. 아니면 어디서 받는지 알려준다.</param>
    private void BuildSpecialOrder(IPhoneScreen screen, SpecialOrder order, bool isAccepted)
    {
        screen.AddHeader(order.GetName(), detail: this.GetDeadline(order), npcName: Errands.GetClient(order)?.Name);
        screen.AddRow(FormatDescription(order.GetDescription()));
        if (!isAccepted)
            screen.AddRow(this.Translation.Get("errands.special.accept"), isHighlighted: true);
        else if (order.HasMoneyReward())
            screen.AddRow(this.Translation.Get("errands.special.reward"), isHighlighted: true);
        screen.AddHeader(this.Translation.Get("errands.special.goals"));
        foreach ((OrderObjective objective, string text) in GetGoals(order))
            screen.AddRow(text, detail: objective.IsComplete() ? this.Translation.Get("errands.special.goal-done").ToString() : $"{objective.GetCount()}/{objective.GetMaxCount()}");
    }

    private static IEnumerable<(OrderObjective Objective, string Text)> GetGoals(SpecialOrder order)
    {
        return order.objectives.Zip(order.GetObjectiveDescriptions());
    }

    private string GetDeadline(SpecialOrder order)
    {
        return this.GetDeadline(order.ShouldDisplayAsComplete(), order.GetDaysLeft());
    }

    private string GetDeadline(bool isDone, int daysLeft)
    {
        if (isDone)
            return this.Translation.Get("errands.done");
        if (daysLeft > NoDeadline)
            return this.Translation.Get("errands.no-deadline");
        return daysLeft == 1 ? this.Translation.Get("errands.last-day") : this.Translation.Get("errands.days-left", new { days = daysLeft });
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
        else if (isMissing)
            this.AddBestSource(screen, quest);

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

    /// <summary>배달할 물건을 구하는 방법 하나. 더 있으면 눌러서 모두 본다.</summary>
    private void AddBestSource(IPhoneScreen screen, Quest quest)
    {
        List<ItemSource> sources = this.GetSources(quest);
        if (sources.Count == 0)
            return;
        bool hasMore = sources.Count > 1;
        this.AddSource(screen, sources[0], hasMore ? this.Translation.Get("source.more").ToString() : null, !hasMore ? null : () =>
            screen.Open(this.Translation.Get("source.title"), page => this.AddSources(page, quest)));
    }

    /// <summary>배달할 물건과, 그것을 구하는 모든 방법.</summary>
    private void AddSources(IPhoneScreen screen, Quest quest)
    {
        if (quest is not ItemDeliveryQuest { ItemId.Value: { } itemId })
            return;
        List<ItemSource> sources = this.GetSources(quest);
        screen.AddHeader(this.Translation.Get("source.title"));
        screen.AddItem(itemId);
        foreach (ItemSource source in sources)
            this.AddSource(screen, source);
        // 모드가 게임 데이터 밖에서 내놓는 물건은 알 수 없다
        if (sources.Count == 0)
            screen.AddRow(this.Translation.Get("source.unknown"), isSmall: true);
    }

    private void AddSource(IPhoneScreen screen, ItemSource source, string? detail = null, Action? onClick = null)
    {
        screen.AddRow(source.Text, source.IsNow ? null : this.Translation.Get("source.not-now").ToString(), detail, onClick: onClick, isSmall: true);
    }

    private List<ItemSource> GetSources(Quest quest)
    {
        return quest is ItemDeliveryQuest { ItemId.Value: { } itemId } ? this.Sources.Get(itemId) : new();
    }

    /// <summary>받은 의뢰의 할 일과 기한. 멀티플레이에서 다시 접속하면 게임이 할 일의 글을 전하지 않을 때가 있어, 그때는 제목을 쓴다.</summary>
    private void AddQuest(IPhoneScreen screen, Quest quest, string? subText, Action? onClick)
    {
        string deadline = this.GetDeadline(quest.HasMoneyReward(), quest.GetDaysLeft());
        string objective = quest.HasMoneyReward() ? "" : quest.currentObjective;
        screen.AddRow(objective.Length > 0 ? objective : quest.questTitle, subText, deadline, Errands.GetClient(quest)?.Name, onClick: onClick);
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
