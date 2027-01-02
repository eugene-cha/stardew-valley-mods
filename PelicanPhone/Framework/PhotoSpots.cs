using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Pathfinding;
using xTile.Layers;
using xTile.Tiles;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>사진을 찍을 곳을 고른다.</summary>
internal static class PhotoSpots
{
    /// <summary>작은 사진에 나오는 칸 수의 절반.</summary>
    private const int HalfWidth = 4;
    private const int HalfHeight = 3;

    /// <summary>한 장소에서 살펴볼 자리의 수.</summary>
    private const int Tries = 60;

    /// <summary>일정대로 서 있는 자리 대신 근처의 다른 자리에서 찍을 확률.</summary>
    private const int OtherSpotChance = 40;

    /// <summary>주민이 있는 곳에서 찍을 수 없을 때 가는 곳.</summary>
    private static readonly string[] Outings = { "Town", "Beach", "Forest", "Mountain" };

    /// <summary>그 시각에 주민이 있을 곳. 일정을 모르면 지금 있는 곳이다.</summary>
    public static PhotoPlace? Find(NPC npc, int time)
    {
        (string? location, Point tile) = GetPosition(npc, time);
        if (location is not null)
        {
            if (Game1.random.Next(100) >= OtherSpotChance && Create(location, tile, time) is { } place)
                return place;
            if (FindIn(location, time) is { } other)
                return other;
        }
        return FindIn(Outings[Game1.random.Next(Outings.Length)], time);
    }

    public static PhotoPlace? FindHome(NPC npc, int time)
    {
        return FindIn(npc.DefaultMap, time);
    }

    /// <summary>한 장소에서 볼거리가 많은 자리를 찾는다. 모드가 지도를 바꿔도 되도록 그때그때 살펴본다.</summary>
    public static PhotoPlace? FindIn(string? locationName, int time)
    {
        if (GetLocation(locationName) is not { } location)
            return null;

        Layer back = location.Map.GetLayer("Back");
        PhotoPlace? best = null;
        int bestScore = 0;
        // 지도를 크게 바꾼 모드는 빈 곳이 많아, 하나도 못 찾았으면 더 찾아본다
        for (int i = 0; i < Tries || (best is null && i < Tries * 20); i++)
        {
            var tile = new Point(Game1.random.Next(back.LayerWidth), Game1.random.Next(back.LayerHeight));
            if (!CanStand(location, tile))
                continue;
            int score = GetScore(location, tile);
            if (score == 0)
                continue;
            score += Game1.random.Next(10);
            if (score > bestScore)
                (best, bestScore) = (Create(location, tile, time), score);
        }
        return best;
    }

    private static PhotoPlace? Create(string locationName, Point tile, int time)
    {
        return GetLocation(locationName) is { } location && GetScore(location, tile) > 0 ? Create(location, tile, time) : null;
    }

    private static PhotoPlace Create(GameLocation location, Point tile, int time)
    {
        return new PhotoPlace
        {
            Location = location.NameOrUniqueName,
            X = tile.X,
            Y = tile.Y,
            Time = time,
            Season = location.GetSeason(),
            IsRaining = location.IsRainingHere(),
            IsSnowing = location.IsSnowingHere() && location.GetSeason() == Season.Winter
        };
    }

    /// <summary>농장과 농가는 가구와 건물이 지도에 없어 텅 비어 보이므로 찍지 않는다.</summary>
    private static GameLocation? GetLocation(string? name)
    {
        if (name is null or "Farm" or "FarmHouse" || name.StartsWith("Cabin"))
            return null;
        return Game1.getLocationFromName(name) is { } location && location.Map?.GetLayer("Back") is not null ? location : null;
    }

    private static (string? Location, Point Tile) GetPosition(NPC npc, int time)
    {
        if (npc.Schedule is { Count: > 0 } schedule)
        {
            SchedulePathDescription? stop = schedule.Where(entry => entry.Key <= time).OrderByDescending(entry => entry.Key).Select(entry => entry.Value).FirstOrDefault();
            return stop is null ? (npc.DefaultMap, (npc.DefaultPosition / 64).ToPoint()) : (stop.targetLocationName, stop.targetTile);
        }
        return (npc.currentLocation?.NameOrUniqueName, npc.TilePoint);
    }

    /// <summary>주민이 설 수 있고 지붕이나 나무에 가려지지 않는 자리인지.</summary>
    private static bool CanStand(GameLocation location, Point tile)
    {
        if (location.Map.GetLayer("Back").Tiles[tile.X, tile.Y] is null || !location.isTilePassable(tile.ToVector2()) || location.isWaterTile(tile.X, tile.Y))
            return false;
        return GetTiles(location, new Rectangle(tile.X, tile.Y - 1, 1, 2)).All(entry => entry.Layer is not ("Front" or "AlwaysFront"));
    }

    /// <summary>사진에 나올 그림 조각의 종류. 물가면 더하고, 빈 곳이 많거나 너무 단조로우면 0이다.</summary>
    private static int GetScore(GameLocation location, Point tile)
    {
        var frame = new Rectangle(tile.X - HalfWidth, tile.Y - HalfHeight, HalfWidth * 2 + 1, HalfHeight * 2 + 1);
        var tiles = GetTiles(location, frame).ToList();
        int filled = tiles.Count(entry => entry.Layer == "Back");
        int kinds = tiles.Select(entry => (entry.Tile.TileSheet, entry.Tile.TileIndex)).Distinct().Count();
        if (filled < frame.Width * frame.Height / 2 || kinds < 12)
            return 0;

        bool hasWater = false;
        for (int x = frame.X; x < frame.Right && !hasWater; x++)
            hasWater = location.isWaterTile(x, frame.Y) || location.isWaterTile(x, frame.Bottom - 1);
        return hasWater ? kinds + 12 : kinds;
    }

    private static IEnumerable<(string Layer, Tile Tile)> GetTiles(GameLocation location, Rectangle area)
    {
        foreach (Layer layer in location.Map.Layers.Where(layer => layer.Id != "Paths"))
        {
            for (int y = Math.Max(0, area.Y); y < Math.Min(area.Bottom, layer.LayerHeight); y++)
            {
                for (int x = Math.Max(0, area.X); x < Math.Min(area.Right, layer.LayerWidth); x++)
                {
                    if (layer.Tiles[x, y] is { } tile)
                        yield return (PhotoPlace.GetName(layer), tile);
                }
            }
        }
    }
}
