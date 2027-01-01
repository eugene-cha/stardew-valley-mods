using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Pathfinding;

namespace EugeneCha.ShadowsEveryNight.Framework;

/// <summary>그림자 하나가 플레이어 한 명을 따라다니게 한다. 돌아보면 멈춰 서고, 밤이 깊을수록 가까이 온다. 호스트에서만 쓴다.</summary>
internal sealed class Follower
{
    /// <summary>이보다 멀어지면 걸어오지 않고 화면 밖에서 다시 나타난다 (칸).</summary>
    private const int LostDistance = 24;

    /// <summary>길을 찾을 때 살펴볼 칸 수. 막힌 곳에서 게임이 느려지지 않게 한다.</summary>
    private const int PathLimit = 1500;

    /// <summary>걷다가 이만큼 제자리에 있으면 무언가에 걸린 것으로 본다 (1초에 세 번 세는 단위).</summary>
    private const int UpdatesToStuck = 3;

    /// <summary>플레이어가 있던 곳과 들어온 자리. 그림자는 조금 뒤 같은 자리로 들어온다.</summary>
    private GameLocation? Place;
    private Vector2? Entrance;
    private int UpdatesToWait;

    /// <summary>걷다가 물건 모서리에 걸렸는지 알아보기 위한 값.</summary>
    private Vector2 LastPosition;
    private int StillUpdates;
    private Vector2? StuckTile;

    public Follower(NPC stranger)
    {
        this.Stranger = stranger;
    }

    public NPC Stranger { get; }

    /// <summary>1초에 세 번 호출한다.</summary>
    public void Update(Farmer target)
    {
        NPC stranger = this.Stranger;
        // 말하는 동안에는 움직이지 않는다
        if (Game1.activeClickableMenu is not null && Game1.currentSpeaker == stranger)
            return;

        GameLocation location = target.currentLocation;
        if (location != this.Place)
        {
            // 밤이 되었을 때 이미 있던 곳이면 들어온 자리를 모른다
            this.Entrance = this.Place is null ? null : target.Tile;
            this.Place = location;
            // 플레이어가 자리를 벗어난 뒤에 들어온다 (2초)
            this.UpdatesToWait = 6;
            if (location is FarmHouse home)
                this.WatchHouse(stranger, home);
        }

        if (!Night.IsOutside(location))
            return;
        if (this.UpdatesToWait > 0)
        {
            this.UpdatesToWait--;
            return;
        }

        if (stranger.currentLocation != location || Night.GetDistance(stranger, target) > LostDistance)
        {
            this.Appear(stranger, target);
            return;
        }

        float distance = Night.GetDistance(stranger, target);
        int approach = Bond.GetApproach(target);
        int wanted = Math.Max(1, GetWantedDistance() + approach);
        // 많이 가까워지면 돌아봐도 멈추지 않고 다가온다
        bool isStopped = approach > -2 && Night.IsWatching(target, stranger);
        if (approach > 0 && distance < wanted - 2)
            this.WalkAway(stranger, target, wanted);
        else if (isStopped || distance <= wanted)
        {
            Stop(stranger);
            stranger.faceGeneralDirection(target.getStandingPosition());
            this.StillUpdates = 0;
        }
        else if (distance > wanted + 1)
            this.WalkTo(stranger, target, distance, wanted);
    }

    /// <summary>밤이 깊을수록 가까이 온다.</summary>
    private static int GetWantedDistance()
    {
        return Game1.timeOfDay switch
        {
            < 2200 => 6,
            < 2400 => 4,
            _ => 2
        };
    }

    private void WalkTo(NPC stranger, Farmer target, float distance, int wanted)
    {
        stranger.speed = distance > wanted + 8 ? 6 : distance > wanted + 3 ? 4 : 2;
        Vector2 direction = Vector2.Normalize(stranger.Tile - target.Tile);
        if (FindOpenTile(target.currentLocation, target.Tile + direction * wanted, 2) is { } end)
            this.Walk(stranger, target, end);
    }

    /// <summary>밀어냈을 때 물러난다. 반대쪽이 막혔으면 옆으로 비켜 가고, 갈 곳이 없으면 화면 밖으로 사라진다.</summary>
    private void WalkAway(NPC stranger, Farmer target, int wanted)
    {
        stranger.speed = 4;
        Vector2 offset = stranger.Tile - target.Tile;
        double angle = Math.Atan2(offset.Y, offset.X);
        foreach (double turn in new[] { 0, 0.8, -0.8, 1.6, -1.6 })
        {
            var direction = new Vector2((float)Math.Cos(angle + turn), (float)Math.Sin(angle + turn));
            if (FindOpenTile(target.currentLocation, target.Tile + direction * wanted, 2) is not { } end)
                continue;
            this.Walk(stranger, target, end);
            return;
        }
        this.Appear(stranger, target);
    }

    private void Walk(NPC stranger, Farmer target, Vector2 end)
    {
        // 가던 곳이 그대로면 길을 다시 찾지 않는다
        if (this.IsStuck(stranger))
        {
            // 길은 있는데 같은 칸에서 또 걸리면(분수의 가장자리 등) 빠져나오지 못하므로 다른 자리에서 나타난다
            if (this.StuckTile == stranger.Tile)
            {
                this.StuckTile = null;
                this.Appear(stranger, target);
                return;
            }
            this.StuckTile = stranger.Tile;
            // 칸에 맞춰 서면 대개 다시 걸을 수 있다
            Stop(stranger);
            stranger.Position = stranger.Tile * Game1.tileSize;
        }
        if (stranger.controller is not null && Vector2.Distance(stranger.controller.endPoint.ToVector2(), end) < 2)
            return;

        var path = new PathFindController(stranger, target.currentLocation, end.ToPoint(), -1, null, PathLimit) { nonDestructivePathing = true };
        if (path.pathToEndPoint is null)
        {
            // 막힌 곳에 있으면 잠시 뒤 다른 자리에서 나타난다
            Stop(stranger);
            this.UpdatesToWait = 9;
            this.Appear(stranger, target);
            return;
        }
        stranger.controller = path;
    }

    private bool IsStuck(NPC stranger)
    {
        bool isStill = stranger.Position == this.LastPosition;
        this.LastPosition = stranger.Position;
        this.StillUpdates = isStill ? this.StillUpdates + 1 : 0;
        if (this.StillUpdates < UpdatesToStuck)
            return false;
        this.StillUpdates = 0;
        return true;
    }

    /// <summary>플레이어가 들어온 자리로 들어오거나, 플레이어의 등 뒤 화면 밖에서 나타난다. 마땅한 자리가 없으면 다음에 다시 찾는다.</summary>
    private void Appear(NPC stranger, Farmer target)
    {
        GameLocation location = target.currentLocation;
        Vector2? tile = stranger.currentLocation != location && this.Entrance is { } entrance && Vector2.Distance(target.Tile, entrance) >= 4
            ? FindOpenTile(location, entrance, 2)
            : null;
        for (int i = 0; i < 40 && tile is null; i++)
        {
            double angle = Game1.random.NextDouble() * Math.PI * 2;
            int distance = Game1.random.Next(10, LostDistance - 2);
            Vector2 spot = target.Tile + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * distance;
            if (IsHidden(target, spot))
                tile = FindOpenTile(location, spot, 1);
        }
        if (tile is null)
            return;

        Stop(stranger);
        Game1.warpCharacter(stranger, location, tile.Value);
        stranger.faceGeneralDirection(target.getStandingPosition());
    }

    /// <summary>호스트의 화면에 보이지 않는 자리인지. 다른 플레이어의 화면은 알 수 없어 거리만 본다.</summary>
    private static bool IsHidden(Farmer target, Vector2 tile)
    {
        return target.IsLocalPlayer
            ? !Utility.isOnScreen(tile * Game1.tileSize, Game1.tileSize)
            : Vector2.Distance(target.Tile, tile) >= 16;
    }

    /// <summary>플레이어가 집에 들어가면 집 앞에서 집을 바라본다.</summary>
    private void WatchHouse(NPC stranger, FarmHouse home)
    {
        Vector2 porch = home.getPorchStandingSpot().ToVector2();
        if (FindOpenTile(Game1.getFarm(), porch + new Vector2(Game1.random.Next(-3, 4), 6), 3) is not { } tile)
            return;

        Stop(stranger);
        Game1.warpCharacter(stranger, Game1.getFarm(), tile);
        stranger.faceDirection(Game1.up);
    }

    public static void Stop(NPC stranger)
    {
        stranger.controller = null;
        stranger.Halt();
    }

    /// <summary>가까운 칸부터 살펴 설 수 있는 칸을 찾는다.</summary>
    private static Vector2? FindOpenTile(GameLocation location, Vector2 center, int radius)
    {
        var tile = new Vector2((int)center.X, (int)center.Y);
        return Enumerable.Range(-radius, radius * 2 + 1)
            .SelectMany(x => Enumerable.Range(-radius, radius * 2 + 1).Select(y => new Vector2(x, y)))
            .OrderBy(offset => offset.LengthSquared())
            .Select(offset => tile + offset)
            .Where(spot => location.isTileOnMap(spot) && location.CanSpawnCharacterHere(spot))
            .Select(spot => (Vector2?)spot)
            .FirstOrDefault();
    }
}
