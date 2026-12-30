using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Objects;
using StardewValley.TokenizableStrings;
using SObject = StardewValley.Object;

namespace EugeneCha.PelicanPhoneErrands.Framework;

/// <summary>물건을 넣어둔 상자나 냉장고.</summary>
internal sealed class Storage
{
    private readonly GameLocation Location;
    private readonly Chest Chest;

    private Storage(GameLocation location, Chest chest)
    {
        this.Location = location;
        this.Chest = chest;
    }

    /// <summary>모든 장소의 상자와 냉장고. 지금 있는 장소부터 나온다.</summary>
    public static List<Storage> GetAll()
    {
        var storages = new List<Storage>();
        Utility.ForEachLocation(location =>
        {
            if (location.GetFridge(onlyUnlocked: true) is { } fridge)
                storages.Add(new Storage(location, fridge));
            foreach (SObject obj in location.objects.Values)
            {
                // 출하함에 넣은 물건은 팔 것이라 뺀다
                if (obj is Chest chest && chest.playerChest.Value && chest.SpecialChestType != Chest.SpecialChestTypes.MiniShippingBin)
                    storages.Add(new Storage(location, chest));
            }
            return true;
        });
        return storages.OrderByDescending(storage => storage.Location == Game1.currentLocation).ToList();
    }

    public bool Contains(Func<Item, bool> isMatch)
    {
        return this.Chest.GetItemsForPlayer().Any(item => item is not null && isMatch(item));
    }

    /// <summary>어디의 어떤 상자인지 알려주는 말. 칠한 상자는 색도 알려준다.</summary>
    public string Describe(ITranslationHelper translation)
    {
        // 집은 이름이 농장과 같아서 따로 부른다
        string place = this.Location is FarmHouse ? translation.Get("storage.house") : GetName(this.Location);
        if (this.Chest.fridge.Value)
            return translation.Get("storage.fridge", new { place });

        int color = DiscreteColorPicker.getSelectionFromColor(this.Chest.playerChoiceColor.Value);
        return color > 0
            ? translation.Get("storage.color-chest", new { place, color = translation.Get($"color.{color}").ToString() })
            : translation.Get("storage.chest", new { place });
    }

    private static string GetName(GameLocation location)
    {
        string? building = location.ParentBuilding?.GetData()?.Name;
        string? name = building is not null
            ? TokenParser.ParseText(building)
            : location.GetDisplayName();
        return string.IsNullOrWhiteSpace(name) ? location.Name : name;
    }
}
