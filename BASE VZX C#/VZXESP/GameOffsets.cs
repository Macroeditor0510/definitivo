namespace VZXESP;

// Perfil do Compact: Free Fire 1.132.1 ARM64/V8A. Ponteiros de oito bytes.
internal static class GameOffsets
{
    public const ulong GameClassRva = 0xA72E4E0, StaticFields = 0xB8, CurrentGame = 8, Match = 0x90;
    public const ulong LocalPlayer = 0xD8, Entities = 0x128, CachedTransform = 0x58, Team = 0x430;
    public const ulong DataPool = 0x70, AvatarManager = 0x770, Avatar = 0x138, Visible = 0x101;
    public const ulong FollowCamera = 0x690, ManagedCamera = 0x30, NativePointer = 0x10;
    public const ulong View = 0x80, Projection = 0xC0, Head = 0x6A0;
    public const ulong Name = 0x490, OriginalName = 0x498, IsBot = 0x4A0;
    public const ulong Neck = 0x6B0, Hip = 0x6A8, LeftShoulder = 0x708, RightShoulder = 0x710;
    public const ulong LeftElbow = 0x730, RightElbow = 0x728, LeftWrist = 0x720, RightWrist = 0x718;
    public const ulong LeftAnkle = 0x6D8, RightAnkle = 0x6E0, LeftFoot = 0x6E8, RightFoot = 0x6F0;
    public const ulong LegitDestination = 0x6A8, LegitSource = 0x708;
    public const uint DestinationToken = 0x0403D72E, SourceToken = 0x0403D73A;
}
