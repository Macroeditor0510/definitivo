namespace VZXESP;

// Exact ARM64 1.132.1 training collections, distinct from Match.Entities.
internal sealed class TrainingTargets(IMemory memory)
{
    private readonly Dictionary<ulong, string> typeNames = [];

    public void Reset() => typeNames.Clear();

    private string TypeName(ulong klass)
    {
        if (typeNames.TryGetValue(klass, out string? cached))
            return cached;
        if (!memory.Read(klass + 0x10, out ulong text) || text < 0x10000 || text >= 0x800000000000)
            return "";
        var name = new System.Text.StringBuilder();
        for (ulong n = 0; n < 128; n++)
        {
            if (!memory.Read(text + n, out byte value))
                return "";
            if (value == 0)
            {
                string result = name.ToString();
                if (result.Length > 0)
                    typeNames[klass] = result;
                return result;
            }
            if (value < 32 || value > 126)
                return "";
            name.Append((char)value);
        }
        return "";
    }

    private IEnumerable<string> Hierarchy(ulong instance)
    {
        if (!memory.Read(instance, out ulong klass))
            yield break;
        for (int depth = 0; depth < 16 && MemoryExtensions.IsPointer(klass); depth++)
        {
            yield return TypeName(klass);
            if (!memory.Read(klass + 0x58, out klass))
                yield break;
        }
    }

    public IEnumerable<ulong> Enumerate(ulong game)
    {
        ulong[] fields = [];
        foreach (string type in Hierarchy(game))
        {
            if (type == "MNDPBJMLABJ")
            {
                fields = [0x468, 0x478];
                break;
            }
            if (type == "CKDMNJAIPGD")
            {
                fields = [0x278, 0x288];
                break;
            }
        }
        var seen = new HashSet<ulong>();
        foreach (ulong field in fields)
        {
            if (!memory.Read(game + field, out ulong list) || !MemoryExtensions.IsPointer(list)
                || !memory.Read(list + 0x10, out ulong items) || !MemoryExtensions.IsPointer(items)
                || !memory.Read(list + 0x18, out int count) || count < 0 || count > 256
                || !memory.Read(items + 0x18, out ulong capacity) || capacity < (ulong)count || capacity > 1024)
                continue;
            for (int i = 0; i < count; i++)
            {
                if (!memory.Read(items + 0x20 + (ulong)i * 8, out ulong entity) || !MemoryExtensions.IsPointer(entity)
                    || !seen.Add(entity))
                    continue;
                if (Hierarchy(entity).Any(type => type is "Player_TrainingHumanTarget" or "Player_TrainingHumanTarget_Stand"))
                    yield return entity;
            }
        }
    }
}
