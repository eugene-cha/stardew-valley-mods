using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace EugeneCha.PelicanPhone.Framework;

/// <summary>친구에게 사진을 달라는 말.</summary>
public sealed class PhotoRequest
{
    public string File { get; set; } = "";
}

/// <summary>나눠 보내는 사진의 한 조각.</summary>
public sealed class PhotoPart
{
    public string File { get; set; } = "";
    public int Index { get; set; }
    public int Count { get; set; }

    /// <summary>Base64로 바꾼 파일의 일부.</summary>
    public string Data { get; set; } = "";
}

/// <summary>멀티플레이에서 친구가 카메라로 찍은 그림을 받아 온다. 없는 그림만 한 번씩 부탁한다.</summary>
internal sealed class PhotoSharing
{
    /// <summary>한 번에 보내는 글자 수. 게임의 다른 소식이 밀리지 않게 나눠 보낸다.</summary>
    private const int PartLength = 40_000;

    private const int MaxParts = 250;

    /// <summary>몇 틱마다 한 조각을 보낼지.</summary>
    private const int TicksPerPart = 6;

    private readonly string ModId;
    private readonly IMultiplayerHelper Multiplayer;

    /// <summary>부탁한 사진과 지금까지 받은 조각.</summary>
    private readonly PerScreen<Dictionary<string, string?[]>> Requested = new(() => new());

    private readonly PerScreen<Queue<(PhotoPart Part, long PlayerId)>> Outbox = new(() => new());

    public PhotoSharing(string modId, IMultiplayerHelper multiplayer, IModEvents events)
    {
        this.ModId = modId;
        this.Multiplayer = multiplayer;
        events.Multiplayer.ModMessageReceived += this.OnMessageReceived;
        events.GameLoop.UpdateTicked += this.OnUpdateTicked;
        // 보내던 친구가 나갔거나 사진을 가진 친구가 새로 왔을 수 있으니 다시 부탁한다
        events.Multiplayer.PeerConnected += (_, _) => this.Requested.Value.Clear();
        events.GameLoop.DayStarted += (_, _) => this.Requested.Value.Clear();
    }

    /// <summary>그림이 이 컴퓨터에 없으면 받아 온다. 찍은 친구가 없으면 그 사진을 이미 받은 다른 친구에게 부탁한다.</summary>
    /// <param name="playerId">사진을 찍은 친구.</param>
    public void Fetch(Photo photo, long playerId)
    {
        if (photo.File is not { } file || !IsPhotoName(file) || PhotoFiles.Exists(file) || this.Requested.Value.ContainsKey(file))
            return;
        if (PhotoFiles.Read(file, playerId) is { } png)
        {
            PhotoFiles.Write(file, png);
            return;
        }

        long[] friends = this.Multiplayer.GetConnectedPlayers().Where(peer => peer.GetMod(this.ModId) is not null).Select(peer => peer.PlayerID).ToArray();
        if (friends.Contains(playerId))
            friends = new[] { playerId };
        if (friends.Length == 0)
            return;
        this.Requested.Value[file] = Array.Empty<string?>();
        this.Multiplayer.SendMessage(new PhotoRequest { File = file }, nameof(PhotoRequest), new[] { this.ModId }, friends);
    }

    private void OnMessageReceived(object? sender, ModMessageReceivedEventArgs e)
    {
        if (e.FromModID != this.ModId)
            return;
        if (e.Type == nameof(PhotoRequest))
            this.Send(e.ReadAs<PhotoRequest>().File, e.FromPlayerID);
        else if (e.Type == nameof(PhotoPart))
            this.Receive(e.ReadAs<PhotoPart>());
    }

    private void Send(string file, long playerId)
    {
        if (!IsPhotoName(file) || PhotoFiles.Read(file, Game1.player.UniqueMultiplayerID) is not { } png)
            return;
        string[] parts = Convert.ToBase64String(png).Chunk(PartLength).Select(part => new string(part)).ToArray();
        if (parts.Length > MaxParts)
            return;
        for (int i = 0; i < parts.Length; i++)
            this.Outbox.Value.Enqueue((new PhotoPart { File = file, Index = i, Count = parts.Length, Data = parts[i] }, playerId));
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (!e.IsMultipleOf(TicksPerPart) || !this.Outbox.Value.TryDequeue(out (PhotoPart Part, long PlayerId) next))
            return;
        this.Multiplayer.SendMessage(next.Part, nameof(PhotoPart), new[] { this.ModId }, new[] { next.PlayerId });
    }

    /// <summary>부탁한 사진만 받는다. 조각이 다 모이면 파일로 남긴다.</summary>
    private void Receive(PhotoPart part)
    {
        if (!this.Requested.Value.TryGetValue(part.File, out string?[]? parts) || part.Count is < 1 or > MaxParts)
            return;
        if (parts.Length == 0)
            this.Requested.Value[part.File] = parts = new string?[part.Count];
        if (parts.Length != part.Count || part.Index < 0 || part.Index >= parts.Length)
            return;

        parts[part.Index] = part.Data;
        if (parts.Contains(null))
            return;
        var png = new byte[parts.Sum(data => data!.Length)];
        if (Convert.TryFromBase64String(string.Concat(parts), png, out int length))
            PhotoFiles.Write(part.File, png[..length]);
        this.Requested.Value.Remove(part.File);
    }

    /// <summary>친구가 보낸 이름으로 다른 폴더의 파일을 건드리지 못하게 한다.</summary>
    private static bool IsPhotoName(string file)
    {
        return Regex.IsMatch(file, @"^\d+-[0-9a-f]{32}\.png$");
    }
}
