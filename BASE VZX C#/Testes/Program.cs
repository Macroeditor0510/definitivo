using System.Numerics;
using System.Runtime.InteropServices;
using VZXESP;

internal sealed class MockMemory : IMemory
{
    public ulong Cr3 { get; set; } = 0x1000;
    public readonly Dictionary<ulong, byte> Bytes = [];
    public int Writes;
    public bool FailAfterWrite;
    public void Seed<T>(ulong address, T value) where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref value, 1));
        for (int i = 0; i < bytes.Length; ++i) Bytes[address + (ulong)i] = bytes[i];
    }

    public bool Read<T>(ulong address, out T value) where T : unmanaged
    {
        value = default;var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref value, 1));
        for (int i = 0; i < bytes.Length; ++i) { if (!Bytes.TryGetValue(address + (ulong)i, out var b)) return false;bytes[i] = b; }
        return true;
    }

    public bool Write(ulong address, ulong value) { ++Writes;Seed(address, value);return !FailAfterWrite; }
}

internal static class Tests
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    [STAThread]

    private static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--schema")
        {
            var live = new VZXESP.NativeMemory();
            var rows = new List<object>();
            try
            {
                live.Connect();live.Refresh();
                var frame = new GameReader(live, live.ImageBase).Capture();
                foreach (var player in frame.Players)
                {
                    ulong ownerClass = live.Pointer(player.Address);
                    for (int depth = 0; depth < 24 && VZXESP.MemoryExtensions.IsPointer(ownerClass); depth++)
                    {
                        ulong list = live.Pointer(ownerClass + 0x80);
                        for (uint j = 0; j < 4096; j++)
                        {
                            ulong entry = list + j * 0x20;
                            if (!live.Read(entry + 0x10, out ulong owner) || owner != ownerClass) break;
                            if (!live.Read(entry + 0x18, out uint offset) || offset is not (0x6A0 or 0x6A8 or 0x6B0 or 0x708 or 0x710)) continue;
                            live.Read(entry, out ulong text);string name = "";
                            for (ulong c = 0; c < 128 && live.Read(text + c, out byte b) && b != 0; c++) name += (char)b;
                            live.Read(player.Address + offset, out ulong node);
                            rows.Add(new { player = $"{player.Address:X}", offset = $"{offset:X}", name, stringAligned = (text & 7) == 0, node = $"{node:X}" });
                        }
                        if (!live.Read(ownerClass + 0x58, out ownerClass)) break;
                    }
                }
            }
            catch (Exception ex) { rows.Add(new { error = ex.Message }); }
            finally { live.Disconnect(); }
            File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(rows, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            return;
        }
        const ulong entity = 0x7A5000010000, klass = entity + 0x10000, original = entity + 0x20000, source = entity + 0x30000, root = entity + 0x40000, fields = entity + 0x50000, type = entity + 0x60000, match = entity + 0x70000;
        var m = new MockMemory();m.Seed(entity, klass);m.Seed(entity + 0x58, root);m.Seed(entity + 0x6A8, original);m.Seed(entity + 0x708, source);
        const ulong sentinel = 0x8877665544332211;m.Seed(entity + 0x6B0, sentinel);
        foreach (var node in new[] { original, source }) { m.Seed(node + 0x10, node + 0x100);m.Seed(node + 0x110, node + 0x200); }
        m.Seed(klass + 0x80, fields);m.Seed(klass + 0x58, 0UL);m.Seed(type + 8, (uint)(0x12 << 16));
        for (uint i = 0; i < 2; ++i)
        {
            var entry = fields + i * 0x20;m.Seed(entry + 0x10, klass);m.Seed(entry + 8, type);
            m.Seed(entry + 0x18, i == 0 ? 0x6A8u : 0x708u);m.Seed(entry + 0x1C, i == 0 ? GameOffsets.DestinationToken : GameOffsets.SourceToken);
        }
        m.Seed(fields + 0x50, 0UL);
        var aim = new AimLegit(m);aim.Update(match, [entity], true);
        Check(m.Get<ulong>(entity + 0x6A8) == source && aim.ActiveCount == 1, "Aplicação ARM64");
        Check(aim.OriginalHip(entity, match) == original && aim.OriginalHip(entity, match + 8) == null, "Skeleton perdeu referencia original do quadril");
        Check(m.Get<ulong>(entity + 0x6B0) == sentinel, "Escrita alterou campo vizinho");
        aim.Update(match, [entity], false);Check(m.Get<ulong>(entity + 0x6A8) == original && aim.PendingRestorations == 0, "Restauração");
        const ulong headNode = entity + 0x80000, fieldName = entity + 0x90003;
        m.Seed(entity + GameOffsets.Head, headNode);
        m.Seed(headNode + 0x10, headNode + 0x100);
        m.Seed(headNode + 0x110, headNode + 0x200);
        m.Seed(fields + 0x50, klass);
        m.Seed(fields + 0x48, type);
        m.Seed(fields + 0x58, (uint)GameOffsets.Head);
        m.Seed(fields + 0x40, fieldName);
        var expectedName = "GBKFHDFCPMD";
        for (int n = 0; n <= expectedName.Length; n++) m.Seed(fieldName + (ulong)n, n == expectedName.Length ? (byte)0 : (byte)expectedName[n]);
        m.Seed(fields + 0x70, 0UL);
        aim.Update(match, [entity], true, AimRegion.Head);
        Check(m.Get<ulong>(entity + GameOffsets.LegitDestination) == headNode, "Selecao da cabeca nao aplicada");
        aim.Update(match, [entity], true, AimRegion.LeftShoulder);
        Check(m.Get<ulong>(entity + GameOffsets.LegitDestination) == source, "Troca de regiao falhou");
        aim.RestoreAll(match);
        Check(m.Get<ulong>(entity + GameOffsets.LegitDestination) == original, "Troca de regiao perdeu original");
        m.Seed(fieldName, (byte)'X');
        aim.Update(match, [entity], true, AimRegion.Head);
        Check(m.Get<ulong>(entity + GameOffsets.LegitDestination) == original && aim.Failures == 1, "Campo de regiao invalido aceito");
        aim.RestoreAll(match);
        foreach (var choice in new[]
        {
            (Region: AimRegion.Head, Offset: GameOffsets.Head, Name: "GBKFHDFCPMD"),
            (Region: AimRegion.Neck, Offset: GameOffsets.Neck, Name: "FFFPCADFFGA"),
            (Region: AimRegion.RightShoulder, Offset: GameOffsets.RightShoulder, Name: "FOELKAHABCD")
        })
        {
            m.Seed(fields + 0x58, (uint)choice.Offset);
            m.Seed(entity + choice.Offset, headNode);
            for (int n = 0; n <= choice.Name.Length; n++) m.Seed(fieldName + (ulong)n, n == choice.Name.Length ? (byte)0 : (byte)choice.Name[n]);
            aim.Update(match, [entity], true, choice.Region);
            Check(aim.ActiveCount == 1 && aim.Failures == 0 && m.Get<ulong>(entity + GameOffsets.LegitDestination) == headNode, "Regiao com nome desalinhado falhou: " + choice.Region);
            aim.RestoreAll(match);
            Check(m.Get<ulong>(entity + GameOffsets.LegitDestination) == original, "Restauracao da regiao falhou: " + choice.Region);
        }
        m.FailAfterWrite = true;aim.Update(match, [entity], true);Check(aim.Failures == 1 && aim.PendingRestorations == 1, "Original perdido na falha de escrita");
        m.FailAfterWrite = false;aim.RestoreAll(match);Check(m.Get<ulong>(entity + 0x6A8) == original, "Recuperação após falha");
        aim.Update(match, [entity], true);m.Seed(entity, klass + 0x100);int before = m.Writes;aim.RestoreAll(match);Check(m.Writes == before, "Escrita em entidade reutilizada");
        m.Seed(entity, klass);m.Seed(entity + 0x6A8, original);m.Seed(fields + 0x1C, 0u);
        var bad = new AimLegit(m);before = m.Writes;bad.Update(match, [entity], true);Check(m.Writes == before && bad.Failures == 1, "Token inválido aceito");
        Check(GameReader.Project(Vector3.Zero, Matrix4x4.Identity, new Size(800, 600), out var point) && point == new PointF(400, 300), "Projeção no centro");
        var behind = Matrix4x4.Identity;behind.M44 = -1;Check(!GameReader.Project(Vector3.Zero, behind, new Size(800, 600), out _), "Alvo atrás da câmera");
        using (var bitmap = new Bitmap(320, 240, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
        using (var canvas = Graphics.FromImage(bitmap))
        {
            var frame = new GameFrame(match, Matrix4x4.Identity, [new PlayerData(entity, new Vector3(-.3f, .5f, 0), new Vector3(-.3f, -.4f, 0), 200, 10)], Environment.TickCount64, "Teste");
            EspRenderer.Draw(canvas, frame, bitmap.Size, true, true);bool partialAlpha = false, green = false, white = false;
            for (int y = 0; y < bitmap.Height; ++y) for (int x = 0; x < bitmap.Width; ++x)
            {
                var pixel = bitmap.GetPixel(x, y);if (pixel.A == 0) continue;
                partialAlpha |= pixel.A < 255;green |= pixel.G > pixel.R + 60 && pixel.G > pixel.B + 60;
                white |= pixel.R > 220 && Math.Abs(pixel.R - pixel.G) < 3 && Math.Abs(pixel.R - pixel.B) < 3;
                Check(!(pixel.R > pixel.G + 50 && pixel.B > pixel.G + 50), "Borda magenta no desenho");
            }
            Check(partialAlpha && green && white && bitmap.GetPixel(0, 0).A == 0, "Alpha ou antialiasing incorreto");
            EspRenderer.Draw(canvas, GameFrame.Empty(""), bitmap.Size, true, true);
            Check(bitmap.GetPixel(112, 168).A == 0, "Frame vazio deixou desenho antigo");
            var richPlayer = new PlayerData(entity, new Vector3(-.3f, .5f, 0), new Vector3(-.3f, -.4f, 0), 100, 10)
            {
                Name = "João", MaxHealth = 200,
                Skeleton = [new BoneSegment(new Vector3(-.3f, .5f, 0), new Vector3(-.3f, -.4f, 0))]
            };
            foreach (var option in new[] { (true, false, false), (false, true, false), (false, false, true) })
            {
                var testFrame = new GameFrame(match, Matrix4x4.Identity, [richPlayer], Environment.TickCount64, "Teste");
                EspRenderer.Draw(canvas, testFrame, bitmap.Size, false, false, option.Item1, option.Item2, option.Item3);
                var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), System.Drawing.Imaging.ImageLockMode.ReadOnly, bitmap.PixelFormat);
                var pixels = new byte[data.Stride * data.Height];Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);bitmap.UnlockBits(data);
                Check(Enumerable.Range(0, pixels.Length / 4).Any(i => pixels[i * 4 + 3] > 0), "Name/Health/Skeleton sem desenho");
            }
            EspRenderer.Draw(canvas, new GameFrame(match, Matrix4x4.Identity, [richPlayer], Environment.TickCount64, "Teste"), bitmap.Size, false, false);
            Check(bitmap.GetPixel(112, 168).A == 0, "Opcao desativada continuou desenhando");
        }
        var smoother = new FrameSmoother();
        var initial = new PlayerData(entity, Vector3.UnitY, Vector3.Zero, 100, 12);
        smoother.Update(new GameFrame(match, Matrix4x4.Identity, [initial], Environment.TickCount64, ""));
        var moved = initial with { Feet = new Vector3(.2f, 0, 0) };
        var smooth = smoother.Update(new GameFrame(match, Matrix4x4.Identity, [moved], Environment.TickCount64, ""));
        Check(smooth.Players[0].Feet.X > 0 && smooth.Players[0].Feet.X < .2f, "Suavizacao ausente");
        Check(smoother.Update(GameFrame.Empty("")).Players.Length == 0, "Suavizacao reteve entidade removida");
        using (var image = new Bitmap(320, 240))
        using (var canvas = Graphics.FromImage(image))
        {
            var frame = new GameFrame(match, Matrix4x4.Identity, [initial with { Head = new Vector3(0, .5f, 0), Feet = new Vector3(0, -.4f, 0) }], Environment.TickCount64, "");
            EspRenderer.Draw(canvas, frame, image.Size, false, false, distance: true, espColor: Color.Cyan);
            bool colored = false;
            for (int y = 0; y < image.Height; y++) for (int x = 0; x < image.Width; x++)
            { var pixel = image.GetPixel(x, y);colored |= pixel.A > 0 && pixel.G > 150 && pixel.B > 150 && pixel.R < 50; }
            Check(colored, "Distancia ou cor sem desenho");
        }
        using (var image = new Bitmap(100, 100, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
        using (var canvas = Graphics.FromImage(image))
        {
            canvas.Clear(Color.LimeGreen);
            OverlayForm.ClearMenuArea(canvas, new Rectangle(100, 100, 100, 100), new Rectangle(125, 125, 40, 40));
            Check(image.GetPixel(40, 40).A == 0, "Overlay cobriu o menu");
            Check(image.GetPixel(10, 10).A == 255, "Menu apagou ESP fora da interface");
        }
        using (var surface = new AlphaSurface()) { surface.Resize(new Size(320, 240));surface.Canvas.Clear(Color.Transparent);surface.Resize(new Size(640, 360)); }
        var trainingMemory = new MockMemory();
        const ulong trainingGame = 0x7B0000100000, gameType = trainingGame + 0x10000,
            targetType = trainingGame + 0x20000, networkType = trainingGame + 0x30000,
            trainingList = trainingGame + 0x40000, trainingItems = trainingGame + 0x50000,
            trainingPlayer = trainingGame + 0x60000, unrelatedPlayer = trainingGame + 0x70000;
        void SeedType(ulong address, string name)
        {
            ulong text = address + 0x803;
            trainingMemory.Seed(address + 0x10, text);
            trainingMemory.Seed(address + 0x58, 0UL);
            for (int j = 0; j <= name.Length; j++) trainingMemory.Seed(text + (ulong)j, j == name.Length ? (byte)0 : (byte)name[j]);
        }
        SeedType(gameType, "MNDPBJMLABJ");
        SeedType(targetType, "Player_TrainingHumanTarget_Stand");
        SeedType(networkType, "PlayerNetwork");
        trainingMemory.Seed(trainingGame, gameType);
        trainingMemory.Seed(trainingPlayer, targetType);
        trainingMemory.Seed(unrelatedPlayer, networkType);
        trainingMemory.Seed(trainingGame + 0x468, trainingList);
        trainingMemory.Seed(trainingGame + 0x478, trainingList);
        trainingMemory.Seed(trainingList + 0x10, trainingItems);
        trainingMemory.Seed(trainingList + 0x18, 2);
        trainingMemory.Seed(trainingItems + 0x18, 2UL);
        trainingMemory.Seed(trainingItems + 0x20, trainingPlayer);
        trainingMemory.Seed(trainingItems + 0x28, unrelatedPlayer);
        var trainingReader = new TrainingTargets(trainingMemory);
        Check(trainingReader.Enumerate(trainingGame).SequenceEqual(new[] { trainingPlayer }), "Alvo de treino omitido, duplicado ou jogador comum incluido");
        trainingMemory.Seed(trainingList + 0x18, 257);
        Check(!trainingReader.Enumerate(trainingGame).Any(), "Lista de treino fora dos limites aceita");
        trainingMemory.Seed(trainingList + 0x18, 2);
        SeedType(gameType, "OutroModo");trainingReader.Reset();
        Check(!trainingReader.Enumerate(trainingGame).Any() && trainingMemory.Writes == 0, "Colecao de treino lida em modo incorreto ou escrita inesperada");
        Application.EnableVisualStyles();using var form = new MainForm();
        foreach (string name in new[] { "boxCheck", "lineCheck", "nameCheck", "healthCheck", "skeletonCheck", "distanceCheck", "legitCheck" })
            Check(form.Controls.Find(name, true).SingleOrDefault() is CheckBox, "Controle ausente: " + name);
        if (args.Length == 1) { using var image = new Bitmap(form.Width, form.Height);form.DrawToBitmap(image, form.ClientRectangle);image.Save(args[0]); }
        Console.WriteLine("PASS: Legit C# ARM64, restauracao, readback, entidade reutilizada, schema, projecao e formulario.");
    }
}

