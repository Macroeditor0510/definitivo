#include "memory_engine.hpp"
#include <tlhelp32.h>
#include <iostream>
#include <algorithm>

bool MemoryEngine::Initialize(bool verbose)
{
    Shutdown();

    uint32_t pid = FindProcessIdByName(L"HD-Player.exe");
    if (pid == 0)
    {
        std::cout << "[mem] Process 'HD-Player.exe' not found!" << std::endl;
        return false;
    }

    std::cout << "[mem] Found 'HD-Player.exe' PID=" << pid << std::endl;

    processHandle = OpenProcess(
        PROCESS_QUERY_INFORMATION | PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION, FALSE, pid);
    if (!processHandle)
    {
        std::cout << "[mem] OpenProcess failed! Error=" << GetLastError() << std::endl;
        return false;
    }
    processId = pid;
    std::cout << "[mem] OpenProcess OK" << std::endl;

    auto mod = FindModuleInProcess(processId, L"BstkVMM.dll");
    if (mod.first == 0)
    {
        std::cout << "[mem] Module 'BstkVMM.dll' not found in process!" << std::endl;
        Shutdown();
        return false;
    }
    moduleBase = mod.first;
    std::cout << "[mem] Module base=0x" << std::hex << mod.first << " size=" << std::dec << mod.second
              << std::endl;

    auto vmi = LocateVmInfo(verbose);
    if (!vmi.has_value())
    {
        std::cout << "[mem] VM info NOT found!" << std::endl;
        Shutdown();
        return false;
    }
    vmInfo = vmi.value();
    std::cout << "[mem] VM found! pvm=0x" << std::hex << vmInfo.pvm << " pvcpu=0x" << vmInfo.pvcpu0
              << " cpus=" << std::dec << vmInfo.cpuCount << std::endl;
    std::cout << "[mem] Memory engine initialized OK!" << std::endl;

    return true;
}

void MemoryEngine::Shutdown()
{
    ClearCaches();
    if (processHandle)
    {
        CloseHandle(processHandle);
        processHandle = nullptr;
    }
    processId = 0;
    moduleBase = 0;
    vmInfo = {};
}

void MemoryEngine::ClearCaches()
{
    std::lock_guard<std::mutex> lock(cacheLock);
    gvaToPhysicalPageCache.clear();
    gvaToHostPageCache.clear();
    physToHostPageCache.clear();
}

bool MemoryEngine::ReadHostBytes(uint64_t address, void *buffer, size_t size)
{
    if (!processHandle || !buffer || size == 0)
        return false;
    SIZE_T bytesRead = 0;
    return ReadProcessMemory(processHandle, reinterpret_cast<LPCVOID>(address), buffer, size, &bytesRead) &&
           bytesRead == size;
}

bool MemoryEngine::WriteHostBytes(uint64_t address, const void *buffer, size_t size)
{
    if (!processHandle || !buffer || size == 0)
        return false;
    SIZE_T bytesWritten = 0;
    return WriteProcessMemory(processHandle, reinterpret_cast<LPVOID>(address), buffer, size,
                              &bytesWritten) &&
           bytesWritten == size;
}

std::optional<VmInfo> MemoryEngine::LocateVmInfo(bool verbose)
{
    MEMORY_BASIC_INFORMATION mbi{};
    uint64_t currentAddress = 0;
    std::optional<VmInfo> fallbackResult;

    while (VirtualQueryEx(processHandle, reinterpret_cast<LPCVOID>(currentAddress), &mbi, sizeof(mbi)) ==
           sizeof(mbi))
    {
        DWORD protection = mbi.Protect & 0xFF;
        bool readableWritable = (protection == PAGE_READWRITE || protection == PAGE_EXECUTE_READWRITE);

        if (mbi.State == MEM_COMMIT && readableWritable && mbi.RegionSize >= 128 * 1024)
        {
            uint64_t candidate = reinterpret_cast<uint64_t>(mbi.BaseAddress);

            uint32_t cpuCount = ReadHostValue<uint32_t>(candidate + Offsets::VmCpuCount);
            bool cpuCountOk = (cpuCount >= 1 && cpuCount <= 8);
            bool cpuWindowOk = (Offsets::VmCpuArray + sizeof(uint64_t) <= mbi.RegionSize);
            uint64_t cpu0 = ReadHostValue<uint64_t>(candidate + Offsets::VmCpuArray);
            bool cpu0ReadOk = (cpu0 != 0);
            bool cpu0Ok = cpu0ReadOk && (cpu0 == candidate + Offsets::ExpectedPvcpuDelta);
            uint64_t readCounter = ReadHostValue<uint64_t>(candidate + Offsets::VmReadCounter);
            bool readCounterReadOk = (readCounter != 0);
            bool readCounterOk = readCounterReadOk && (readCounter <= Util::ReadCounterLimit);

            if (cpuCountOk && cpuWindowOk && cpu0Ok && readCounterOk)
            {
                return VmInfo{candidate, cpu0, cpuCount, readCounter, mbi.RegionSize};
            }

            if (!fallbackResult.has_value() && cpuCountOk && cpuWindowOk && cpu0ReadOk && readCounterOk &&
                mbi.RegionSize == Offsets::ExpectedPvcpuDelta)
            {
                fallbackResult = VmInfo{candidate, cpu0, cpuCount, readCounter, mbi.RegionSize};
            }
        }

        uint64_t nextAddr = currentAddress + mbi.RegionSize;
        if (nextAddr <= currentAddress)
            break;
        currentAddress = nextAddr;
    }

    return fallbackResult;
}

uint32_t MemoryEngine::FindProcessIdByName(const std::wstring &processName)
{
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
    if (snap == INVALID_HANDLE_VALUE)
        return 0;

    PROCESSENTRY32W entry{};
    entry.dwSize = sizeof(entry);

    if (Process32FirstW(snap, &entry))
    {
        do
        {
            if (_wcsicmp(entry.szExeFile, processName.c_str()) == 0)
            {
                CloseHandle(snap);
                return entry.th32ProcessID;
            }
        } while (Process32NextW(snap, &entry));
    }

    CloseHandle(snap);
    return 0;
}

std::pair<uint64_t, uint32_t> MemoryEngine::FindModuleInProcess(uint32_t pid, const std::wstring &moduleName)
{
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, pid);
    if (snap == INVALID_HANDLE_VALUE)
        return {0, 0};

    MODULEENTRY32W entry{};
    entry.dwSize = sizeof(entry);

    if (Module32FirstW(snap, &entry))
    {
        do
        {
            if (_wcsicmp(entry.szModule, moduleName.c_str()) == 0)
            {
                CloseHandle(snap);
                return {reinterpret_cast<uint64_t>(entry.modBaseAddr), entry.modBaseSize};
            }
        } while (Module32NextW(snap, &entry));
    }

    CloseHandle(snap);
    return {0, 0};
}

bool MemoryEngine::MapChunkViaBstkVmm(uint32_t chunkId, uint64_t &outChunkPointer, bool verbose)
{
    outChunkPointer = 0;
    if (moduleBase == 0 || processId == 0)
        return false;

    HANDLE remoteProcess = OpenProcess(PROCESS_CREATE_THREAD | PROCESS_QUERY_INFORMATION |
                                           PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE,
                                       FALSE, processId);
    if (!remoteProcess)
        return false;

    int resultSize = sizeof(uint64_t) + sizeof(int64_t);
    int totalSize = resultSize + Util::RemoteStubSize;

    LPVOID remoteMem =
        VirtualAllocEx(remoteProcess, nullptr, totalSize, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    if (!remoteMem)
    {
        CloseHandle(remoteProcess);
        return false;
    }

    uint64_t remoteResult = reinterpret_cast<uint64_t>(remoteMem);
    uint64_t remoteCode = remoteResult + resultSize;
    uint64_t remoteFn = moduleBase + Offsets::BstkMapChunkRva;

    uint8_t stub[Util::RemoteStubSize] = {0};
    stub[0] = 0x48;
    stub[1] = 0x83;
    stub[2] = 0xEC;
    stub[3] = 0x28;
    stub[4] = 0x48;
    stub[5] = 0xB9;
    memcpy(&stub[6], &vmInfo.pvm, 8);
    stub[14] = 0xBA;
    memcpy(&stub[15], &chunkId, 4);
    stub[19] = 0x49;
    stub[20] = 0xB8;
    memcpy(&stub[21], &remoteResult, 8);
    stub[29] = 0x48;
    stub[30] = 0xB8;
    memcpy(&stub[31], &remoteFn, 8);
    stub[39] = 0xFF;
    stub[40] = 0xD0;
    stub[41] = 0x48;
    stub[42] = 0xB9;
    memcpy(&stub[43], &remoteResult, 8);
    stub[51] = 0x48;
    stub[52] = 0x63;
    stub[53] = 0xC0;
    stub[54] = 0x48;
    stub[55] = 0x89;
    stub[56] = 0x41;
    stub[57] = 0x08;
    stub[58] = 0x48;
    stub[59] = 0x83;
    stub[60] = 0xC4;
    stub[61] = 0x28;
    stub[62] = 0xC3;

    std::vector<uint8_t> initialResult(resultSize, 0);
    SIZE_T written = 0;
    WriteProcessMemory(remoteProcess, remoteMem, initialResult.data(), resultSize, &written);
    WriteProcessMemory(remoteProcess, reinterpret_cast<LPVOID>(remoteCode), stub, Util::RemoteStubSize,
                       &written);

    DWORD threadId = 0;
    HANDLE remoteThread =
        CreateRemoteThread(remoteProcess, nullptr, 0, reinterpret_cast<LPTHREAD_START_ROUTINE>(remoteCode),
                           nullptr, 0, &threadId);
    if (!remoteThread)
    {
        VirtualFreeEx(remoteProcess, remoteMem, 0, MEM_RELEASE);
        CloseHandle(remoteProcess);
        return false;
    }

    WaitForSingleObject(remoteThread, 5000);
    CloseHandle(remoteThread);

    std::vector<uint8_t> finalResult(resultSize, 0);
    SIZE_T bytesRead = 0;
    bool readOk = ReadProcessMemory(remoteProcess, remoteMem, finalResult.data(), resultSize, &bytesRead);
    VirtualFreeEx(remoteProcess, remoteMem, 0, MEM_RELEASE);
    CloseHandle(remoteProcess);

    if (!readOk)
        return false;

    uint64_t chunkPointer = *reinterpret_cast<uint64_t *>(&finalResult[0]);
    int64_t status = *reinterpret_cast<int64_t *>(&finalResult[8]);

    if (status < 0 || chunkPointer == 0)
        return false;

    outChunkPointer = chunkPointer;
    return true;
}

std::optional<uint64_t> MemoryEngine::FindChunkFromCache(uint32_t chunkId)
{
    uint32_t slot = chunkId & Util::ChunkCacheMask;
    uint64_t slotAddress = vmInfo.pvm + Offsets::VmChunkCache + static_cast<uint64_t>(slot) * 0x10;

    uint32_t cachedId = ReadHostValue<uint32_t>(slotAddress);
    uint64_t chunkPointer = ReadHostValue<uint64_t>(slotAddress + 0x8);

    if (cachedId != chunkId || !Util::IsLikelyUserPointer(chunkPointer))
        return std::nullopt;

    return chunkPointer;
}

std::optional<uint64_t> MemoryEngine::FindChunkFromTree(uint32_t chunkId, bool verbose)
{
    uint64_t node = ReadHostValue<uint64_t>(vmInfo.pvm + Offsets::VmChunkTreeRoot);

    while (node != 0)
    {
        uint32_t key = ReadHostValue<uint32_t>(node + Offsets::ChunkNodeKey);
        if (key == chunkId)
            return node;

        uint64_t nextOffset = (chunkId < key) ? Offsets::ChunkNodeLeft : Offsets::ChunkNodeRight;
        node = ReadHostValue<uint64_t>(node + nextOffset);
    }
    return std::nullopt;
}

std::optional<uint64_t> MemoryEngine::FindPhysicalRange(uint64_t guestPhys)
{
    uint64_t slot = (guestPhys >> 20) & Util::RangeCacheMask;
    uint64_t cacheAddress = vmInfo.pvm + Offsets::VmRangeCache + slot * sizeof(uint64_t);
    uint64_t node = ReadHostValue<uint64_t>(cacheAddress);

    if (node != 0)
    {
        uint64_t rangeStart = ReadHostValue<uint64_t>(node + Offsets::RangeStart);
        uint64_t rangeSize = ReadHostValue<uint64_t>(node + Offsets::RangeSize);
        if (guestPhys >= rangeStart && (guestPhys - rangeStart) < rangeSize)
            return node;
    }

    node = ReadHostValue<uint64_t>(vmInfo.pvm + Offsets::VmRangeTreeRoot);
    while (node != 0)
    {
        uint64_t rangeStart = ReadHostValue<uint64_t>(node + Offsets::RangeStart);
        uint64_t rangeSize = ReadHostValue<uint64_t>(node + Offsets::RangeSize);

        if (guestPhys >= rangeStart && (guestPhys - rangeStart) < rangeSize)
            return node;

        uint64_t nextOffset = (guestPhys < rangeStart) ? Offsets::RangeLeft : Offsets::RangeRight;
        node = ReadHostValue<uint64_t>(node + nextOffset);
    }
    return std::nullopt;
}

std::optional<uint64_t> MemoryEngine::TryPageMapCache(uint64_t guestPhys, bool verbose)
{
    uint64_t slot = (guestPhys >> 12) & Util::PageMapCacheMask;
    uint64_t entryAddress = vmInfo.pvm + Offsets::VmPageMapCache + slot * Offsets::PageMapCacheStride;
    uint64_t pageTag = guestPhys & Util::PageMask;

    uint64_t cachedTag = ReadHostValue<uint64_t>(entryAddress + Offsets::PageMapCachedTag);
    uint64_t hostBase = ReadHostValue<uint64_t>(entryAddress + Offsets::PageMapHostBase);

    if (cachedTag == pageTag && Util::IsLikelyUserPointer(hostBase))
        return hostBase | (guestPhys & Util::PageOffsetMask);

    return std::nullopt;
}

std::optional<uint64_t> MemoryEngine::MapPhysicalPageToHostBase(uint64_t guestPhys, bool verbose)
{
    auto rangeResult = FindPhysicalRange(guestPhys);
    if (!rangeResult.has_value())
        return std::nullopt;

    uint64_t rangeStart = ReadHostValue<uint64_t>(rangeResult.value() + Offsets::RangeStart);
    uint64_t pageIndex = (guestPhys - rangeStart) >> 12;
    uint64_t pageDescriptionAddr =
        rangeResult.value() + Offsets::RangePageDescTable + pageIndex * Offsets::RangePageDescStride;

    uint64_t state = ReadHostValue<uint64_t>(pageDescriptionAddr + Offsets::PageDescState);
    uint32_t info = ReadHostValue<uint32_t>(pageDescriptionAddr + Offsets::PageDescInfo);

    uint32_t pageClass = static_cast<uint32_t>((state >> 51) & 0x7);
    uint32_t readMapKind = static_cast<uint32_t>((state >> 48) & 0x3);

    uint8_t ramRangeMode = 0;
    ReadHostValue(vmInfo.pvm + Offsets::VmRamRangeMode, ramRangeMode);

    if (pageClass != 2 && pageClass != 3 && ramRangeMode != 0)
    {
        uint64_t rangeHostBase = ReadHostValue<uint64_t>(rangeResult.value() + Offsets::RangeHostBase);
        if (!Util::IsLikelyUserPointer(rangeHostBase))
            return std::nullopt;
        return rangeHostBase + ((guestPhys - rangeStart) & Util::PageMask);
    }

    if (readMapKind == 0)
        return vmInfo.pvm + Offsets::VmDirectRamWindow;

    if (pageClass == 2 || pageClass == 3)
    {
        uint32_t mmioId = info >> 24;
        uint32_t mmioPage = info & 0x00FFFFFF;

        uint64_t mmioRange = ReadHostValue<uint64_t>(vmInfo.pvm + Offsets::VmMmio2Table +
                                                     static_cast<uint64_t>(mmioId) * sizeof(uint64_t));
        if (!Util::IsLikelyUserPointer(mmioRange))
            return std::nullopt;

        uint64_t hostBase = ReadHostValue<uint64_t>(mmioRange + Offsets::MmioRangeHostBase);
        return hostBase + (static_cast<uint64_t>(mmioPage) << 12);
    }

    uint32_t chunkId = info >> 9;
    uint32_t pageInChunk = info & 0x1FF;

    if (chunkId != 0)
    {
        auto chunkResult = FindChunkFromCache(chunkId);
        if (!chunkResult.has_value())
        {
            chunkResult = FindChunkFromTree(chunkId, verbose);
            if (!chunkResult.has_value())
            {
                uint64_t remoteChunk = 0;
                if (MapChunkViaBstkVmm(chunkId, remoteChunk, verbose))
                    chunkResult = remoteChunk;
            }
            if (!chunkResult.has_value())
                return std::nullopt;
        }

        uint64_t chunkHostBase = ReadHostValue<uint64_t>(chunkResult.value() + Offsets::ChunkHostBase);
        return chunkHostBase + (static_cast<uint64_t>(pageInChunk) << 12);
    }

    if (info == 0)
    {
        uint64_t directTag = ReadHostValue<uint64_t>(vmInfo.pvm + Offsets::VmDirectRamTag);
        bool directClass = (pageClass == 4);
        bool directStateMatch =
            ((state & Util::DirectStateMaskHigh) == 0 && (state & Util::DirectStateMaskLow) == directTag);
        if (directClass || directStateMatch)
            return vmInfo.pvm + Offsets::VmDirectRamWindow;
    }

    return std::nullopt;
}

std::optional<uint64_t> MemoryEngine::MapPhysicalToHost(uint64_t guestPhys, bool verbose)
{
    uint64_t guestPhysPage = guestPhys & Util::PageMask;
    {
        std::lock_guard<std::mutex> lock(cacheLock);
        auto it = physToHostPageCache.find(guestPhysPage);
        if (it != physToHostPageCache.end())
            return it->second | (guestPhys & Util::PageOffsetMask);
    }

    auto pageMapResult = TryPageMapCache(guestPhys, verbose);
    if (pageMapResult.has_value())
    {
        std::lock_guard<std::mutex> lock(cacheLock);
        physToHostPageCache[guestPhysPage] = pageMapResult.value() & Util::PageMask;
        return pageMapResult;
    }

    auto pageBase = MapPhysicalPageToHostBase(guestPhys, verbose);
    if (!pageBase.has_value())
        return std::nullopt;

    {
        std::lock_guard<std::mutex> lock(cacheLock);
        physToHostPageCache[guestPhysPage] = pageBase.value();
    }
    return pageBase.value() | (guestPhys & Util::PageOffsetMask);
}

std::optional<TranslationResult> MemoryEngine::ResolveGuestPhysical(uint64_t guestPhys, bool verbose)
{
    auto hostPointer = MapPhysicalToHost(guestPhys, verbose);
    if (!hostPointer.has_value())
        return std::nullopt;
    return TranslationResult{guestPhys, hostPointer.value()};
}

bool MemoryEngine::ReadGuestPhysical(uint64_t guestPhys, void *buffer, size_t size, bool verbose)
{
    size_t copied = 0;
    uint8_t *byteBuf = static_cast<uint8_t *>(buffer);

    while (copied < size)
    {
        uint64_t currentPhys = guestPhys + copied;
        size_t chunkSize = (std::min)(
            size - copied, static_cast<size_t>(Util::PageSize - (currentPhys & Util::PageOffsetMask)));

        auto tr = ResolveGuestPhysical(currentPhys, verbose);
        if (!tr.has_value())
            return false;

        if (!ReadHostBytes(tr->hostPointer, byteBuf + copied, chunkSize))
        {
            {
                std::lock_guard<std::mutex> lock(cacheLock);
                physToHostPageCache.erase(currentPhys & Util::PageMask);
            }
            auto retry = ResolveGuestPhysical(currentPhys, verbose);
            if (!retry.has_value() || !ReadHostBytes(retry->hostPointer, byteBuf + copied, chunkSize))
                return false;
        }
        copied += chunkSize;
    }
    return true;
}

bool MemoryEngine::WriteGuestPhysical(uint64_t guestPhys, const void *buffer, size_t size, bool verbose)
{
    size_t written = 0;
    const uint8_t *byteBuf = static_cast<const uint8_t *>(buffer);

    while (written < size)
    {
        uint64_t currentPhys = guestPhys + written;
        size_t chunkSize = (std::min)(
            size - written, static_cast<size_t>(Util::PageSize - (currentPhys & Util::PageOffsetMask)));

        auto tr = ResolveGuestPhysical(currentPhys, verbose);
        if (!tr.has_value())
            return false;

        if (!WriteHostBytes(tr->hostPointer, byteBuf + written, chunkSize))
        {
            {
                std::lock_guard<std::mutex> lock(cacheLock);
                physToHostPageCache.erase(currentPhys & Util::PageMask);
            }
            auto retry = ResolveGuestPhysical(currentPhys, verbose);
            if (!retry.has_value() || !WriteHostBytes(retry->hostPointer, byteBuf + written, chunkSize))
                return false;
        }
        written += chunkSize;
    }
    return true;
}

bool MemoryEngine::ReadGuestKernel(uint64_t kernelVa, void *buffer, size_t size, bool verbose)
{
    size_t copied = 0;
    uint8_t *byteBuf = static_cast<uint8_t *>(buffer);

    while (copied < size)
    {
        uint64_t currentVa = kernelVa + copied;
        size_t chunkSize = (std::min)(
            size - copied, static_cast<size_t>(Util::PageSize - (currentVa & Util::PageOffsetMask)));

        uint64_t currentPhys = 0;
        if (!TryConvertKernelVirtualToPhysical(currentVa, currentPhys))
            return false;

        auto tr = ResolveGuestPhysical(currentPhys, verbose);
        if (!tr.has_value())
            return false;

        if (!ReadHostBytes(tr->hostPointer, byteBuf + copied, chunkSize))
        {
            {
                std::lock_guard<std::mutex> lock(cacheLock);
                physToHostPageCache.erase(currentPhys & Util::PageMask);
            }
            auto retry = ResolveGuestPhysical(currentPhys, verbose);
            if (!retry.has_value() || !ReadHostBytes(retry->hostPointer, byteBuf + copied, chunkSize))
                return false;
        }
        copied += chunkSize;
    }
    return true;
}

bool MemoryEngine::ReadGuestUser(uint64_t guestCr3, uint64_t guestVa, void *buffer, size_t size, bool verbose)
{
    size_t copied = 0;
    uint8_t *byteBuf = static_cast<uint8_t *>(buffer);

    while (copied < size)
    {
        uint64_t currentVa = guestVa + copied;
        uint64_t pageOffset = currentVa & Util::PageOffsetMask;
        size_t chunkSize = (std::min)(size - copied, static_cast<size_t>(Util::PageSize - pageOffset));
        uint64_t currentVaPage = currentVa & Util::PageMask;
        uint64_t cr3Page = guestCr3 & Util::LongModePageFrameMask;

        uint64_t cachedHostPage = 0;
        bool cacheHit = false;
        {
            std::lock_guard<std::mutex> lock(cacheLock);
            auto it = gvaToHostPageCache.find({cr3Page, currentVaPage});
            if (it != gvaToHostPageCache.end())
            {
                cachedHostPage = it->second;
                cacheHit = true;
            }
        }

        if (cacheHit)
        {
            if (ReadHostBytes(cachedHostPage + pageOffset, byteBuf + copied, chunkSize))
            {
                copied += chunkSize;
                continue;
            }
            {
                std::lock_guard<std::mutex> lock(cacheLock);
                gvaToHostPageCache.erase({cr3Page, currentVaPage});
            }
        }

        bool readOk = false;
        for (int attempt = 0; attempt < 2 && !readOk; attempt++)
        {
            auto physResult = TranslateGuestVa(guestCr3, currentVa, verbose);
            if (!physResult.has_value())
            {
                std::lock_guard<std::mutex> lock(cacheLock);
                gvaToPhysicalPageCache.erase({cr3Page, currentVaPage});
                continue;
            }

            auto hostResult = MapPhysicalToHost(physResult.value(), verbose);
            if (!hostResult.has_value())
            {
                std::lock_guard<std::mutex> lock(cacheLock);
                gvaToPhysicalPageCache.erase({cr3Page, currentVaPage});
                physToHostPageCache.erase(physResult.value());
                continue;
            }

            if (ReadHostBytes(hostResult.value(), byteBuf + copied, chunkSize))
            {
                std::lock_guard<std::mutex> lock(cacheLock);
                gvaToHostPageCache[{cr3Page, currentVaPage}] = hostResult.value() & Util::PageMask;
                readOk = true;
                break;
            }

            {
                std::lock_guard<std::mutex> lock(cacheLock);
                gvaToHostPageCache.erase({cr3Page, currentVaPage});
                gvaToPhysicalPageCache.erase({cr3Page, currentVaPage});
                physToHostPageCache.erase(physResult.value());
            }
        }

        if (!readOk)
            return false;
        copied += chunkSize;
    }
    return true;
}

bool MemoryEngine::WriteGuestUser(uint64_t guestCr3, uint64_t guestVa, const void *buffer, size_t size,
                                  bool verbose)
{
    size_t written = 0;
    const uint8_t *byteBuf = static_cast<const uint8_t *>(buffer);

    while (written < size)
    {
        uint64_t currentVa = guestVa + written;
        uint64_t pageOffset = currentVa & Util::PageOffsetMask;
        size_t chunkSize = (std::min)(size - written, static_cast<size_t>(Util::PageSize - pageOffset));

        auto physResult = TranslateGuestVa(guestCr3, currentVa, verbose);
        if (!physResult.has_value())
            return false;

        auto hostResult = MapPhysicalToHost(physResult.value(), verbose);
        if (!hostResult.has_value())
            return false;

        if (!WriteHostBytes(hostResult.value(), byteBuf + written, chunkSize))
            return false;

        written += chunkSize;
    }
    return true;
}

std::optional<uint64_t> MemoryEngine::TranslateGuestVa(uint64_t guestCr3, uint64_t guestVa, bool verbose)
{
    uint64_t canonicalCheck = guestVa >> 47;
    if (canonicalCheck != 0 && canonicalCheck != 0x1FFFFULL)
        return std::nullopt;

    uint64_t cr3Page = guestCr3 & Util::LongModePageFrameMask;
    uint64_t vaPage = guestVa & Util::PageMask;

    {
        std::lock_guard<std::mutex> lock(cacheLock);
        auto it = gvaToPhysicalPageCache.find({cr3Page, vaPage});
        if (it != gvaToPhysicalPageCache.end())
            return it->second | (guestVa & Util::PageOffsetMask);
    }

    uint64_t pml4e = 0;
    if (!ReadGuestPhysical(cr3Page + ((guestVa >> 39) & 0x1FFULL) * sizeof(uint64_t), &pml4e, sizeof(pml4e),
                           verbose) ||
        (pml4e & Util::PresentBit) == 0)
        return std::nullopt;

    uint64_t pdptBase = pml4e & Util::LongModePageFrameMask;
    uint64_t pdpte = 0;
    if (!ReadGuestPhysical(pdptBase + ((guestVa >> 30) & 0x1FFULL) * sizeof(uint64_t), &pdpte, sizeof(pdpte),
                           verbose) ||
        (pdpte & Util::PresentBit) == 0)
        return std::nullopt;

    if ((pdpte & Util::PageSizeBit) != 0)
    {
        uint64_t resolved = (pdpte & Util::LargePage1GbMask) | (guestVa & 0x3FFFFFFFULL);
        std::lock_guard<std::mutex> lock(cacheLock);
        gvaToPhysicalPageCache[{cr3Page, vaPage}] = resolved & Util::PageMask;
        return resolved;
    }

    uint64_t pdBase = pdpte & Util::LongModePageFrameMask;
    uint64_t pde = 0;
    if (!ReadGuestPhysical(pdBase + ((guestVa >> 21) & 0x1FFULL) * sizeof(uint64_t), &pde, sizeof(pde),
                           verbose) ||
        (pde & Util::PresentBit) == 0)
        return std::nullopt;

    if ((pde & Util::PageSizeBit) != 0)
    {
        uint64_t resolved = (pde & Util::LargePage2MbMask) | (guestVa & 0x1FFFFFULL);
        std::lock_guard<std::mutex> lock(cacheLock);
        gvaToPhysicalPageCache[{cr3Page, vaPage}] = resolved & Util::PageMask;
        return resolved;
    }

    uint64_t ptBase = pde & Util::LongModePageFrameMask;
    uint64_t pte = 0;
    if (!ReadGuestPhysical(ptBase + ((guestVa >> 12) & 0x1FFULL) * sizeof(uint64_t), &pte, sizeof(pte),
                           verbose) ||
        (pte & Util::PresentBit) == 0)
        return std::nullopt;

    uint64_t resolvedFinal = (pte & Util::LongModePageFrameMask) | (guestVa & Util::PageOffsetMask);
    {
        std::lock_guard<std::mutex> lock(cacheLock);
        gvaToPhysicalPageCache[{cr3Page, vaPage}] = resolvedFinal & Util::PageMask;
    }
    return resolvedFinal;
}

std::optional<uint64_t> MemoryEngine::ReadMmCr3(uint64_t mmVa, bool verbose)
{
    uint64_t pgdKernelVa = 0;
    if (!ReadGuestKernel(mmVa + 0x50, &pgdKernelVa, sizeof(pgdKernelVa), verbose) || pgdKernelVa == 0)
        return std::nullopt;

    uint64_t pgdPhys = 0;
    if (!TryConvertKernelVirtualToPhysical(pgdKernelVa, pgdPhys))
        return std::nullopt;

    return pgdPhys;
}

bool MemoryEngine::TryConvertKernelVirtualToPhysical(uint64_t kernelVa, uint64_t &outPhys)
{
    outPhys = 0;
    if (kernelVa >= 0xFFFF888000000000ULL && kernelVa < 0xFFFFC88000000000ULL)
    {
        outPhys = kernelVa - 0xFFFF888000000000ULL;
        return true;
    }
    if (kernelVa >= 0xFFFF880000000000ULL && kernelVa < 0xFFFFC80000000000ULL)
    {
        outPhys = kernelVa - 0xFFFF880000000000ULL;
        return true;
    }
    if (kernelVa >= 0xFFFFFFFF80000000ULL && kernelVa < 0xFFFFFFFFFF000000ULL)
    {
        outPhys = kernelVa - 0xFFFFFFFF80000000ULL;
        return true;
    }
    return false;
}
