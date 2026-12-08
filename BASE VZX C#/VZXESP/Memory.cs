using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace VZXESP;

internal interface IMemory
{
    ulong Cr3
    {
        get;
    }
    bool Read<T>(ulong address, out T value) where T : unmanaged;
    bool Write(ulong address, ulong value);
}

internal static class MemoryExtensions
{
    public static T Get<T>(this IMemory memory, ulong address) where T : unmanaged =>
        memory.Read(address, out T value) ? value : throw new InvalidDataException($"Leitura indisponível: 0x{address:X}");
    public static bool IsPointer(ulong value) => value >= 0x10000 && value < 0x800000000000 && (value & 7) == 0;

    public static ulong Pointer(this IMemory memory, ulong address)
    {
        var value = memory.Get<ulong>(address);
        return IsPointer(value) ? value : throw new InvalidDataException($"Referência inválida em 0x{address:X}: 0x{value:X}");
    }
}

internal sealed unsafe class NativeMemory : IMemory
{
    private bool connected;
    private const string Library = "CompactMemory";
    static NativeMemory() => NativeLibrary.SetDllImportResolver(typeof(NativeMemory).Assembly, ResolveLibrary);

    private static IntPtr ResolveLibrary(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (name != Library)
            return IntPtr.Zero;
        using var source = assembly.GetManifestResourceStream("VZXESP.CompactMemory.dll") ?? throw new FileNotFoundException("Backend de memória não incluído na compilação.");
        using var stream = new MemoryStream();
        source.CopyTo(stream);
        var bytes = stream.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VZXESP", hash);
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "CompactMemory.dll");
        if (!File.Exists(file) || !SHA256.HashData(File.ReadAllBytes(file)).SequenceEqual(SHA256.HashData(bytes)))
        {
            var temp = file + "." + Guid.NewGuid().ToString("N");
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, file, true);
        }
        return NativeLibrary.Load(file);
    }

    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern int compact_connect();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern void compact_disconnect();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern ulong compact_base();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern ulong compact_cr3();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern uint compact_pid();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr compact_error();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern void compact_refresh();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern int compact_read(ulong address, void* buffer, nuint size);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] private static extern int compact_write(ulong address, void* buffer, nuint size);
    public ulong Cr3 => compact_cr3();
    public ulong ImageBase => compact_base();
    public uint ProcessId => compact_pid();

    public void Connect()
    {
        if (compact_connect() == 0)
            throw new InvalidOperationException(Marshal.PtrToStringUTF8(compact_error()) ?? "Falha na conexão.");
        connected = true;
    }

    public void Disconnect()
    {
        if (!connected)
            return;
        connected = false;
        compact_disconnect();
    }

    public void Refresh() => compact_refresh();
    public bool Read<T>(ulong address, out T value) where T : unmanaged
    {
        T buffer = default;
        bool ok = compact_read(address, &buffer, (nuint)sizeof(T)) != 0;
        value = buffer;
        return ok;
    }

    public bool Write(ulong address, ulong value) => compact_write(address, &value, 8) != 0;
}
