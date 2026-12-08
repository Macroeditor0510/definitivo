#pragma once
#include <windows.h>
#include <cstdint>
#include <optional>
#include <map>
#include <mutex>
#include <string>
#include <vector>

struct VmInfo
{
    uint64_t pvm = 0;
    uint64_t pvcpu0 = 0;
    uint32_t cpuCount = 0;
    uint64_t readCounter = 0;
    uint64_t regionSize = 0;
};

struct TranslationResult
{
    uint64_t guestPhysical = 0;
    uint64_t hostPointer = 0;
};

class MemoryEngine
{
  public:
    struct Offsets
    {
        static constexpr uint64_t VmCpuCount = 0x3C;
        static constexpr uint64_t VmReadCounter = 0x10AFF0;
        static constexpr uint64_t VmDirectRamWindow = 0x104000;
        static constexpr uint64_t VmDirectRamTag = 0x106000;
        static constexpr uint64_t VmRamRangeMode = 0x106019;
        static constexpr uint64_t VmRangeCache = 0x106050;
        static constexpr uint64_t VmRangeTreeRoot = 0x106098;
        static constexpr uint64_t VmMmio2Table = 0x1060B0;
        static constexpr uint64_t VmChunkCache = 0x106860;
        static constexpr uint64_t VmChunkTreeRoot = 0x106C60;
        static constexpr uint64_t VmPageMapCache = 0x106C80;
        static constexpr uint64_t VmCpuArray = 0x11FE00;
        static constexpr uint64_t BstkMapChunkRva = 0xDA070;
        static constexpr uint64_t ExpectedPvcpuDelta = 0x120000;
        static constexpr uint64_t RangeStart = 0x0;
        static constexpr uint64_t RangeSize = 0x8;
        static constexpr uint64_t RangeHostBase = 0x30;
        static constexpr uint64_t RangeLeft = 0x50;
        static constexpr uint64_t RangeRight = 0x58;
        static constexpr uint64_t RangePageDescTable = 0x70;
        static constexpr uint64_t RangePageDescStride = 0x10;
        static constexpr uint64_t PageDescState = 0x0;
        static constexpr uint64_t PageDescInfo = 0x8;
        static constexpr uint64_t ChunkNodeLeft = 0x0;
        static constexpr uint64_t ChunkNodeRight = 0x8;
        static constexpr uint64_t ChunkNodeKey = 0x10;
        static constexpr uint64_t ChunkHostBase = 0x28;
        static constexpr uint64_t MmioRangeHostBase = 0x70;
        static constexpr uint64_t PageMapCacheStride = 0x20;
        static constexpr uint64_t PageMapCachedTag = 0x0;
        static constexpr uint64_t PageMapPageDesc = 0x8;
        static constexpr uint64_t PageMapHostBase = 0x18;
    };

    struct Util
    {
        static constexpr uint64_t LongModePageFrameMask = 0x000FFFFFFFFFF000ULL;
        static constexpr uint64_t PageSize = 0x1000ULL;
        static constexpr uint64_t LargePage1GbMask = 0x000FFFFFFFE00000ULL;
        static constexpr uint64_t LargePage2MbMask = 0x000FFFFFFFE00000ULL;
        static constexpr uint64_t UserPointerMin = 0x10000ULL;
        static constexpr uint64_t UserPointerMax = 0x00007FFFFFFFFFFFULL;
        static constexpr uint64_t ReadCounterLimit = 1000000000000ULL;
        static constexpr uint64_t DirectStateMaskHigh = 0x7000000000000ULL;
        static constexpr uint64_t DirectStateMaskLow = 0x0FFFFFFFFFF000ULL;
        static constexpr uint64_t PresentBit = 1ULL << 0;
        static constexpr uint64_t PageSizeBit = 1ULL << 7;
        static constexpr uint64_t PageMask = ~0xFFFULL;
        static constexpr uint64_t PageOffsetMask = 0xFFFULL;
        static constexpr uint32_t ChunkCacheMask = 0x3F;
        static constexpr uint64_t RangeCacheMask = 0x7ULL;
        static constexpr uint64_t PageMapCacheMask = 0xFFULL;
        static constexpr int RemoteStubSize = 64;

        static inline bool IsLikelyUserPointer(uint64_t val)
        {
            return val >= UserPointerMin && val < UserPointerMax;
        }

        static inline bool IsLikelyGuestKernelPointer(uint64_t val)
        {
            return val >= 0xFFFF000000000000ULL;
        }
    };

  private:
    HANDLE processHandle = nullptr;
    uint32_t processId = 0;
    uint64_t moduleBase = 0;
    VmInfo vmInfo;
    std::mutex cacheLock;

    std::map<std::pair<uint64_t, uint64_t>, uint64_t> gvaToPhysicalPageCache;
    std::map<std::pair<uint64_t, uint64_t>, uint64_t> gvaToHostPageCache;
    std::map<uint64_t, uint64_t> physToHostPageCache;

  public:
    MemoryEngine() = default;
    ~MemoryEngine()
    {
        Shutdown();
    }

    bool Initialize(bool verbose = false);
    void Shutdown();

    bool IsInitialized() const
    {
        return processHandle != nullptr && processId != 0 && vmInfo.pvm != 0 && vmInfo.pvcpu0 != 0;
    }

    uint64_t GetPvm() const
    {
        return vmInfo.pvm;
    }
    uint64_t GetPvcpu() const
    {
        return vmInfo.pvcpu0;
    }
    uint32_t GetProcessId() const
    {
        return processId;
    }

    void ClearCaches();

    bool ReadHostBytes(uint64_t address, void *buffer, size_t size);
    bool WriteHostBytes(uint64_t address, const void *buffer, size_t size);

    template <typename T> bool ReadHostValue(uint64_t address, T &value)
    {
        return ReadHostBytes(address, &value, sizeof(T));
    }

    template <typename T> T ReadHostValue(uint64_t address)
    {
        T value{};
        ReadHostBytes(address, &value, sizeof(T));
        return value;
    }

    std::optional<TranslationResult> ResolveGuestPhysical(uint64_t guestPhys, bool verbose = false);
    bool ReadGuestPhysical(uint64_t guestPhys, void *buffer, size_t size, bool verbose = false);
    bool WriteGuestPhysical(uint64_t guestPhys, const void *buffer, size_t size, bool verbose = false);

    bool ReadGuestKernel(uint64_t kernelVa, void *buffer, size_t size, bool verbose = false);
    bool ReadGuestUser(uint64_t guestCr3, uint64_t guestVa, void *buffer, size_t size, bool verbose = false);
    bool WriteGuestUser(uint64_t guestCr3, uint64_t guestVa, const void *buffer, size_t size,
                        bool verbose = false);

    std::optional<uint64_t> TranslateGuestVa(uint64_t guestCr3, uint64_t guestVa, bool verbose = false);
    std::optional<uint64_t> ReadMmCr3(uint64_t mmVa, bool verbose = false);

    static bool TryConvertKernelVirtualToPhysical(uint64_t kernelVa, uint64_t &outPhys);

  private:
    std::optional<VmInfo> LocateVmInfo(bool verbose);
    static uint32_t FindProcessIdByName(const std::wstring &processName);
    std::pair<uint64_t, uint32_t> FindModuleInProcess(uint32_t pid, const std::wstring &moduleName);
    bool MapChunkViaBstkVmm(uint32_t chunkId, uint64_t &outChunkPointer, bool verbose);
    std::optional<uint64_t> FindChunkFromCache(uint32_t chunkId);
    std::optional<uint64_t> FindChunkFromTree(uint32_t chunkId, bool verbose);
    std::optional<uint64_t> FindPhysicalRange(uint64_t guestPhys);
    std::optional<uint64_t> TryPageMapCache(uint64_t guestPhys, bool verbose);
    std::optional<uint64_t> MapPhysicalPageToHostBase(uint64_t guestPhys, bool verbose);
    std::optional<uint64_t> MapPhysicalToHost(uint64_t guestPhys, bool verbose);
};
