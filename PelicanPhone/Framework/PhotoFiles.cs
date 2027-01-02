using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>카메라로 찍은 그림을 PNG로 보관한다. 세이브가 커지지 않게 이름만 저장한다.</summary>
/// <remarks>모드를 새로 설치해도 지워지지 않게, SMAPI가 모드의 데이터를 두는 폴더에 넣는다.</remarks>
internal static class PhotoFiles
{
    /// <summary>메모리에 둘 그림의 수. 한 화면에 보이는 수보다 넉넉해야 한다.</summary>
    private const int MaxCached = 40;

    /// <summary>최근에 본 그림. 오래 안 본 것이 앞에 온다.</summary>
    private static readonly List<(string Name, Texture2D? Texture)> Cache = new();
    private static string Root = "";
    private static IMonitor Monitor = null!;

    /// <summary>세이브와 플레이어마다 다른 폴더.</summary>
    private static string Folder => GetFolder(Game1.player.UniqueMultiplayerID);

    private static string GetFolder(long playerId)
    {
        return Path.Combine(Root, $"{Game1.uniqueIDForThisGame}_{playerId}");
    }

    /// <param name="dataFolder">사진을 보관할 폴더.</param>
    /// <param name="oldFolder">0.19까지 사진을 보관한 폴더. 남아 있으면 옮긴다.</param>
    public static void Initialize(string dataFolder, string oldFolder, IMonitor monitor)
    {
        Root = dataFolder;
        Monitor = monitor;
        if (Directory.Exists(oldFolder))
            MoveOldPhotos(oldFolder);
    }

    /// <summary>옛 폴더의 사진을 옮긴다. 다른 드라이브로도 옮길 수 있게 복사한 뒤 지운다.</summary>
    private static void MoveOldPhotos(string oldFolder)
    {
        try
        {
            foreach (string path in Directory.GetFiles(oldFolder, "*.png", SearchOption.AllDirectories))
            {
                string newPath = Path.Combine(Root, Path.GetRelativePath(oldFolder, path));
                Directory.CreateDirectory(Path.GetDirectoryName(newPath)!);
                File.Copy(path, newPath, overwrite: true);
            }
            Directory.Delete(oldFolder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Monitor.Log($"Can't move the photos from '{oldFolder}' to '{Root}'.\n{ex}", LogLevel.Warn);
        }
    }

    /// <returns>저장한 파일 이름. 저장 공간이 없거나 폴더에 쓸 수 없으면 <c>null</c>.</returns>
    public static string? Save(Color[] pixels, int width, int height)
    {
        var texture = new Texture2D(Game1.graphics.GraphicsDevice, width, height);
        texture.SetData(pixels);

        string name = $"{Game1.Date.TotalDays}-{Guid.NewGuid():N}.png";
        try
        {
            Directory.CreateDirectory(Folder);
            using FileStream stream = File.Create(Path.Combine(Folder, name));
            texture.SaveAsPng(stream, width, height);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            texture.Dispose();
            Monitor.Log($"Can't save the photo to '{Folder}'.\n{ex}", LogLevel.Warn);
            return null;
        }
        AddToCache(name, texture);
        return name;
    }

    /// <summary>그림을 불러온다. 파일이 없거나 읽을 수 없으면 <c>null</c>이다.</summary>
    public static Texture2D? Load(string name)
    {
        int index = Cache.FindIndex(entry => entry.Name == name);
        if (index >= 0)
        {
            (string Name, Texture2D? Texture) entry = Cache[index];
            Cache.RemoveAt(index);
            Cache.Add(entry);
            return entry.Texture;
        }

        Texture2D? texture = null;
        string path = Path.Combine(Folder, name);
        try
        {
            texture = File.Exists(path) ? Texture2D.FromFile(Game1.graphics.GraphicsDevice, path) : null;
        }
        catch (Exception ex)
        {
            Monitor.Log($"Can't load the photo '{path}'.\n{ex}", LogLevel.Warn);
        }
        AddToCache(name, texture);
        return texture;
    }

    public static bool Exists(string name)
    {
        return File.Exists(Path.Combine(Folder, name));
    }

    /// <summary>친구에게 보낼 파일의 내용. 없거나 읽을 수 없으면 <c>null</c>이다.</summary>
    /// <param name="playerId">사진을 가진 플레이어. 분할 화면의 친구는 같은 컴퓨터에 사진이 있다.</param>
    public static byte[]? Read(string name, long playerId)
    {
        string path = Path.Combine(GetFolder(playerId), name);
        try
        {
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Monitor.Log($"Can't read the photo '{path}'.\n{ex}", LogLevel.Warn);
            return null;
        }
    }

    /// <summary>친구에게 받은 사진을 보관한다. 쓰지 않게 되면 내 사진처럼 아침에 지운다.</summary>
    public static void Write(string name, byte[] png)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name), png);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Monitor.Log($"Can't save the photo from a friend to '{Folder}'.\n{ex}", LogLevel.Warn);
        }
        // 없다고 기억해 둔 것을 잊어야 다시 읽는다
        Cache.RemoveAll(entry => entry.Name == name && entry.Texture is null);
    }

    /// <summary>그림이 너무 많아지면 가장 오래 안 본 것을 메모리에서 내린다. 파일은 그대로 있다.</summary>
    private static void AddToCache(string name, Texture2D? texture)
    {
        Cache.Add((name, texture));
        if (Cache.Count <= MaxCached)
            return;
        Cache[0].Texture?.Dispose();
        Cache.RemoveAt(0);
    }

    /// <summary>지웠거나, 저장하지 않고 끝낸 날에 찍어 더는 쓰지 않는 파일을 정리한다.</summary>
    public static void DeleteUnused(HashSet<string> usedNames)
    {
        if (!Directory.Exists(Folder))
            return;

        foreach (string path in Directory.GetFiles(Folder, "*.png"))
        {
            if (usedNames.Contains(Path.GetFileName(path)))
                continue;
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 다른 프로그램이 열고 있으면 다음 날 아침에 다시 지운다
                Monitor.Log($"Can't delete the photo '{path}'.\n{ex}", LogLevel.Trace);
            }
        }
    }
}
