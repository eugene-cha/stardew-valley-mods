using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.GameData.FarmAnimals;
using StardewValley.GameData.FruitTrees;
using StardewValley.GameData.Locations;
using StardewValley.GameData.Machines;
using StardewValley.GameData.Objects;
using StardewValley.GameData.Shops;
using StardewValley.TokenizableStrings;

namespace EugeneCha.PelicanPhoneErrands.Framework;

/// <summary>물건을 구하는 방법 하나.</summary>
/// <param name="IsNow">계절과 날씨가 맞고 배운 요리여서 지금 구할 수 있는지.</param>
internal sealed record ItemSource(string Text, bool IsNow = true);

/// <summary>물건을 구하는 방법을 게임 데이터에서 찾는다. 다른 모드가 더하거나 바꾼 것도 그대로 나온다.</summary>
/// <remarks>광석처럼 게임 데이터에 없는 것은 번역의 <c>source.item.아이템ID</c>에 적어 둔다.</remarks>
internal sealed class ItemSources
{
    private const int MaxSources = 6;

    /// <summary>한 줄에 늘어놓을 장소나 주민의 수.</summary>
    private const int MaxNames = 4;

    /// <summary>이보다 드물게 떨어뜨리는 몬스터는 알려주지 않는다.</summary>
    private const double MinDropChance = 0.05;

    private readonly ITranslationHelper Translation;
    private readonly IPelicanPhoneApi Phone;

    /// <summary>오늘 찾은 것. 모드가 많으면 데이터가 커서 화면을 채울 때마다 찾지 않는다.</summary>
    private readonly Dictionary<(string ItemId, long PlayerId), List<ItemSource>> Cache = new();
    private int CachedDay = -1;

    public ItemSources(ITranslationHelper translation, IPelicanPhoneApi phone)
    {
        this.Translation = translation;
        this.Phone = phone;
    }

    /// <summary>지금 구할 수 있는 방법부터 가져온다. 모르는 물건이면 비어 있다.</summary>
    /// <param name="itemId">전체 아이템 ID.</param>
    public List<ItemSource> Get(string itemId)
    {
        if (this.CachedDay != Game1.Date.TotalDays)
        {
            this.Cache.Clear();
            this.CachedDay = Game1.Date.TotalDays;
        }
        var key = (itemId, Game1.player.UniqueMultiplayerID);
        if (!this.Cache.TryGetValue(key, out List<ItemSource>? sources))
            this.Cache[key] = sources = this.Find(itemId).OrderByDescending(source => source.IsNow).Take(MaxSources).ToList();
        return sources;
    }

    private IEnumerable<ItemSource> Find(string itemId)
    {
        Translation note = this.Translation.Get($"source.item.{itemId.Replace("(O)", "")}");
        if (note.HasValue())
            yield return new ItemSource(note);

        IEnumerable<ItemSource?> sources = new[]
            {
                this.FindForage(itemId), this.FindCrop(itemId), this.FindFruitTree(itemId), this.FindFish(itemId), this.FindAnimal(itemId)
            }
            .Concat(this.FindMachines(itemId))
            .Append(this.FindRecipe(itemId, isCooking: true))
            .Append(this.FindRecipe(itemId, isCooking: false))
            .Append(this.FindShop(itemId))
            .Append(this.FindGeode(itemId))
            .Append(this.FindMonster(itemId));
        foreach (ItemSource source in sources.OfType<ItemSource>())
            yield return source;
    }

    private ItemSource? FindForage(string itemId)
    {
        var seasons = new HashSet<Season>();
        var places = new List<string?>();
        foreach ((string name, LocationData location) in Game1.locationData)
        {
            List<SpawnForageData> spawns = location.Forage?.Where(forage => IsSame(forage.ItemId, itemId) || forage.RandomItemId?.Exists(id => IsSame(id, itemId)) == true).ToList() ?? new();
            if (spawns.Count == 0)
                continue;
            places.Add(GetPlaceName(name, location));
            foreach (SpawnForageData forage in spawns)
                seasons.UnionWith(forage.Season is { } season ? new[] { season } : FindSeasons(forage.Condition));
        }
        return seasons.Count == 0 ? null : this.Make("forage", IsSeason(seasons), this.GetSeasons(seasons), JoinNames(places));
    }

    private ItemSource? FindCrop(string itemId)
    {
        foreach ((string seedId, CropData crop) in Game1.cropData)
        {
            if (IsSame(crop.HarvestItemId, itemId))
                return this.Make("crop", IsSeason(crop.Seasons), this.GetSeasons(crop.Seasons), GetItemName(seedId));
        }
        return null;
    }

    private ItemSource? FindFruitTree(string itemId)
    {
        foreach ((string saplingId, FruitTreeData tree) in Game1.fruitTreeData)
        {
            if (tree.Fruit?.Exists(fruit => IsSame(fruit.ItemId, itemId)) == true)
                return this.Make("fruit", IsSeason(tree.Seasons), this.GetSeasons(tree.Seasons), GetItemName(saplingId));
        }
        return null;
    }

    private ItemSource? FindFish(string itemId)
    {
        if (!itemId.StartsWith("(O)") || !DataLoader.Fish(Game1.content).TryGetValue(itemId[3..], out string? data))
            return null;
        string[] fields = data.Split('/');
        if (fields.Length > 4 && fields[1] == "trap")
            return this.Make("crab-pot", true, this.Translation.Get(fields[4] == "ocean" ? "source.ocean" : "source.freshwater"));
        if (fields.Length < 8)
            return null;

        string?[] places = Game1.locationData
            .Where(location => location.Value.Fish?.Exists(fish => IsSame(fish.ItemId, itemId) || fish.RandomItemId?.Exists(id => IsSame(id, itemId)) == true) == true)
            .Select(location => GetPlaceName(location.Key, location.Value))
            .ToArray();
        HashSet<Season> seasons = FindSeasons(fields[6]);
        string weather = fields[7];
        bool isWeather = weather == "both" || (weather == "rainy") == Game1.isRaining;
        return this.Make("fish", IsSeason(seasons) && isWeather,
            this.GetSeasons(seasons),
            JoinNames(places),
            this.GetHours(fields[5]),
            weather is "sunny" or "rainy" ? this.Translation.Get($"source.{weather}").ToString() : null);
    }

    /// <summary>낚을 수 있는 시각. 하루 종일이면 <c>null</c>.</summary>
    /// <param name="data"><c>600 1900</c>처럼 시작과 끝이 이어진다.</param>
    private string? GetHours(string data)
    {
        int[] times = data.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(time => int.TryParse(time, out int value) ? value : 0).ToArray();
        if (times.Length < 2 || (times[0] <= 600 && times[1] >= 2600))
            return null;
        return string.Join(", ", times.Chunk(2).Where(pair => pair.Length == 2).Select(pair => $"{this.Phone.FormatTime(pair[0])}~{this.Phone.FormatTime(pair[1])}"));
    }

    private ItemSource? FindAnimal(string itemId)
    {
        string?[] names = Game1.farmAnimalData.Values
            .Where(animal => (animal.ProduceItemIds ?? new()).Concat(animal.DeluxeProduceItemIds ?? new()).Any(produce => IsSame(produce.ItemId, itemId)))
            .Select(animal => TokenParser.ParseText(animal.DisplayName))
            .ToArray();
        return names.Length == 0 ? null : this.Make("animal", true, JoinNames(names));
    }

    private IEnumerable<ItemSource?> FindMachines(string itemId)
    {
        string internalName = ItemRegistry.GetDataOrErrorItem(itemId).InternalName;
        // 와인이나 잼처럼 재료에 따라 이름이 달라지는 물건은 "FLAVORED_ITEM Wine …"으로 적혀 있다
        bool IsOutput(string? id) => IsSame(id, itemId) || (id?.StartsWith("FLAVORED_ITEM ") == true && internalName.StartsWith(id.Split(' ')[1]));

        foreach ((string machineId, MachineData machine) in DataLoader.Machines(Game1.content))
        {
            MachineOutputRule? rule = machine.OutputRules?.Find(rule => rule.OutputItem?.Exists(output => IsOutput(output.ItemId)) == true);
            if (rule is null)
                continue;
            string? input = rule.Triggers?.Select(trigger => trigger.RequiredItemId).FirstOrDefault(id => id is not null);
            yield return this.Make("machine", true, GetItemName(machineId), input is null ? null : GetItemName(input));
        }
    }

    private ItemSource? FindRecipe(string itemId, bool isCooking)
    {
        Dictionary<string, string> recipes = isCooking ? DataLoader.CookingRecipes(Game1.content) : DataLoader.CraftingRecipes(Game1.content);
        foreach ((string name, string data) in recipes)
        {
            string[] fields = data.Split('/');
            bool isBig = !isCooking && fields.Length > 3 && fields[3] == "true";
            if (fields.Length < 3 || isBig || !IsSame(fields[2].Split(' ')[0], itemId))
                continue;

            var recipe = new CraftingRecipe(name, isCooking);
            bool isKnown = isCooking ? Game1.player.cookingRecipes.ContainsKey(name) : Game1.player.craftingRecipes.ContainsKey(name);
            string ingredients = string.Join(", ", recipe.recipeList.Select(item => item.Value == 1 ? recipe.getNameFromIndex(item.Key) : $"{recipe.getNameFromIndex(item.Key)} x{item.Value}"));
            return this.Make(isCooking ? "cooking" : "crafting", isKnown, isKnown ? null : this.Translation.Get("source.unknown-recipe").ToString(), ingredients);
        }
        return null;
    }

    /// <summary>지금 이 물건을 골드로 파는 가게의 주인들. 축제의 가게는 뺀다.</summary>
    private ItemSource? FindShop(string itemId)
    {
        var names = new List<string?>();
        foreach ((string shopId, ShopData shop) in DataLoader.Shops(Game1.content))
        {
            NPC? owner = shop.Owners?.Select(owner => owner.Name is null ? null : Game1.getCharacterFromName(owner.Name)).FirstOrDefault(npc => npc is not null);
            if (owner is null || shopId.StartsWith("Festival_") || shop.Currency != 0)
                continue;
            if (shop.Items?.Exists(item => IsSame(item.ItemId, itemId) && item.TradeItemId is null && !item.IsRecipe && GameStateQuery.CheckConditions(item.Condition)) == true)
                names.Add(owner.displayName);
        }
        return names.Count == 0 ? null : this.Make("shop", true, JoinNames(names));
    }

    private ItemSource? FindGeode(string itemId)
    {
        string?[] names = Game1.objectData
            .Where(item => item.Value.GeodeDrops?.Exists(drop => IsSame(drop.ItemId, itemId) || drop.RandomItemId?.Exists(id => IsSame(id, itemId)) == true) == true)
            .Select(item => GetItemName(item.Key))
            .ToArray();
        return names.Length == 0 ? null : this.Make("geode", true, JoinNames(names));
    }

    private ItemSource? FindMonster(string itemId)
    {
        var monsters = new List<(string Name, double Chance)>();
        foreach (string data in DataLoader.Monsters(Game1.content).Values)
        {
            string[] fields = data.Split('/');
            string[] drops = fields.Length > 14 ? fields[6].Split(' ') : Array.Empty<string>();
            for (int i = 0; i + 1 < drops.Length; i += 2)
            {
                if (IsSame(drops[i], itemId) && double.TryParse(drops[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double chance) && chance >= MinDropChance)
                    monsters.Add((fields[14], chance));
            }
        }
        return monsters.Count == 0 ? null : this.Make("monster", true, JoinNames(monsters.OrderByDescending(monster => monster.Chance).Select(monster => monster.Name)));
    }

    /// <summary>"낚시: 봄, 해변"처럼 종류와 내용을 잇는다. 빈 내용은 뺀다.</summary>
    private ItemSource Make(string kind, bool isNow, params string?[] details)
    {
        string text = string.Join(", ", details.Where(detail => !string.IsNullOrEmpty(detail)));
        return new ItemSource(this.Translation.Get($"source.{kind}", new { details = text }), isNow);
    }

    private string GetSeasons(ICollection<Season>? seasons)
    {
        return seasons is null || seasons.Count is 0 or 4
            ? this.Translation.Get("source.all-seasons")
            : string.Join(", ", seasons.OrderBy(season => season).Select(season => Utility.getSeasonNameFromNumber((int)season)));
    }

    private static bool IsSeason(ICollection<Season>? seasons)
    {
        return seasons is null || seasons.Count == 0 || seasons.Contains(Game1.season);
    }

    /// <summary>글에 나온 계절. 하나도 없으면 모든 계절이다.</summary>
    private static HashSet<Season> FindSeasons(string? text)
    {
        HashSet<Season> seasons = Enum.GetValues<Season>().Where(season => text?.Contains(season.ToString(), StringComparison.OrdinalIgnoreCase) == true).ToHashSet();
        return seasons.Count > 0 ? seasons : Enum.GetValues<Season>().ToHashSet();
    }

    /// <summary>같은 이름을 빼고 몇 개만 늘어놓는다.</summary>
    private static string JoinNames(IEnumerable<string?> names)
    {
        return string.Join(", ", names.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct().Take(MaxNames));
    }

    /// <summary>장소의 이름. 이름이 없는 특별한 장소와 농장은 <c>null</c>.</summary>
    private static string? GetPlaceName(string name, LocationData location)
    {
        return location.DisplayName is null || name.StartsWith("Farm") ? null : TokenParser.ParseText(location.DisplayName);
    }

    private static string GetItemName(string itemId)
    {
        return ItemRegistry.GetDataOrErrorItem(itemId).DisplayName;
    }

    /// <summary>게임 데이터에는 앞의 <c>(O)</c>가 없기도 하다.</summary>
    private static bool IsSame(string? id, string itemId)
    {
        return id is not null && (id == itemId || $"(O){id}" == itemId);
    }
}
