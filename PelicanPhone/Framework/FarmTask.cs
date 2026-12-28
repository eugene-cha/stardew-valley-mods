namespace EugeneCha.PelicanPhone.Framework;

/// <summary>할 일의 종류. 목록에 나오는 순서이기도 하다.</summary>
internal enum TaskKind
{
    Harvest,
    Water,
    Sap,
    Machine,
    Animal,
    Pet,
    Pickup
}

/// <summary>한 장소에서 같은 물건에 대해 해야 하는 일.</summary>
/// <param name="ItemId">아이콘과 이름에 쓸 물건. 동물 쓰다듬기처럼 물건이 없으면 <c>null</c>.</param>
internal sealed record FarmTask(TaskKind Kind, string? ItemId, int Count);

/// <summary>한 장소에 남은 일.</summary>
internal sealed record LocationTasks(string Name, IReadOnlyList<FarmTask> Tasks);
