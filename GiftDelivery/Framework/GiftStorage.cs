using System.Text.Json;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Inventories;

namespace EugeneCha.GiftDelivery.Framework;

/// <summary>배송 기록과 물건을 게임 세이브에 보관한다.</summary>
/// <remarks>기록은 플레이어의 <c>modData</c>에, 물건은 게임의 전역 인벤토리에 넣는다. 그래서 품질 같은 아이템 정보가 그대로 저장된다.</remarks>
internal sealed class GiftStorage
{
    private readonly string StateKey;
    private readonly string ParcelKey;
    private readonly IMonitor Monitor;

    public GiftStorage(string modId, IMonitor monitor)
    {
        this.StateKey = $"{modId}/State";
        this.ParcelKey = $"{modId}/ParcelId";
        this.Monitor = monitor;
    }

    public PlayerState Load(Farmer player)
    {
        if (!player.modData.TryGetValue(this.StateKey, out string json))
            return new PlayerState();

        try
        {
            return JsonSerializer.Deserialize<PlayerState>(json) ?? new PlayerState();
        }
        catch (JsonException ex)
        {
            this.Monitor.LogOnce($"Can't read the gift data for {player.Name}, so it was reset.\n{ex}", LogLevel.Error);
            return new PlayerState();
        }
    }

    public void Save(Farmer player, PlayerState state)
    {
        player.modData[this.StateKey] = JsonSerializer.Serialize(state);
    }

    public void StoreItem(Farmer player, string parcelId, Item item)
    {
        item.modData[this.ParcelKey] = parcelId;
        this.GetInventory(player).Add(item);
    }

    public Item? GetItem(Farmer player, string parcelId)
    {
        return this.GetInventory(player).FirstOrDefault(item =>
            item is not null
            && item.modData.TryGetValue(this.ParcelKey, out string id)
            && id == parcelId
        );
    }

    /// <summary>물건을 보관함에서 꺼낸다. 다른 아이템과 다시 겹칠 수 있도록 표시도 지운다.</summary>
    public Item? TakeItem(Farmer player, string parcelId)
    {
        Item? item = this.GetItem(player, parcelId);
        if (item is not null)
        {
            Inventory inventory = this.GetInventory(player);
            inventory.Remove(item);
            inventory.RemoveEmptySlots();
            item.modData.Remove(this.ParcelKey);
        }
        return item;
    }

    private Inventory GetInventory(Farmer player)
    {
        return player.team.GetOrCreateGlobalInventory($"{this.ParcelKey}/{player.UniqueMultiplayerID}");
    }
}
