using System.Collections;
using System.Reflection;
using StardewModdingAPI;
using StardewValley.Quests;

namespace EugeneCha.PelicanPhoneErrands.Framework;

/// <summary>게시판에 의뢰를 여러 개 붙이는 Help Wanted Redux 모드의 의뢰를 읽는다. API가 없어 이름으로 찾는다.</summary>
internal sealed class HelpWantedBoard
{
    private const string ModId = "weizinai.HelpWanted";
    private const string Namespace = "weizinai.StardewValleyMod.HelpWanted";

    /// <summary>오늘 만든 의뢰. 게시판을 열면 <see cref="Notes"/>로 옮겨진다.</summary>
    private readonly IList Quests;

    /// <summary>게시판에 붙은 쪽지.</summary>
    private readonly IList Notes;

    private HelpWantedBoard(IList quests, IList notes)
    {
        this.Quests = quests;
        this.Notes = notes;
    }

    /// <summary>모드가 없거나 구조가 달라졌으면 <c>null</c>.</summary>
    public static HelpWantedBoard? TryConnect(IModRegistry registry, IMonitor monitor)
    {
        if (!registry.IsLoaded(ModId))
            return null;

        try
        {
            const BindingFlags anyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
            Type manager = FindType("Manager.VanillaQuestManager");
            Type board = FindType("Menu.BaseQuestBoard");

            object instance = manager.GetProperty("Instance", anyStatic)!.GetValue(null)!;
            var quests = (IList)GetMember(instance, "QuestList");
            var notes = (IDictionary)board.GetField("AllQuestNotes", anyStatic)!.GetValue(null)!;
            object townBoard = Enum.Parse(notes.GetType().GetGenericArguments()[0], "Vanilla");
            return new HelpWantedBoard(quests, (IList)notes[townBoard]!);
        }
        catch (Exception ex)
        {
            monitor.Log($"Could not read the requests of Help Wanted Redux. The phone will not show new requests.\n{ex}", LogLevel.Warn);
            return null;
        }
    }

    public List<Quest> GetQuests()
    {
        return this.Notes.Cast<object>().Select(note => GetMember(note, "QuestModel"))
            .Concat(this.Quests.Cast<object>())
            .Select(GetQuest)
            .ToList();
    }

    /// <summary>받은 의뢰를 게시판에서 뗀다.</summary>
    public void Remove(Quest quest)
    {
        RemoveFrom(this.Quests, model => GetQuest(model) == quest);
        RemoveFrom(this.Notes, note => GetQuest(GetMember(note, "QuestModel")) == quest);
    }

    private static Type FindType(string name)
    {
        return AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType($"{Namespace}.{name}"))
            .First(type => type is not null)!;
    }

    private static void RemoveFrom(IList list, Func<object, bool> isMatch)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (isMatch(list[i]!))
                list.RemoveAt(i);
        }
    }

    private static Quest GetQuest(object model)
    {
        return (Quest)GetMember(model, "Quest");
    }

    private static object GetMember(object owner, string name)
    {
        Type type = owner.GetType();
        return (type.GetProperty(name)?.GetValue(owner) ?? type.GetField(name)?.GetValue(owner))!;
    }
}
