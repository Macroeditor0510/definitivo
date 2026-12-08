#pragma once
#include <string>
#include <functional>
#include <cstdint>

class BlueStacks
{
  public:
    struct Task
    {
        uint64_t taskAddr = 0;
        uint64_t mm = 0;
        uint32_t pid = 0;
        uint32_t tgid = 0;
        std::string comm;
        std::string cmdline;
    };

    struct TaskOffset
    {
        static constexpr int Mm = 0x4C0;
        static constexpr int Tasks = 0x470;
        static constexpr int Pid = 0x570;
        static constexpr int Tgid = 0x574;
        static constexpr int Comm = 0x720;
    };

    struct ListHeadOffset
    {
        static constexpr int Next = 0x0;
        static constexpr int Prev = 0x8;
    };

    struct MmOffset
    {
        static constexpr int Mmap = 0x0;
        static constexpr int ArgStart = 0x138;
        static constexpr int ArgEnd = 0x140;
    };

    struct VmaOffset
    {
        static constexpr int VmStart = 0x0;
        static constexpr int VmNext = 0x10;
        static constexpr int VmFile = 0xA0;
    };

    struct DentryOffset
    {
        static constexpr int DName = 0x20;
        static constexpr int DNameLen = 0x24;
        static constexpr int DNameName = 0x28;
        static constexpr int DIname = 0x38;
    };

    static constexpr uint64_t InitTask = 0xFFFFFFFF822147C0ULL;

  private:
    std::string packageName;
    Task taskValue;
    uint64_t guestCr3 = 0;

  public:
    BlueStacks() = default;

    bool Setup(const std::string &pkg, bool verbose = false,
               std::function<void(int, int)> onAttempt = nullptr);
    void Destroy();

    uint64_t GetCr3() const
    {
        return guestCr3;
    }
    uint64_t GetModuleBase(const std::string &moduleName, int mapIndex = 1, bool verbose = false);

  private:
    bool ReadTask(uint64_t task, Task &outTask, bool verbose);
    std::string ReadTaskComm(uint64_t task, bool verbose);
    std::string ReadTaskCmdline(uint64_t mm, uint64_t cr3Val, bool verbose);
    std::string ReadKernelString(uint64_t address, int maxLength, bool verbose);
    std::string ReadDentryName(uint64_t dentry, bool verbose);
    std::string ReadFileName(uint64_t file, bool verbose);
    int ScoreTask(const Task &task);
    bool FindTask(const std::string &pkg, Task &outTask, bool verbose);
    static bool MatchesLibraryName(const std::string &fileName, const std::string &wanted);
    static std::string SanitizeString(const std::string &input);
};
