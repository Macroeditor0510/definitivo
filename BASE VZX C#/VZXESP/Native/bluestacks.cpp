#include "bluestacks.hpp"
#include "memory.hpp"
#include <thread>
#include <chrono>
#include <algorithm>
#include <vector>

bool BlueStacks::Setup(const std::string &pkg, bool verbose, std::function<void(int, int)> onAttempt)
{
    packageName = pkg;
    taskValue = {};
    guestCr3 = 0;

    Memory::Destroy();

    for (int attempt = 1; attempt <= 20; attempt++)
    {
        if (onAttempt)
            onAttempt(attempt, 20);
        Memory::ClearCr3();

        if (Memory::Setup(verbose))
        {
            if (FindTask(packageName, taskValue, verbose))
            {
                guestCr3 = Memory::GetCr3(taskValue.mm);
                if (guestCr3 != 0)
                {
                    Memory::SetCr3(guestCr3);
                    return true;
                }
            }
        }

        Memory::Destroy();
        if (attempt < 20)
            std::this_thread::sleep_for(std::chrono::milliseconds(500));
    }

    packageName.clear();
    taskValue = {};
    guestCr3 = 0;
    return false;
}

void BlueStacks::Destroy()
{
    packageName.clear();
    taskValue = {};
    guestCr3 = 0;
    Memory::Destroy();
}

uint64_t BlueStacks::GetModuleBase(const std::string &moduleName, int mapIndex, bool verbose)
{
    if (taskValue.mm == 0 || guestCr3 == 0 || mapIndex == 0)
        return 0;

    uint64_t currentVma = 0;
    if (!Memory::ReadKernel<uint64_t>(taskValue.mm + MmOffset::Mmap, currentVma, verbose))
        return 0;

    std::vector<uint64_t> seenVmas;
    std::vector<uint64_t> moduleBases;
    uint64_t matchedFile = 0;

    while (currentVma != 0 && seenVmas.size() < 8192)
    {
        if (std::find(seenVmas.begin(), seenVmas.end(), currentVma) != seenVmas.end())
            break;

        seenVmas.push_back(currentVma);

        uint64_t vmStart = 0, vmNext = 0, vmFile = 0;
        if (!Memory::ReadKernel<uint64_t>(currentVma + VmaOffset::VmStart, vmStart, verbose) ||
            !Memory::ReadKernel<uint64_t>(currentVma + VmaOffset::VmNext, vmNext, verbose) ||
            !Memory::ReadKernel<uint64_t>(currentVma + VmaOffset::VmFile, vmFile, verbose))
            break;

        if (vmFile != 0)
        {
            std::string fileName = ReadFileName(vmFile, verbose);
            bool fileMatch = MatchesLibraryName(fileName, moduleName);

            if (fileMatch && matchedFile == 0)
                matchedFile = vmFile;

            if (fileMatch || (matchedFile != 0 && vmFile == matchedFile))
            {
                if (std::find(moduleBases.begin(), moduleBases.end(), vmStart) == moduleBases.end())
                    moduleBases.push_back(vmStart);
            }
        }

        if (vmNext == 0 || vmNext == currentVma)
            break;

        currentVma = vmNext;
    }

    if (moduleBases.size() < static_cast<size_t>(mapIndex))
        return 0;

    return moduleBases[mapIndex - 1];
}

bool BlueStacks::ReadTask(uint64_t task, Task &outTask, bool verbose)
{
    outTask.taskAddr = task;

    if (!Memory::ReadKernel<uint64_t>(task + TaskOffset::Mm, outTask.mm, verbose) ||
        !Memory::ReadKernel<uint32_t>(task + TaskOffset::Pid, outTask.pid, verbose) ||
        !Memory::ReadKernel<uint32_t>(task + TaskOffset::Tgid, outTask.tgid, verbose))
        return false;

    outTask.comm = ReadTaskComm(task, verbose);
    if (outTask.comm.empty())
        return false;

    if (outTask.mm != 0 && MemoryEngine::Util::IsLikelyGuestKernelPointer(outTask.mm))
    {
        uint64_t taskCr3 = Memory::GetCr3(outTask.mm);
        if (taskCr3 != 0)
            outTask.cmdline = ReadTaskCmdline(outTask.mm, taskCr3, verbose);
    }

    return true;
}

std::string BlueStacks::ReadTaskComm(uint64_t task, bool verbose)
{
    char comm[17] = {0};
    if (!Memory::ReadKernelBytes(task + TaskOffset::Comm, comm, 16, verbose))
        return "";
    return SanitizeString(comm);
}

std::string BlueStacks::ReadTaskCmdline(uint64_t mm, uint64_t cr3Val, bool verbose)
{
    uint64_t argStart = 0, argEnd = 0;
    if (!Memory::ReadKernel<uint64_t>(mm + MmOffset::ArgStart, argStart, verbose) ||
        !Memory::ReadKernel<uint64_t>(mm + MmOffset::ArgEnd, argEnd, verbose) || argStart == 0 ||
        argEnd == 0 || argEnd <= argStart)
        return "";

    uint64_t span = argEnd - argStart;
    if (span > 0x2000)
        span = 0x2000;
    if (span == 0)
        return "";

    std::vector<char> data(span + 1, 0);
    if (!Memory::ReadUserBytes(cr3Val, argStart, data.data(), span, verbose))
        return "";

    return SanitizeString(data.data());
}

std::string BlueStacks::ReadKernelString(uint64_t address, int maxLength, bool verbose)
{
    if (address == 0 || maxLength == 0)
        return "";
    std::vector<char> data(maxLength + 1, 0);
    if (!Memory::ReadKernelBytes(address, data.data(), maxLength, verbose))
        return "";
    return SanitizeString(data.data());
}

std::string BlueStacks::ReadDentryName(uint64_t dentry, bool verbose)
{
    std::vector<uint8_t> buf(128, 0);
    if (!Memory::ReadKernelBytes(dentry, buf.data(), 128, verbose))
        return "";

    uint32_t dNameLen = *reinterpret_cast<uint32_t *>(&buf[DentryOffset::DNameLen]);
    uint64_t dNameName = *reinterpret_cast<uint64_t *>(&buf[DentryOffset::DNameName]);

    if (dNameLen > 0 && dNameLen <= 256 && dNameName != 0)
    {
        std::string name = ReadKernelString(dNameName, static_cast<int>(dNameLen), verbose);
        if (!name.empty())
            return name;
    }

    char iname[33] = {0};
    memcpy(iname, &buf[DentryOffset::DIname], 32);
    return SanitizeString(iname);
}

std::string BlueStacks::ReadFileName(uint64_t file, bool verbose)
{
    std::vector<uint8_t> fileBuf(128, 0);
    if (!Memory::ReadKernelBytes(file, fileBuf.data(), 128, verbose))
        return "";

    uint64_t dentry = *reinterpret_cast<uint64_t *>(&fileBuf[0x18]);
    if (dentry == 0)
        return "";

    return ReadDentryName(dentry, verbose);
}

int BlueStacks::ScoreTask(const Task &task)
{
    if (packageName.empty())
        return 1;

    int score = 0;

    auto iequals = [](const std::string &a, const std::string &b)
    {
        return std::equal(a.begin(), a.end(), b.begin(), b.end(),
                          [](char a, char b) { return tolower(a) == tolower(b); });
    };

    if (!task.cmdline.empty())
    {
        if (iequals(task.cmdline, packageName))
            score = (std::max)(score, 100);
        else if (task.cmdline.find(packageName) != std::string::npos)
            score = (std::max)(score, 90);
        else if (packageName.find(task.cmdline) != std::string::npos)
            score = (std::max)(score, 80);
    }

    if (iequals(task.comm, packageName))
        score = (std::max)(score, 60);
    else if (!task.comm.empty() && packageName.rfind(task.comm, 0) == 0)
        score = (std::max)(score, 50);

    if (task.pid == task.tgid && score > 0)
        score++;

    return score;
}

bool BlueStacks::FindTask(const std::string &pkg, Task &outTask, bool verbose)
{
    outTask = {};

    uint64_t initTasksHead = InitTask + TaskOffset::Tasks;
    uint64_t initTasksNext = 0, initTasksPrev = 0;

    if (!Memory::ReadKernel<uint64_t>(initTasksHead + ListHeadOffset::Next, initTasksNext, verbose) ||
        !Memory::ReadKernel<uint64_t>(initTasksHead + ListHeadOffset::Prev, initTasksPrev, verbose))
        return false;

    std::vector<uint64_t> seenHeads;
    Task bestTask{};
    int bestScore = 0;

    auto walk = [&](uint64_t startHead, bool reverse)
    {
        uint64_t currentHead = startHead;
        while (currentHead != 0 && currentHead != initTasksHead && seenHeads.size() < 4096)
        {
            if (currentHead < static_cast<uint64_t>(TaskOffset::Tasks))
                break;

            if (std::find(seenHeads.begin(), seenHeads.end(), currentHead) != seenHeads.end())
                break;

            seenHeads.push_back(currentHead);
            uint64_t taskAddr = currentHead - TaskOffset::Tasks;

            Task currentTask;
            if (ReadTask(taskAddr, currentTask, verbose) && currentTask.mm != 0 &&
                MemoryEngine::Util::IsLikelyGuestKernelPointer(currentTask.mm))
            {
                int currentScore = ScoreTask(currentTask);
                if (currentScore > bestScore)
                {
                    bestScore = currentScore;
                    bestTask = currentTask;
                }
            }

            uint64_t nextHead = 0;
            int linkOffset = reverse ? ListHeadOffset::Prev : ListHeadOffset::Next;
            if (!Memory::ReadKernel<uint64_t>(currentHead + linkOffset, nextHead, false))
                break;

            if (nextHead == 0 || nextHead == currentHead)
                break;

            currentHead = nextHead;
        }
    };

    walk(initTasksNext, false);
    walk(initTasksPrev, true);

    if (bestScore == 0 || bestTask.mm == 0 || !MemoryEngine::Util::IsLikelyGuestKernelPointer(bestTask.mm))
        return false;

    outTask = bestTask;
    return true;
}

bool BlueStacks::MatchesLibraryName(const std::string &fileName, const std::string &wanted)
{
    if (fileName.empty() || wanted.empty())
        return false;
    return std::equal(fileName.begin(), fileName.end(), wanted.begin(), wanted.end(),
                      [](char a, char b) { return tolower(a) == tolower(b); });
}

std::string BlueStacks::SanitizeString(const std::string &input)
{
    std::string out;
    for (char c : input)
    {
        if (c >= 32 && c < 127)
            out.push_back(c);
    }
    return out;
}
