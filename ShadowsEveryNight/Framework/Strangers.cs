using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>플레이어마다 그림자를 하나씩 붙인다. 호스트에게는 원본의 그림자가, 다른 플레이어에게는 밤에만 있는 똑같은 그림자가 붙는다. 호스트에서만 쓴다.</summary>
internal sealed class Strangers
{
    /// <summary>원본의 자리에서 기다리는 그림자를 만난 것으로 보는 거리 (칸).</summary>
    private const int MeetingDistance = 8;

    /// <summary>원본의 자리에서 기다리다가 찾아 나서는 시각.</summary>
    private const int LeaveTime = 2300;

    private readonly IModHelper Helper;
    private readonly string ModId;

    private NPC? Original;
    private bool IsFree;
    private bool HasMet;
    private bool IsDayOver;

    /// <summary>플레이어의 번호와 그 플레이어를 따라가는 그림자.</summary>
    private readonly Dictionary<long, Follower> Followers = new();

    public Strangers(IModHelper helper, string modId)
    {
        this.Helper = helper;
        this.ModId = modId;
    }

    /// <summary>아침에는 게임이 원본의 그림자를 집으로 돌려보낸다. 여기서는 기억만 지운다.</summary>
    public void StartDay()
    {
        this.Followers.Clear();
        this.Original = null;
        this.IsFree = false;
        this.HasMet = false;
        this.IsDayOver = false;
    }

    /// <summary>하루가 끝나면 세이브에 남지 않게, 더 만든 그림자를 모두 없앤다.</summary>
    public void EndDay()
    {
        this.IsDayOver = true;
        foreach (long id in this.Followers.Keys.ToArray())
            this.Remove(id);
        if (this.Original is not null)
            Night.ClearOwner(this.Original);
    }

    /// <summary>1초에 세 번 호출한다.</summary>
    public void Update()
    {
        if (this.IsDayOver)
            return;
        this.Original ??= Night.GetStranger();
        if (this.Original is not { } original || Night.IsKeptAway(original))
            return;

        List<Farmer> farmers = Game1.getOnlineFarmers().Where(this.HasMod).ToList();
        if (!this.IsFree && !this.TryLeavePlan(original, farmers))
            return;

        foreach (long id in this.Followers.Keys.Except(farmers.Select(farmer => farmer.UniqueMultiplayerID)).ToArray())
            this.Remove(id);
        foreach (Farmer farmer in farmers)
        {
            if (!this.Followers.TryGetValue(farmer.UniqueMultiplayerID, out Follower? follower))
            {
                NPC stranger = farmer.UniqueMultiplayerID == Game1.player.UniqueMultiplayerID ? original : CreateCopy(original);
                Night.SetOwner(stranger, farmer);
                this.Followers[farmer.UniqueMultiplayerID] = follower = new Follower(stranger);
            }
            // 호스트가 이벤트를 보는 동안에는 끼어들지 않는다
            if (!farmer.IsLocalPlayer || !Game1.eventUp)
                follower.Update(farmer);
        }
    }

    /// <summary>이 모드가 없는 플레이어에게는 그림자의 그림과 대사가 없을 수 있어 붙이지 않는다.</summary>
    private bool HasMod(Farmer farmer)
    {
        return farmer.UniqueMultiplayerID == Game1.player.UniqueMultiplayerID
            || this.Helper.Multiplayer.GetConnectedPlayer(farmer.UniqueMultiplayerID) is { } peer && (peer.IsSplitScreen || peer.GetMod(this.ModId) is not null);
    }

    /// <summary>원본의 일정에서 벗어나게 한다. 그림자가 나오는 날에는 누군가 만났다 헤어지거나 밤이 깊은 뒤에 벗어난다.</summary>
    private bool TryLeavePlan(NPC original, List<Farmer> farmers)
    {
        if (Night.HasOwnPlan(original))
        {
            bool isNear = farmers.Any(farmer => farmer.currentLocation == original.currentLocation && Night.GetDistance(farmer, original) <= MeetingDistance);
            this.HasMet |= isNear;
            if (isNear || (!this.HasMet && Game1.timeOfDay < LeaveTime))
                return false;
        }

        // 원본의 자세(담배, 걸터앉기)를 끝내는 게임의 함수는 공개되어 있지 않다
        this.Helper.Reflection.GetMethod(original, "routeEndAnimationFinished").Invoke(new object?[] { null });
        original.DirectionsToNewLocation = null;
        Release(original);
        return this.IsFree = true;
    }

    /// <summary>일정 없이 따라다닐 수 있게 한다.</summary>
    private static void Release(NPC stranger)
    {
        stranger.ClearSchedule();
        stranger.ignoreScheduleToday = true;
        stranger.willDestroyObjectsUnderfoot = false;
        Follower.Stop(stranger);
    }

    /// <summary>똑같은 그림자를 아무도 가지 않는 원본의 집에 만든다. 곧 플레이어 가까이에 나타난다.</summary>
    private static NPC CreateCopy(NPC original)
    {
        GameLocation home = Game1.getLocationFromName(original.DefaultMap) ?? original.currentLocation;
        var sprite = new AnimatedSprite($"Characters\\{original.Name}", 0, original.Sprite.SpriteWidth, original.Sprite.SpriteHeight);
        var copy = new NPC(sprite, original.DefaultPosition, home.NameOrUniqueName, Game1.down, original.Name, false, original.Portrait) { currentLocation = home };
        home.addCharacter(copy);
        Release(copy);
        return copy;
    }

    private void Remove(long id)
    {
        this.Followers.Remove(id, out Follower? follower);
        if (follower!.Stranger != this.Original)
            follower.Stranger.currentLocation?.characters.Remove(follower.Stranger);
    }
}
