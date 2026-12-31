using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Quests;
using StardewValley.SpecialOrders;

namespace EugeneCha.PelicanPhoneErrands.Framework;

/// <summary>마을 게시판의 의뢰를 휴대폰으로 받고 끝낸다. 규칙과 보상은 게임과 같다.</summary>
internal sealed class Errands
{
    /// <summary>게시판에서 받은 의뢰를 끝낼 수 있는 날. 게임과 같다.</summary>
    private const int DaysToFinish = 2;

    /// <summary>골드 보상의 아이콘으로 쓸 금화.</summary>
    private const string CoinId = "(O)GoldCoin";

    /// <summary>의뢰 앱을 마지막으로 열어 본 날의 저장 위치.</summary>
    private readonly string SeenKey;

    /// <summary>본 특별 의뢰의 저장 위치.</summary>
    private readonly string SeenOrdersKey;

    private readonly ITranslationHelper Translation;
    private readonly IPelicanPhoneApi Phone;
    private readonly HelpWantedBoard? HelpWanted;

    public Errands(string modId, ITranslationHelper translation, IPelicanPhoneApi phone, HelpWantedBoard? helpWanted)
    {
        this.SeenKey = $"{modId}/SeenDay";
        this.SeenOrdersKey = $"{modId}/SeenOrders";
        this.Translation = translation;
        this.Phone = phone;
        this.HelpWanted = helpWanted;
    }

    /// <summary>게시판에 붙은 새 의뢰.</summary>
    public List<Quest> GetNew()
    {
        if (this.HelpWanted is not null)
            return this.HelpWanted.GetQuests();
        return Game1.CanAcceptDailyQuest() ? new List<Quest> { Game1.questOfTheDay } : new List<Quest>();
    }

    /// <summary>게시판에서 받은 의뢰. 보상을 받기 전까지 남아 있다.</summary>
    public List<Quest> GetAccepted()
    {
        return Game1.player.questLog.Where(quest => quest.dailyQuest.Value).ToList();
    }

    /// <summary>특별 의뢰 게시판에서 받은 의뢰. 보상을 받기 전까지 남아 있다.</summary>
    public static List<SpecialOrder> GetSpecialOrders()
    {
        return Game1.player.team.specialOrders.Where(order => !order.IsHidden()).ToList();
    }

    /// <summary>마을의 특별 의뢰 게시판에서 받을 수 있는 의뢰. 이번 주에 하나를 받았으면 더 받을 수 없다.</summary>
    public static List<SpecialOrder> GetNewSpecialOrders()
    {
        FarmerTeam team = Game1.player.team;
        return SpecialOrder.IsSpecialOrdersBoardUnlocked() && !team.acceptedSpecialOrderTypes.Contains("")
            ? team.availableSpecialOrders.Where(order => order.orderType.Value == "").ToList()
            : new List<SpecialOrder>();
    }

    /// <summary>앱 아이콘에 보여줄 수: 아직 보지 않은 의뢰와 특별 의뢰, 끝낼 수 있는 의뢰, 받을 보상.</summary>
    public int CountNews()
    {
        Game1.player.modData.TryGetValue(this.SeenOrdersKey, out string? seenOrders);
        int count = this.GetAccepted().Count(quest => quest.HasMoneyReward() || CanFinish(quest))
            + GetNewSpecialOrders().Count(order => seenOrders?.Split(',').Contains(order.questKey.Value) != true);
        bool isSeen = Game1.player.modData.TryGetValue(this.SeenKey, out string? day) && day == Game1.Date.TotalDays.ToString();
        return isSeen ? count : count + this.GetNew().Count;
    }

    public void MarkSeen()
    {
        Game1.player.modData[this.SeenKey] = Game1.Date.TotalDays.ToString();
        Game1.player.modData[this.SeenOrdersKey] = string.Join(',', GetNewSpecialOrders().Select(order => order.questKey.Value));
    }

    /// <summary>오늘이 지나면 사라지는 의뢰.</summary>
    public List<Quest> GetLastDay()
    {
        return this.GetAccepted().Where(quest => !quest.completed.Value && quest.GetDaysLeft() == 1).ToList();
    }

    /// <summary>게시판의 '받아들이기' 버튼과 같다.</summary>
    public void Accept(Quest quest)
    {
        quest.dayQuestAccepted.Value = Game1.Date.TotalDays;
        if (this.HelpWanted is not null)
            this.HelpWanted.Remove(quest); // 기한 같은 나머지 값은 그 모드가 이미 정했다
        else
        {
            quest.dailyQuest.Value = true;
            quest.accepted.Value = true;
            quest.canBeCancelled.Value = true;
            quest.daysLeft.Value = DaysToFinish;
            Game1.player.acceptedDailyQuest.Value = true;
        }
        Game1.player.questLog.Add(quest);
        Game1.playSound("newArtifact");
    }

    /// <summary>의뢰한 주민. 마을 사람 모두에게 인사하는 의뢰처럼 없을 수도 있다.</summary>
    public static NPC? GetClient(Quest quest)
    {
        string? name = quest switch
        {
            ItemDeliveryQuest delivery => delivery.target.Value,
            ResourceCollectionQuest collection => collection.target.Value,
            FishingQuest fishing => fishing.target.Value,
            SlayMonsterQuest hunt => hunt.target.Value,
            _ => null
        };
        return name is null ? null : Game1.getCharacterFromName(name);
    }

    public static NPC? GetClient(SpecialOrder order)
    {
        return Game1.getCharacterFromName(order.requester.Value);
    }

    /// <summary>휴대폰으로 의뢰를 끝낼 수 있는지.</summary>
    public static bool CanFinish(Quest quest)
    {
        return !quest.completed.Value
            && GetClient(quest) is { } client
            && (FindItem(quest, client) is not null || quest.OnNpcSocialized(client, probe: true));
    }

    /// <summary>물건을 보내거나 다 했다고 알려 의뢰를 끝낸다. 주민의 대답은 대화방에 남는다.</summary>
    public void Finish(Quest quest)
    {
        if (!CanFinish(quest))
            return;

        NPC client = GetClient(quest)!;
        IClickableMenu phone = Game1.activeClickableMenu;
        int dialogueCount = client.CurrentDialogue.Count;
        Dictionary<string, int> bag = CountItems();

        // 직접 건네거나 말을 건 것처럼 처리해, 다른 모드가 바꾼 규칙도 그대로 따른다
        if (FindItem(quest, client) is { } item)
        {
            this.Phone.AddMessage(client.Name, item.DisplayName, fromPlayer: true, item.QualifiedItemId);
            quest.OnItemOfferedToNpc(client, item, probe: false);
        }
        else
        {
            this.Phone.AddMessage(client.Name, this.Translation.Get(this.Phone.IsCasual(client.Name) ? "errands.report.casual" : "errands.report"), fromPlayer: true);
            quest.OnNpcSocialized(client, probe: false);
        }

        // 주민의 대사는 대화창 대신 말풍선으로 보여준다
        if (client.CurrentDialogue.Count > dialogueCount && ToPlainText(client.CurrentDialogue.Pop()) is { Length: > 0 } answer)
            this.Phone.AddMessage(client.Name, answer, fromPlayer: false);
        this.ReportItems(client, bag);
        Game1.activeClickableMenu = phone;
        Game1.dialogueUp = false;
        Game1.currentSpeaker = null;
        Game1.player.CanMove = true;
    }

    /// <summary>일지에서 보상을 누른 것과 같다. 받은 것은 대화방에 남는다.</summary>
    public void TakeReward(Quest quest)
    {
        int money = quest.GetMoneyReward();
        Dictionary<string, int> bag = CountItems();
        Game1.player.Money += money;
        quest.OnMoneyRewardClaimed();
        if (GetClient(quest) is { } client)
        {
            this.Phone.AddMessage(client.Name, this.Translation.Get("errands.got-money", new { money }), fromPlayer: false, CoinId);
            this.ReportItems(client, bag);
        }
        Game1.player.questLog.Remove(quest);
        Game1.playSound("purchaseRepeat");
    }

    /// <summary>의뢰 세 번마다 주는 경품 티켓처럼 새로 받은 물건을 대화방에 남긴다.</summary>
    /// <param name="before">받기 전의 가방.</param>
    private void ReportItems(NPC client, Dictionary<string, int> before)
    {
        foreach ((string itemId, int count) in CountItems())
        {
            int gained = count - before.GetValueOrDefault(itemId);
            if (gained <= 0)
                continue;
            string name = ItemRegistry.GetDataOrErrorItem(itemId).DisplayName;
            this.Phone.AddMessage(client.Name, this.Translation.Get("errands.got-item", new { item = gained == 1 ? name : $"{name} x{gained}" }), fromPlayer: false, itemId);
        }
    }

    /// <summary>가방과, 가방이 차서 발밑에 떨어진 물건의 수.</summary>
    private static Dictionary<string, int> CountItems()
    {
        return Game1.player.Items
            .Concat(Game1.currentLocation.debris.Select(debris => debris.item))
            .Where(item => item is not null)
            .GroupBy(item => item.QualifiedItemId)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Stack));
    }

    /// <summary>배달할 물건이 어디 있는지 찾는다.</summary>
    /// <returns>가방이나 상자를 알려주는 말. 배달 의뢰가 아니거나 물건이 없으면 <c>null</c>.</returns>
    public string? Locate(Quest quest, List<Storage> storages)
    {
        if (quest is not ItemDeliveryQuest || GetClient(quest) is not { } client)
            return null;
        if (FindItem(quest, client) is not null)
            return this.Translation.Get("errands.in-bag");
        return storages.Find(storage => storage.Contains(item => quest.OnItemOfferedToNpc(client, item, probe: true)))?.Describe(this.Translation);
    }

    /// <summary>의뢰한 주민에게 보낼 가방 속 물건. 여러 개면 품질이 낮은 것부터 보낸다.</summary>
    private static Item? FindItem(Quest quest, NPC client)
    {
        return Game1.player.Items
            .Where(item => item is not null && quest.OnItemOfferedToNpc(client, item, probe: true))
            .OrderBy(item => item.Quality)
            .FirstOrDefault();
    }

    /// <summary>게임 대사에 플레이어 이름을 넣고 표정 명령과 쪽 나눔을 없앤다.</summary>
    private static string ToPlainText(Dialogue dialogue)
    {
        string text = dialogue.ReplacePlayerEnteredStrings(string.Join(" ", dialogue.dialogues.Select(line => line.Text)));
        text = Regex.Replace(text, @"\$[a-zA-Z0-9]+", "");
        return Regex.Replace(text, @"\s+", " ").Trim();
    }
}
