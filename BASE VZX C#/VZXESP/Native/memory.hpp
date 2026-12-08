#pragma once
#include "memory_engine.hpp"
#include <string>

namespace Memory
{
inline MemoryEngine engine;
inline uint64_t guestCr3 = 0;

inline bool Setup(bool verbose = false)
{
    return engine.Initialize(verbose);
}

inline void Destroy()
{
    engine.Shutdown();
    guestCr3 = 0;
}

inline void SetCr3(uint64_t value)
{
    guestCr3 = value;
}
inline void ClearCr3()
{
    guestCr3 = 0;
}
inline bool IsValid()
{
    return engine.IsInitialized();
}
inline uint64_t GetActiveCr3()
{
    return guestCr3;
}

template <typename T> inline bool Read(uint64_t address, T &value, bool verbose = false)
{
    if (!IsValid())
        return false;
    if (guestCr3 != 0 && !MemoryEngine::Util::IsLikelyGuestKernelPointer(address))
        return engine.ReadGuestUser(guestCr3, address, &value, sizeof(T), verbose);

    if (MemoryEngine::Util::IsLikelyGuestKernelPointer(address))
        return engine.ReadGuestKernel(address, &value, sizeof(T), verbose);

    return engine.ReadGuestPhysical(address, &value, sizeof(T), verbose);
}

template <typename T> inline T Read(uint64_t address, bool verbose = false)
{
    T value{};
    Read(address, value, verbose);
    return value;
}

inline bool ReadBytes(uint64_t address, void *buffer, size_t size, bool verbose = false)
{
    if (!IsValid())
        return false;
    if (guestCr3 != 0 && !MemoryEngine::Util::IsLikelyGuestKernelPointer(address))
        return engine.ReadGuestUser(guestCr3, address, buffer, size, verbose);

    if (MemoryEngine::Util::IsLikelyGuestKernelPointer(address))
        return engine.ReadGuestKernel(address, buffer, size, verbose);

    return engine.ReadGuestPhysical(address, buffer, size, verbose);
}

template <typename T> inline bool ReadKernel(uint64_t address, T &value, bool verbose = false)
{
    if (!IsValid())
        return false;
    return engine.ReadGuestKernel(address, &value, sizeof(T), verbose);
}

inline bool ReadKernelBytes(uint64_t address, void *buffer, size_t size, bool verbose = false)
{
    if (!IsValid())
        return false;
    return engine.ReadGuestKernel(address, buffer, size, verbose);
}

inline bool ReadUserBytes(uint64_t cr3, uint64_t address, void *buffer, size_t size, bool verbose = false)
{
    if (!IsValid())
        return false;
    return engine.ReadGuestUser(cr3, address, buffer, size, verbose);
}

inline std::string ReadString(uint64_t address, size_t size, bool unicode = true)
{
    if (!IsValid() || size == 0)
        return "";
    std::vector<uint8_t> buf(size + 2, 0);
    if (!ReadBytes(address, buf.data(), size))
        return "";

    if (unicode)
    {
        std::wstring wstr(reinterpret_cast<wchar_t *>(buf.data()), size / 2);
        size_t nullIdx = wstr.find(L'\0');
        if (nullIdx != std::wstring::npos)
            wstr = wstr.substr(0, nullIdx);
        int len = WideCharToMultiByte(CP_UTF8, 0, wstr.c_str(), -1, nullptr, 0, nullptr, nullptr);
        if (len <= 0)
            return "";
        std::string str(len, 0);
        WideCharToMultiByte(CP_UTF8, 0, wstr.c_str(), -1, &str[0], len, nullptr, nullptr);
        str.resize(len - 1);
        return str;
    }
    else
    {
        std::string str(reinterpret_cast<char *>(buf.data()), size);
        size_t nullIdx = str.find('\0');
        if (nullIdx != std::string::npos)
            str = str.substr(0, nullIdx);
        return str;
    }
}

template <typename T> inline bool Write(uint64_t address, const T &value, bool verbose = false)
{
    if (!IsValid())
        return false;
    if (guestCr3 != 0 && !MemoryEngine::Util::IsLikelyGuestKernelPointer(address))
        return engine.WriteGuestUser(guestCr3, address, &value, sizeof(T), verbose);

    if (MemoryEngine::Util::IsLikelyGuestKernelPointer(address))
    {
        return engine.WriteGuestPhysical(address, &value, sizeof(T), verbose);
    }

    return engine.WriteGuestPhysical(address, &value, sizeof(T), verbose);
}

inline uint64_t GetCr3(uint64_t mm)
{
    auto result = engine.ReadMmCr3(mm);
    return result.value_or(0);
}
} // namespace Memory
