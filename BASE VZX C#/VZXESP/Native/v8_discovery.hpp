#pragma once
#include "memory.hpp"
#include "offsets.hpp"
#include <array>
#include <set>
#include <functional>

namespace V8Discovery
{
inline bool Validate(uint64_t base)
{
    std::array<uint32_t, 16> h{};
    uint64_t slot = 0, klass = 0, statics = 0;
    return Memory::Read(base, h) && h[0] == 0x464C457F && h[4] == 0x00B70003 && h[6] == 0x032269D4 &&
           Memory::Read(base + Offsets::InitBase, slot) && slot >= 0x10000 && !(slot & 7) &&
           Memory::Read(slot, klass) && klass >= 0x10000 && !(klass & 7) &&
           Memory::Read(klass + 0xB8, statics) && statics >= 0x10000 && !(statics & 7);
}
inline uint64_t Find(uint64_t hint)
{
    auto &engine = Memory::engine;
    if (hint && Validate(hint))
        return hint;
    const uint64_t original = Memory::GetActiveCr3();
    std::set<uint64_t> attempted;
    auto search = [&](uint64_t cr3) -> uint64_t
    {
        cr3 &= 0xFFFFFFFFFF000ULL;
        if (!cr3 || !attempted.insert(cr3).second)
            return 0;
        Memory::SetCr3(cr3);
        engine.ClearCaches();
        if (hint && Validate(hint))
            return hint;
        size_t budget = 1000000;
        const auto deadline = GetTickCount64() + 8000;
        std::function<uint64_t(uint64_t, uint64_t, int)> walk;
        walk = [&](uint64_t table, uint64_t prefix, int level) -> uint64_t
        {
            if (!budget || GetTickCount64() > deadline)
                return 0;
            std::array<uint64_t, 512> entries{};
            if (!engine.ReadGuestPhysical(table, entries.data(), sizeof(entries)))
                return 0;
            const int shift = 39 - 9 * level;
            for (unsigned i = 0; i < (level == 0 ? 256u : 512u); ++i)
            {
                const auto entry = entries[i];
                if (!(entry & 1))
                    continue;
                const uint64_t address = prefix | (uint64_t(i) << shift),
                               physical = entry & 0xFFFFFFFFFF000ULL;
                if (level == 3 || ((level == 1 || level == 2) && (entry & 128)))
                {
                    if (!(entry & (1ULL << 63)))
                        continue;
                    if (!budget--)
                        return 0;
                    uint32_t magic = 0;
                    if (engine.ReadGuestPhysical(physical, &magic, 4) && magic == 0x464C457F &&
                        Validate(address))
                        return address;
                }
                else if (auto found = walk(physical, address, level + 1))
                    return found;
            }
            return 0;
        };
        return walk(cr3, 0, 0);
    };
    if (auto found = search(original))
        return found;
    unsigned count = 0;
    engine.ReadHostValue(engine.GetPvm() + 0x3C, count);
    for (unsigned retry = 0; retry < 20; ++retry)
    {
        for (unsigned i = 0; i < count && i < 64; ++i)
        {
            uint64_t cpu = 0, cr3 = 0;
            if (engine.ReadHostValue(engine.GetPvm() + 0x11FE00 + i * 8, cpu) &&
                engine.ReadHostValue(cpu + 0x11020, cr3))
                if (auto found = search(cr3))
                    return found;
        }
        Sleep(20);
    }
    Memory::SetCr3(original);
    engine.ClearCaches();
    return 0;
}
} // namespace V8Discovery
