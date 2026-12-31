using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>카메라로 찍은 그림을 PNG로 보관한다. 세이브가 커지지 않게 이름만 저장한다.</summary>
/// <remarks>모드를 새로 설치해도 지워지지 않게, SMAPI가 모드의 데이터를 두는 폴더에 넣는다.</remarks>
internal static class PhotoFiles
{
    private static readonly Dictionary<string, Texture2D?> Cache = new();
    private static string Root = "";
    private static IMonitor Monitor = null!;

    /// <summary>세이브와 플레이어마다 다른 폴더.</summary>
    private static string Folder => Path.Combine(Root, $"{Game1.uniqueIDForThisGame}_{Game1.player.UniqueMultiplayerID}");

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

    /// <returns>저장한 파일 이름.</returns>
    public static string Save(Color[] pixels, int width, int height)
    {
        var texture = new Texture2D(Game1.graphics.GraphicsDevice, width, height);
        texture.SetData(pixels);

        string name = $"{Game1.Date.TotalDays}-{Guid.NewGuid():N}.png";
        Directory.CreateDirectory(Folder);
        using (FileStream stream = File.Create(Path.Combine(Folder, name)))
            texture.SaveAsPng(stream, width, height);
        Cache[name] = texture;
        return name;
    }

    /// <summary>그림을 불러온다. 파일이 없거나 읽을 수 없으면 <c>null</c>이다.</summary>
    public static Texture2D? Load(string name)
    {
        if (Cache.TryGetValue(name, out Texture2D? texture))
            return texture;

        string path = Path.Combine(Folder, name);
        try
        {
            texture = File.Exists(path) ? Texture2D.FromFile(Game1.graphics.GraphicsDevice, path) : null;
        }
        catch (Exception ex)
        {
            Monitor.Log($"Can't load the photo '{path}'.\n{ex}", LogLevel.Warn);
        }
        return Cache[name] = texture;
    }

    /// <summary>지웠거나, 저장하지 않고 끝낸 날에 찍어 더는 쓰지 않는 파일을 정리한다.</summary>
    public static void DeleteUnused(HashSet<string> usedNames)
    {
        if (!Directory.Exists(Folder))
            return;

        foreach (string path in Directory.GetFiles(Folder, "*.png"))
        {
            if (!usedNames.Contains(Path.GetFileName(path)))
                File.Delete(path);
        }
    }
}
