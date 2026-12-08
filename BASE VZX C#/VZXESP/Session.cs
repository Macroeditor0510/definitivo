namespace VZXESP;

internal sealed class Session(NativeMemory memory)
{
    private GameFrame frame = GameFrame.Empty("Desconectado");
    private int legitEnabled, activeCount, failures, aimRegion;
    public AimRegion Region
    {
        set => Volatile.Write(ref aimRegion, (int)value);
    }
    public GameFrame Frame => Volatile.Read(ref frame);
    public bool LegitEnabled
    {
        set => Volatile.Write(ref legitEnabled, value ? 1 : 0);
    }

    public int ActiveCount => Volatile.Read(ref activeCount);
    public int Failures => Volatile.Read(ref failures);

    public async Task RunAsync(CancellationToken cancellation)
    {
        var reader = new GameReader(memory, memory.ImageBase);
        var aim = new AimLegit(memory);
        reader.OriginalHip = aim.OriginalHip;
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                try
                {
                    memory.Refresh();
                    var next = reader.Capture();
                    aim.Update(next.Match, next.Players.Select(p => p.Address), Volatile.Read(ref legitEnabled) != 0, (AimRegion)Volatile.Read(ref aimRegion));
                    Volatile.Write(ref activeCount, aim.ActiveCount);
                    Volatile.Write(ref failures, aim.Failures);
                    Volatile.Write(ref frame, next);
                }
                catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException)
                {
                    ulong match = 0;
                    try
                    {
                        match = reader.CurrentMatch();
                    }
                    catch (InvalidDataException) { }
                    aim.RestoreAll(match);
                    Volatile.Write(ref activeCount, 0);
                    // Bridge only a short failed read in the same match; never carry data across matches.
                    var previous = Frame;
                    if (match == 0 || match != previous.Match || Environment.TickCount64 - previous.Stamp > 80)
                        Volatile.Write(ref frame, GameFrame.Empty("Aguardando dados da partida"));
                }
                await Task.Delay(10, cancellation);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            ulong match = 0;
            try
            {
                memory.Refresh();
                match = reader.CurrentMatch();
            }
            catch (InvalidDataException) { }
            aim.RestoreAll(match);
            Volatile.Write(ref activeCount, 0);
            Volatile.Write(ref frame, GameFrame.Empty("Desconectado"));
        }
    }
}
