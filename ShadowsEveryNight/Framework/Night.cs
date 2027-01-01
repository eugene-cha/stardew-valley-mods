using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Extensions;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>오늘 밤 그림자가 나올 수 있는지와, 플레이어와 그림자 사이의 거리를 알려준다.</summary>
internal sealed class Night
{
    /// <summary>원본 모드에서 정한 주민 이름.</summary>
    private const string StrangerName = "Shadow";

    private const string OwnerKey = "EugeneCha.ShadowsEveryNight/Owner";

    /// <summary>플레이어가 바라보면 멈추는 거리 (칸).</summary>
    private const int SightDistance = 12;

    private readonly ModConfig Config;

    public Night(ModConfig config)
    {
        this.Config = config;
    }

    public static bool IsStranger(NPC? npc)
    {
        return npc?.Name == StrangerName;
    }

    public static NPC? GetStranger()
    {
        return Game1.getCharacterFromName(StrangerName);
    }

    /// <summary>이 그림자가 따라다니는 플레이어를 적어 둔다. 주민의 <c>modData</c>는 멀티플레이에서도 전해진다.</summary>
    public static void SetOwner(NPC stranger, Farmer farmer)
    {
        stranger.modData[OwnerKey] = farmer.UniqueMultiplayerID.ToString();
    }

    /// <summary>다시 모두와 이야기하게 한다.</summary>
    public static void ClearOwner(NPC stranger)
    {
        stranger.modData.Remove(OwnerKey);
    }

    /// <summary>이 화면의 플레이어가 있는 곳에 온 자기 그림자. 원본의 자리에 있는 그림자는 누구의 것도 아니어서 모두와 이야기한다.</summary>
    public static NPC? GetMine(GameLocation? location)
    {
        List<NPC> strangers = location?.characters.Where(IsStranger).ToList() ?? new();
        return strangers.Find(stranger => stranger.modData.TryGetValue(OwnerKey, out string? owner) && owner == Game1.player.UniqueMultiplayerID.ToString())
            ?? strangers.Find(stranger => !stranger.modData.ContainsKey(OwnerKey));
    }

    /// <summary>밤이고, 이벤트나 축제 중이 아닌지.</summary>
    public bool IsActive()
    {
        return Game1.timeOfDay >= this.Config.StartTime && !Game1.eventUp && !Game1.isFestival();
    }

    public bool RollLetter(Random random)
    {
        return random.Next(100) < this.Config.LetterChance;
    }

    /// <summary>원본 모드의 설정이 그림자를 막고 있는지. 원본은 막을 때 일정을 지우거나 모두 집에 머물게 한다.</summary>
    public static bool IsKeptAway(NPC stranger)
    {
        return !stranger.hasMasterScheduleEntry("spring_2") || stranger.getMasterScheduleEntry("spring_2") == "GOTO spring";
    }

    /// <summary>원본 모드에서 그림자가 나오는 날인지. 이런 날에는 원본의 자리와 자세를 먼저 보여준다.</summary>
    public static bool HasOwnPlan(NPC stranger)
    {
        return stranger.hasMasterScheduleEntry($"{Game1.currentSeason}_{Game1.dayOfMonth}");
    }

    /// <summary>그림자가 따라갈 수 있는 바깥인지. 진저 섬에는 원본에서도 가지 않는다.</summary>
    public static bool IsOutside(GameLocation? location)
    {
        return location is { IsOutdoors: true, IsTemporary: false } && !location.InIslandContext();
    }

    public static float GetDistance(Character a, Character b)
    {
        return Vector2.Distance(a.Tile, b.Tile);
    }

    /// <summary>플레이어가 그림자 쪽을 보고 있는지.</summary>
    public static bool IsWatching(Farmer farmer, NPC stranger)
    {
        Vector2 offset = stranger.Tile - farmer.Tile;
        if (offset.Length() > SightDistance)
            return false;
        return farmer.FacingDirection switch
        {
            Game1.up => -offset.Y >= Math.Abs(offset.X),
            Game1.right => offset.X >= Math.Abs(offset.Y),
            Game1.down => offset.Y >= Math.Abs(offset.X),
            _ => -offset.X >= Math.Abs(offset.Y)
        };
    }
}
