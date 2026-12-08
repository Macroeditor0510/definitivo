using System.Numerics;
using System.Runtime.InteropServices;

namespace VZXESP;

internal sealed record BoneSegment(Vector3 Start, Vector3 End);
internal sealed record PlayerData(ulong Address, Vector3 Head, Vector3 Feet, ushort Health, float Distance)
{
    public string Name { get; init; } = "";
    public bool IsTraining
    {
        get; init;
    }
    public ushort MaxHealth
    {
        get; init;
    }

    public bool IsBot
    {
        get; init;
    }

    public BoneSegment[] Skeleton { get; init; } = [];
}
internal sealed record GameFrame(ulong Match, Matrix4x4 Matrix, PlayerData[] Players, long Stamp, string Status)
{
    public static GameFrame Empty(string status) => new(0, default, [], Environment.TickCount64, status);
}

internal sealed class GameReader(IMemory memory, ulong imageBase)
{
    private readonly Dictionary<ulong, (ulong Text, string Value, long Stamp)> names = [];
    private readonly TrainingTargets training = new(memory);
    private ulong previousMatch;
    internal Action<ulong, string>? EntityAudit
    {
        get; set;
    }
    internal Func<ulong, ulong, ulong?>? OriginalHip
    {
        get; set;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Trs
    {
        public Vector4 Position; public Quaternion Rotation; public Vector4 Scale;
    }

    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private ulong CurrentGame()
    {
        var klass = memory.Pointer(memory.Pointer(imageBase + GameOffsets.GameClassRva));
        return memory.Pointer(memory.Pointer(klass + GameOffsets.StaticFields) + GameOffsets.CurrentGame);
    }

    public ulong CurrentMatch() => memory.Pointer(CurrentGame() + GameOffsets.Match);

    private Vector3 Position(ulong managedTransform)
    {
        var native = memory.Pointer(managedTransform + 0x10);
        var hierarchy = memory.Pointer(native + 0x38);
        var index = memory.Get<int>(native + 0x40);
        if (index < 0 || index > 100000)
            throw new InvalidDataException("Índice de Transform inválido.");
        var matrices = memory.Pointer(hierarchy + 0x18);
        var parents = memory.Pointer(hierarchy + 0x20);
        var value = memory.Get<Trs>(matrices + (ulong)index * 48);
        var result = new Vector3(value.Position.X, value.Position.Y, value.Position.Z);
        int parent = memory.Get<int>(parents + (ulong)index * 4), depth = 0;
        while (parent >= 0)
        {
            if (++depth > 96 || parent > 100000 || parent == index)
                throw new InvalidDataException("Hierarquia inválida.");
            value = memory.Get<Trs>(matrices + (ulong)parent * 48);
            result = Vector3.Transform(result * new Vector3(value.Scale.X, value.Scale.Y, value.Scale.Z), value.Rotation)
                + new Vector3(value.Position.X, value.Position.Y, value.Position.Z);
            parent = memory.Get<int>(parents + (ulong)parent * 4);
        }
        return Finite(result) ? result : throw new InvalidDataException("Posição inválida.");
    }

    private ushort Attribute(ulong player, uint index)
    {
        var pool = memory.Pointer(player + GameOffsets.DataPool);
        var array = memory.Pointer(pool + 0x10);
        int count = memory.Get<int>(pool + 0x18);
        var length = memory.Get<ulong>(array + 0x18);
        if (count <= index || count > 100000 || length <= index || length > 100000)
            throw new InvalidDataException("Atributos inválidos.");
        return memory.Get<ushort>(memory.Pointer(array + 0x20 + index * 8) + 0x18);
    }

    private string ReadName(ulong player)
    {
        foreach (var offset in new[] { GameOffsets.Name, GameOffsets.OriginalName })
        {
            if (!memory.Read(player + offset, out ulong text) || !MemoryExtensions.IsPointer(text))
                continue;
            if (names.TryGetValue(player, out var cached) && cached.Text == text && Environment.TickCount64 - cached.Stamp < 1000)
                return cached.Value;
            if (!memory.Read(text + 0x10, out int length) || length < 1 || length > 128)
                continue;
            var characters = new char[length];
            bool valid = true;
            for (int i = 0; i < length; ++i)
            {
                if (!memory.Read(text + 0x14 + (ulong)i * 2, out ushort value))
                {
                    valid = false;
                    break;
                }
                characters[i] = (char)value;
            }
            if (!valid)
                continue;
            string name = new(characters.Where(c => !char.IsControl(c)).ToArray());
            if (string.IsNullOrWhiteSpace(name))
                continue;
            names[player] = (text, name, Environment.TickCount64);
            return name;
        }
        return "";
    }

    private BoneSegment[] ReadSkeleton(ulong player, Vector3 head, Vector3 feet, ulong? originalHip)
    {
        var points = new Dictionary<ulong, Vector3> { [GameOffsets.Head] = head };
        foreach (var offset in new[] { GameOffsets.Neck, GameOffsets.Hip, GameOffsets.LeftShoulder, GameOffsets.RightShoulder,
            GameOffsets.LeftElbow, GameOffsets.RightElbow, GameOffsets.LeftWrist, GameOffsets.RightWrist,
            GameOffsets.LeftAnkle, GameOffsets.RightAnkle, GameOffsets.LeftFoot, GameOffsets.RightFoot })
        {
            try
            {
                var node = offset == GameOffsets.Hip && originalHip.HasValue ? originalHip.Value : memory.Pointer(player + offset);
                var position = Position(memory.Pointer(node + 0x10));
                if (Vector3.Distance(position, feet) <= 4)
                    points[offset] = position;
            }
            catch (InvalidDataException) { }
        }
        (ulong From, ulong To)[] edges = [
            (GameOffsets.Head, GameOffsets.Neck), (GameOffsets.Neck, GameOffsets.Hip),
            (GameOffsets.Neck, GameOffsets.LeftShoulder), (GameOffsets.LeftShoulder, GameOffsets.LeftElbow), (GameOffsets.LeftElbow, GameOffsets.LeftWrist),
            (GameOffsets.Neck, GameOffsets.RightShoulder), (GameOffsets.RightShoulder, GameOffsets.RightElbow), (GameOffsets.RightElbow, GameOffsets.RightWrist),
            (GameOffsets.Hip, GameOffsets.LeftAnkle), (GameOffsets.LeftAnkle, GameOffsets.LeftFoot),
            (GameOffsets.Hip, GameOffsets.RightAnkle), (GameOffsets.RightAnkle, GameOffsets.RightFoot)];
        var segments = new List<BoneSegment>();
        foreach (var edge in edges)
            if (points.TryGetValue(edge.From, out var start) && points.TryGetValue(edge.To, out var end)
                && Vector3.Distance(start, end) is > .005f and < 2.2f)
                segments.Add(new(start, end));
        return [.. segments];
    }

    public GameFrame Capture()
    {
        var game = CurrentGame();
        var match = memory.Pointer(game + GameOffsets.Match);
        var local = memory.Pointer(match + GameOffsets.LocalPlayer);
        if (previousMatch != match)
        {
            names.Clear();
            training.Reset();
            previousMatch = match;
        }
        var origin = Position(memory.Pointer(local + GameOffsets.CachedTransform));
        var follow = memory.Pointer(local + GameOffsets.FollowCamera);
        var camera = memory.Pointer(memory.Pointer(follow + GameOffsets.ManagedCamera) + GameOffsets.NativePointer);
        var view = memory.Get<Matrix4x4>(camera + GameOffsets.View);
        var projection = memory.Get<Matrix4x4>(camera + GameOffsets.Projection);
        if (!float.IsFinite(view.M44) || !float.IsFinite(projection.M34) || Math.Abs(view.M44 - 1) > .01f || Math.Abs(projection.M34 + 1) > .01f)
            throw new InvalidDataException("Aguardando câmera da partida.");
        var dictionary = memory.Pointer(match + GameOffsets.Entities);
        var entries = memory.Pointer(dictionary + 0x18);
        int count = memory.Get<int>(dictionary + 0x20);
        var length = memory.Get<ulong>(entries + 0x18);
        if (count < 0 || count > 1000 || length < (ulong)count || length > 100000)
            throw new InvalidDataException("Lista de jogadores inválida.");
        int localTeam = memory.Get<int>(local + GameOffsets.Team);
        var seen = new HashSet<ulong>();
        var candidates = new List<(ulong Entity, bool Training)>();
        for (int i = 0; i < count; ++i)
        {
            var entry = entries + 0x20 + (ulong)i * 40;
            if (!memory.Read(entry, out int hash) || hash < 0
                || !memory.Read(entry + 32, out ulong entity) || !MemoryExtensions.IsPointer(entity))
                continue;
            candidates.Add((entity, false));
        }
        var trainingEntities = training.Enumerate(game).ToHashSet();
        candidates.AddRange(trainingEntities.Select(entity => (entity, true)));
        var players = new List<PlayerData>();
        foreach (var candidate in candidates)
        {
            ulong player = candidate.Entity;
            if (player == local || !seen.Add(player))
                continue;
            bool isTraining = candidate.Training || trainingEntities.Contains(player);
            string stage = "avatar";
            try
            {
                var manager = memory.Pointer(player + GameOffsets.AvatarManager);
                var avatar = memory.Pointer(manager + GameOffsets.Avatar);
                byte visible = memory.Get<byte>(avatar + GameOffsets.Visible);
                if (visible != 1)
                {
                    EntityAudit?.Invoke(player, $"avatar invisivel: {visible}");
                    continue;
                }
                stage = "equipe";
                int team = memory.Get<int>(player + GameOffsets.Team);
                if (!isTraining && team > 0 && localTeam > 0 && team == localTeam)
                {
                    EntityAudit?.Invoke(player, $"mesma equipe: {team}, local: {localTeam}");
                    continue;
                }
                stage = "vida";
                ushort hp = Attribute(player, 0), maximum = Attribute(player, 1);
                if (hp == 0 || hp > maximum || maximum > 32767)
                {
                    EntityAudit?.Invoke(player, $"vida invalida: {hp}/{maximum}");
                    continue;
                }
                stage = "transform";
                var head = Position(memory.Pointer(memory.Pointer(player + GameOffsets.Head) + 0x10));
                var feet = Position(memory.Pointer(player + GameOffsets.CachedTransform));
                float height = Vector3.Distance(head, feet), distance = Vector3.Distance(origin, head);
                if (!float.IsFinite(distance) || height < .3f || height > 3.5f || distance < .5f || distance > 500)
                {
                    EntityAudit?.Invoke(player, $"geometria: altura {height}, distancia {distance}");
                    continue;
                }
                memory.Read(player + GameOffsets.IsBot, out byte bot);
                players.Add(new(player, head, feet, hp, distance)
                {
                    MaxHealth = maximum,
                    Name = ReadName(player),
                    IsBot = isTraining || bot == 1,
                    IsTraining = isTraining,
                    Skeleton = ReadSkeleton(player, head, feet, OriginalHip?.Invoke(player, match))
                });
            }
            catch (InvalidDataException ex) { EntityAudit?.Invoke(player, stage + ": " + ex.Message); }
        }
        if (names.Count > 2000)
            names.Clear();
        return new(match, Matrix4x4.Multiply(view, projection), [.. players], Environment.TickCount64, "Conectado");
    }

    public static bool Project(Vector3 world, Matrix4x4 matrix, Size viewport, out PointF point)
    {
        var clip = Vector4.Transform(new Vector4(world, 1), matrix);
        point = default;
        if (!float.IsFinite(clip.W) || clip.W < .05f)
            return false;
        float x = (clip.X / clip.W + 1) * viewport.Width * .5f, y = (1 - clip.Y / clip.W) * viewport.Height * .5f;
        if (!float.IsFinite(x) || !float.IsFinite(y))
            return false;
        point = new(x, y);
        return true;
    }
}
