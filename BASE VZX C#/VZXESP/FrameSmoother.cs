using System.Numerics;
namespace VZXESP;

// Smooth positions only. Use the current camera without interpolation so camera motion stays aligned.
internal sealed class FrameSmoother
{
    private GameFrame previous = GameFrame.Empty("");
    private long lastTick;

    public GameFrame Update(GameFrame current)
    {
        long now = Environment.TickCount64;
        float blend = 1 - MathF.Exp(-Math.Clamp(now - lastTick, 1, 100) / 18f);
        lastTick = now;
        if (current.Match == 0 || current.Match != previous.Match || now - current.Stamp > 200)
        {
            previous = current;
            return current;
        }
        var old = previous.Players.ToDictionary(p => p.Address);
        var players = current.Players.Select(p =>
        {
            if (!old.TryGetValue(p.Address, out var before) || Vector3.DistanceSquared(before.Feet, p.Feet) > 1)
                return p;
            var bones = p.Skeleton.Select((b, i) => before.Skeleton.Length == p.Skeleton.Length
                ? new BoneSegment(Vector3.Lerp(before.Skeleton[i].Start, b.Start, blend), Vector3.Lerp(before.Skeleton[i].End, b.End, blend)) : b).ToArray();
            return p with
            {
                Head = Vector3.Lerp(before.Head, p.Head, blend),
                Feet = Vector3.Lerp(before.Feet, p.Feet, blend),
                Skeleton = bones
            };
        }).ToArray();
        previous = current with
        {
            Players = players
        };
        return previous;
    }
}
