using System.Text.Json;

namespace VZXESP;

internal static class Program
{
    [STAThread]

    private static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--diagnostico")
        {
            Diagnose(args[1]);
            return;
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }

    private static void Diagnose(string output)
    {
        var memory = new NativeMemory();
        var bootstrap = new Dictionary<string, string>();
        try
        {
            memory.Connect();
            memory.Refresh();
            ulong ReadPointer(string name, ulong address)
            {
                bool ok = memory.Read(address, out ulong value);
                bootstrap[name] = $"0x{address:X} -> {(ok ? $"0x{value:X}" : "leitura indisponivel")}";
                return value;
            }
            var slot = ReadPointer("RVA", memory.ImageBase + GameOffsets.GameClassRva);
            var klass = ReadPointer("Class", slot);
            var statics = ReadPointer("StaticFields", klass + GameOffsets.StaticFields);
            var game = ReadPointer("CurrentGame", statics + GameOffsets.CurrentGame);
            var match = ReadPointer("Match", game + GameOffsets.Match);
            ReadPointer("LocalPlayer", match + GameOffsets.LocalPlayer);
            var audit = new List<object>();
            var reader = new GameReader(memory, memory.ImageBase)
            {
                EntityAudit = (entity, reason) => audit.Add(new { address = $"0x{entity:X}", reason })
            };
            var frame = reader.Capture();
            string ReadClassName(ulong instance)
            {
                if (!memory.Read(instance, out ulong cls) || !MemoryExtensions.IsPointer(cls)
                    || !memory.Read(cls + 0x10, out ulong text))
                    return "";
                string name = "";
                for (ulong n = 0; n < 128 && memory.Read(text + n, out byte c) && c != 0; n++)
                    name += (char)c;
                return name;
            }
            object ReadVisibility(ulong player)
            {
                var fields = new List<object>();
                foreach (ulong offset in new ulong[] { 0xAC0, 0xAD0 })
                {
                    if (!memory.Read(player + offset, out ulong bits) || !MemoryExtensions.IsPointer(bits))
                        continue;
                    if (!memory.Read(bits + 0x10, out uint mask) || !memory.Read(bits + 0x18, out int mode))
                        continue;
                    fields.Add(new
                    {
                        field = $"0x{offset:X}",
                        mask = $"0x{mask:X8}",
                        mode
                    });
                }
                return new
                {
                    address = $"0x{player:X}",
                    className = ReadClassName(player),
                    candidates = fields
                };
            }
            var visibility = new List<object>();
            var dictionary = memory.Pointer(match + GameOffsets.Entities);
            var entries = memory.Pointer(dictionary + 0x18);
            int count = memory.Get<int>(dictionary + 0x20);
            if (count >= 0 && count <= 1000 && memory.Get<ulong>(entries + 0x18) >= (ulong)count)
            {
                for (int i = 0; i < count; ++i)
                {
                    ulong entry = entries + 0x20 + (ulong)i * 40;
                    if (memory.Read(entry, out int hash) && hash >= 0 && memory.Read(entry + 32, out ulong player)
                        && MemoryExtensions.IsPointer(player))
                        visibility.Add(ReadVisibility(player));
                }
            }
            var report = new
            {
                mode = "somente leitura",
                imageBase = $"0x{memory.ImageBase:X}",
                cr3 = $"0x{memory.Cr3:X}",
                frame.Status,
                rejectedEntities = audit,
                visibilityDiagnostic = visibility,
                gameClass = ReadClassName(game),
                matchClass = ReadClassName(match),
                match = $"0x{frame.Match:X}",
                entities = frame.Players.Select(p => new
                {
                    address = $"0x{p.Address:X}",
                    p.Name,
                    p.IsBot,
                    p.IsTraining,
                    p.Health,
                    p.MaxHealth,
                    p.Distance,
                    skeletonSegments = p.Skeleton.Length,
                    head = p.Head.ToString(),
                    feet = p.Feet.ToString()
                })
            };
            File.WriteAllText(output, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { File.WriteAllText(output, JsonSerializer.Serialize(new { error = ex.Message, bootstrap }, new JsonSerializerOptions { WriteIndented = true })); Environment.ExitCode = 1; }
        finally { memory.Disconnect(); }
    }
}
