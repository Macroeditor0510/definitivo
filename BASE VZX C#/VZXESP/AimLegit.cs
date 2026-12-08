namespace VZXESP;

internal sealed class AimLegit(IMemory memory)
{
    private sealed record Patch(ulong Class, ulong Root, ulong Original, ulong Applied);
    private readonly Dictionary<ulong, Patch> patches = [];
    private readonly HashSet<ulong> validatedClasses = [];
    private ulong match, context;
    private AimRegion region;

    private (ulong Offset, uint Token, string? Name) Source => region switch
    {
        AimRegion.Head => (GameOffsets.Head, 0, "GBKFHDFCPMD"),
        AimRegion.Neck => (GameOffsets.Neck, 0, "FFFPCADFFGA"),
        AimRegion.RightShoulder => (GameOffsets.RightShoulder, 0, "FOELKAHABCD"),
        _ => (GameOffsets.LegitSource, GameOffsets.SourceToken, null)
    };

    private bool FieldName(ulong entry, string expected)
    {
        // Metadata strings are byte arrays and do not require eight-byte alignment.
        if (!memory.Read(entry, out ulong text) || text < 0x10000 || text >= 0x800000000000)
            return false;
        for (int i = 0; i <= expected.Length; i++)
        {
            if (!memory.Read(text + (ulong)i, out byte value)
                || value != (i == expected.Length ? 0 : (byte)expected[i]))
                return false;
        }
        return true;
    }
    public int ActiveCount
    {
        get; private set;
    }

    public int PendingRestorations => patches.Count;
    public int Failures
    {
        get; private set;
    }

    private bool Pointer(ulong address, out ulong value) => memory.Read(address, out value) && MemoryExtensions.IsPointer(value);
    private bool Node(ulong value) => MemoryExtensions.IsPointer(value) && Pointer(value + 0x10, out var transform) && Pointer(transform + 0x10, out _);

    private bool Field(ulong klass, uint offset, uint token, string? name = null)
    {
        for (int depth = 0; MemoryExtensions.IsPointer(klass) && depth < 24; ++depth)
        {
            if (!memory.Read(klass + 0x80, out ulong fields))
                return false;
            for (uint i = 0; MemoryExtensions.IsPointer(fields) && i < 4096; ++i)
            {
                ulong entry = fields + i * 0x20;
                if (!memory.Read(entry + 0x10, out ulong owner) || owner != klass)
                    break;
                if (!memory.Read(entry + 0x18, out uint off) || off != offset || (token != 0 && (!memory.Read(entry + 0x1C, out uint id) || id != token))
                    || (name != null && !FieldName(entry, name)))
                    continue;
                return Pointer(entry + 8, out var type) && memory.Read(type + 8, out uint bits) && ((bits >> 16) & 255) == 0x12;
            }
            if (!memory.Read(klass + 0x58, out klass))
                break;
        }
        return false;
    }

    private bool Schema(ulong klass)
    {
        if (validatedClasses.Contains(klass))
            return true;
        if (!Field(klass, (uint)GameOffsets.LegitDestination, GameOffsets.DestinationToken)
            || !Field(klass, (uint)Source.Offset, Source.Token, Source.Name))
            return false;
        validatedClasses.Add(klass);
        return true;
    }

    private void Restore(ulong entity)
    {
        if (!patches.TryGetValue(entity, out var patch))
            return;
        if (!Pointer(entity, out var klass) || !Pointer(entity + GameOffsets.CachedTransform, out var root)
            || !memory.Read(entity + GameOffsets.LegitDestination, out ulong current))
        {
            ++Failures;
            return;
        }
        if (klass != patch.Class || root != patch.Root || current != patch.Applied)
        {
            patches.Remove(entity);
            return;
        }
        if (!Node(patch.Original) || !memory.Write(entity + GameOffsets.LegitDestination, patch.Original)
            || !memory.Read(entity + GameOffsets.LegitDestination, out current) || current != patch.Original)
        {
            ++Failures;
            return;
        }
        patches.Remove(entity);
    }

    private void Apply(ulong entity)
    {
        if (!Pointer(entity, out var klass) || !Pointer(entity + GameOffsets.CachedTransform, out var root)
            || !memory.Read(entity + GameOffsets.LegitDestination, out ulong current))
        {
            ++Failures;
            return;
        }
        if (patches.TryGetValue(entity, out var patch) && (patch.Class != klass || patch.Root != root))
        {
            patches.Remove(entity);
            return;
        }
        if (!Schema(klass) || !memory.Read(entity + Source.Offset, out ulong source) || !Node(source) || !Node(current))
        {
            ++Failures;
            return;
        }
        if (patch != null && current != patch.Applied && current != patch.Original)
        {
            patches.Remove(entity);
            return;
        }
        if (current == source)
        {
            if (patch != null)
                ++ActiveCount;
            return;
        }
        var original = patch?.Original ?? current;
        // Retém o original antes da escrita para permitir recuperação se o readback falhar.
        patches[entity] = new(klass, root, original, source);
        if (!memory.Read(entity + GameOffsets.LegitDestination, out current) || (current != original && current != source)
            || !memory.Write(entity + GameOffsets.LegitDestination, source)
            || !memory.Read(entity + GameOffsets.LegitDestination, out current) || current != source)
        {
            ++Failures;
            return;
        }
        ++ActiveCount;
    }

    public void Update(ulong currentMatch, IEnumerable<ulong> entities, bool enabled, AimRegion selectedRegion = AimRegion.LeftShoulder)
    {
        ActiveCount = Failures = 0;
        if (match != currentMatch || context != memory.Cr3)
        {
            patches.Clear();
            validatedClasses.Clear();
            match = currentMatch;
            context = memory.Cr3;
        }
        if (!MemoryExtensions.IsPointer(match) || context == 0)
            return;
        if (!Enum.IsDefined(selectedRegion))
            selectedRegion = AimRegion.LeftShoulder;
        if (region != selectedRegion)
        {
            foreach (var entity in patches.Keys.ToArray())
                Restore(entity);
            // Do not change regions until all writes owned by the previous region are restored.
            if (patches.Count != 0)
                return;
            region = selectedRegion;
            validatedClasses.Clear();
        }
        var eligible = entities.ToHashSet();
        foreach (var entity in patches.Keys.ToArray())
            if (!enabled || !eligible.Contains(entity))
                Restore(entity);
        if (enabled)
            foreach (var entity in eligible)
                Apply(entity);
    }

    public void RestoreAll(ulong currentMatch) => Update(currentMatch, [], false, region);

    public ulong? OriginalHip(ulong entity, ulong currentMatch)
    {
        if (currentMatch != match || memory.Cr3 != context || !patches.TryGetValue(entity, out var patch))
            return null;
        return Pointer(entity, out var klass) && klass == patch.Class
            && Pointer(entity + GameOffsets.CachedTransform, out var root) && root == patch.Root
            && memory.Read(entity + GameOffsets.LegitDestination, out ulong current) && current == patch.Applied
            ? patch.Original : null;
    }
}
