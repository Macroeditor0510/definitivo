#include "bluestacks.hpp"
#include "v8_discovery.hpp"
#include <string>
static BlueStacks emulator;
static uint64_t image = 0;
static std::string error;
extern "C" __declspec(dllexport) int __cdecl compact_connect() noexcept
{
    try
    {
        error.clear();
        image = 0;
        if (!emulator.Setup("com.dts.freefireth"))
        {
            error = "Nao foi possivel conectar ao BlueStacks/jogo.";
            return 0;
        }
        image = V8Discovery::Find(emulator.GetModuleBase("libil2cpp.so"));
        if (!image)
        {
            error = "Imagem Free Fire 1.132.1 V8A nao encontrada. Abra uma partida.";
            emulator.Destroy();
            return 0;
        }
        return 1;
    }
    catch (const std::exception &e)
    {
        error = e.what();
        emulator.Destroy();
        return 0;
    }
    catch (...)
    {
        error = "Falha inesperada no backend.";
        emulator.Destroy();
        return 0;
    }
}
extern "C" __declspec(dllexport) void __cdecl compact_disconnect() noexcept
{
    emulator.Destroy();
    image = 0;
}
extern "C" __declspec(dllexport) uint64_t __cdecl compact_base() noexcept
{
    return image;
}
extern "C" __declspec(dllexport) uint64_t __cdecl compact_cr3() noexcept
{
    return Memory::GetActiveCr3();
}
extern "C" __declspec(dllexport) unsigned __cdecl compact_pid() noexcept
{
    return Memory::engine.GetProcessId();
}
extern "C" __declspec(dllexport) const char *__cdecl compact_error() noexcept
{
    return error.c_str();
}
extern "C" __declspec(dllexport) void __cdecl compact_refresh() noexcept
{
    Memory::engine.ClearCaches();
}
extern "C"
    __declspec(dllexport) int __cdecl compact_read(uint64_t address, void *buffer, size_t size) noexcept
{
    try
    {
        return Memory::IsValid() && size > 0 && size <= 4096 && Memory::ReadBytes(address, buffer, size);
    }
    catch (...)
    {
        return 0;
    }
}
extern "C" __declspec(dllexport) int __cdecl compact_write(uint64_t address, const void *buffer,
                                                           size_t size) noexcept
{
    // The C# Legit writes only one 8-byte node reference at a time.
    try
    {
        return size == 8 && Memory::IsValid() &&
               Memory::engine.WriteGuestUser(Memory::GetActiveCr3(), address, buffer, size);
    }
    catch (...)
    {
        return 0;
    }
}
