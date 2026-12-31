using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.GameData.FarmAnimals;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using StardewValley.TokenizableStrings;
using SObject = StardewValley.Object;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>모든 장소를 돌며 남은 일을 찾는다.</summary>
internal static class TaskScanner
{
    private const string TruffleId = "(O)430";

    /// <summary>농장을 먼저, 나머지는 일이 많은 순서로 돌려준다.</summary>
    public static List<LocationTasks> Scan()
    {
        var found = new List<(GameLocation Location, List<FarmTask> Tasks)>();
        Utility.ForEachLocation(location =>
        {
            List<FarmTask> tasks = GetTasks(location);
            if (tasks.Count > 0)
                found.Add((location, tasks));
            return true;
        });

        // 헛간처럼 이름이 같은 건물은 번호를 붙여 구분한다
        List<string> names = found.Select(entry => GetName(entry.Location)).ToList();
        var used = new Dictionary<string, int>();
        var result = new List<(bool IsFarm, LocationTasks Tasks)>();
        for (int i = 0; i < found.Count; i++)
        {
            string name = names[i];
            if (names.Count(other => other == name) > 1)
            {
                used[name] = used.GetValueOrDefault(name) + 1;
                name = $"{name} {used[name]}";
            }
            result.Add((found[i].Location is Farm, new LocationTasks(name, found[i].Tasks)));
        }

        return result
            .OrderByDescending(entry => entry.IsFarm)
            .ThenByDescending(entry => entry.Tasks.Tasks.Sum(task => task.Count))
            .Select(entry => entry.Tasks)
            .ToList();
    }

    private static List<FarmTask> GetTasks(GameLocation location)
    {
        var counts = new Dictionary<(TaskKind Kind, string? ItemId), int>();
        void Add(TaskKind kind, string? itemId, int count = 1)
        {
            counts[(kind, itemId)] = counts.GetValueOrDefault((kind, itemId)) + count;
        }

        foreach (TerrainFeature feature in location.terrainFeatures.Values)
        {
            if (feature is HoeDirt dirt)
                CheckCrop(dirt, Add);
            else if (feature is FruitTree { fruit.Count: > 0 } tree)
                Add(TaskKind.Harvest, tree.fruit[0].QualifiedItemId, tree.fruit.Count);
        }

        foreach (SObject obj in location.objects.Values)
        {
            if (obj is IndoorPot pot)
            {
                if (pot.hoeDirt.Value is { } potDirt)
                    CheckCrop(potDirt, Add);
            }
            else if (obj.readyForHarvest.Value && obj.heldObject.Value is { } output)
                Add(obj.IsTapper() ? TaskKind.Sap : TaskKind.Machine, output.QualifiedItemId, output.Stack);
            else if (obj.isSpawnedObject.Value && (location is AnimalHouse or StardewValley.Locations.FarmCave || obj.QualifiedItemId == TruffleId))
                Add(TaskKind.Pickup, obj.QualifiedItemId, obj.Stack);
        }

        foreach (Building building in location.buildings)
        {
            if (building is FishPond pond && pond.output.Value is { } output)
                Add(TaskKind.Machine, output.QualifiedItemId, output.Stack);
        }

        foreach (FarmAnimal animal in location.animals.Values)
        {
            // 자동 쓰다듬기 기계가 돌본 동물은 뺀다
            if (!animal.wasPet.Value && !animal.wasAutoPet.Value)
                Add(TaskKind.Pet, null);
            if (animal.currentProduce.Value is { } produce && !animal.isBaby() && animal.GetHarvestType() == FarmAnimalHarvestType.HarvestWithTool)
                Add(TaskKind.Animal, ItemRegistry.GetDataOrErrorItem(produce).QualifiedItemId);
        }

        return counts
            .Select(entry => new FarmTask(entry.Key.Kind, entry.Key.ItemId, entry.Value))
            .OrderBy(task => task.Kind)
            .ThenByDescending(task => task.Count)
            .ToList();
    }

    private static void CheckCrop(HoeDirt dirt, Action<TaskKind, string?, int> add)
    {
        if (dirt.crop is not { } crop || crop.dead.Value || crop.indexOfHarvest.Value is not { } harvest)
            return;

        string itemId = ItemRegistry.GetDataOrErrorItem(harvest).QualifiedItemId;
        if (dirt.readyForHarvest())
            add(TaskKind.Harvest, itemId, 1);
        else if (dirt.state.Value == HoeDirt.dry && !(dirt.hasPaddyCrop() && dirt.paddyWaterCheck()))
            add(TaskKind.Water, itemId, 1);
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
