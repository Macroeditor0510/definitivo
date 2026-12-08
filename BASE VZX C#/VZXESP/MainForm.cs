namespace VZXESP;

public partial class MainForm : Form
{
    private readonly NativeMemory memory = new();
    private readonly System.Windows.Forms.Timer statusTimer = new() { Interval = 250 };
    private Session? session;
    private OverlayForm? overlay;
    private CancellationTokenSource? cancellation;
    private Task? worker, connecting;
    private readonly EspColors colors = new();
    private bool connected, closing, canClose;

    private void ColorButton_Click(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.Tag is not string key)
            return;
        Color current = key switch
        {
            "Box" => colors.Box,
            "Linha" => colors.Line,
            "Name" => colors.Name,
            "Skeleton" => colors.Skeleton,
            _ => colors.Distance
        };
        using var dialog = new ColorDialog { Color = current, FullOpen = true };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        switch (key)
        {
            case "Box":
                colors.Box = dialog.Color;
                break;
            case "Linha":
                colors.Line = dialog.Color;
                break;
            case "Name":
                colors.Name = dialog.Color;
                break;
            case "Skeleton":
                colors.Skeleton = dialog.Color;
                break;
            case "Distance":
                colors.Distance = dialog.Color;
                break;
        }
        button.BackColor = dialog.Color;
        button.ForeColor = dialog.Color.GetBrightness() < .5f ? Color.White : Color.Black;
        OptionsChanged(sender, e);
    }

    public MainForm()
    {
        InitializeComponent();
        components?.Add(statusTimer);
        statusTimer.Tick += (_, _) =>
        {
            if (session == null)
                return;
            var frame = session.Frame;
            statusLabel.Text = $"{frame.Status} · {frame.Players.Length} entidades\nLegit: {(legitCheck.Checked ? "ativado" : "desativado")} · {session.ActiveCount} ajustes · {session.Failures} falhas";
            if (overlay?.LastRenderError != null)
                statusLabel.Text += "\nFalha no overlay: " + overlay.LastRenderError;
        };
        statusTimer.Start();
    }

    private async void ConnectButton_Click(object? sender, EventArgs e)
    {
        connectButton.Enabled = false;
        try
        {
            if (connected)
            {
                await DisconnectAsync();
                return;
            }
            statusLabel.Text = "Conectando e identificando a imagem V8A...";
            connecting = Task.Run(memory.Connect);
            await connecting;
            if (closing)
                return;
            session = new Session(memory) { Region = (AimRegion)Math.Max(0, aimRegionCombo.SelectedIndex) };
            cancellation = new CancellationTokenSource();
            worker = Task.Run(() => session.RunAsync(cancellation.Token));
            overlay = new OverlayForm(session, memory.ProcessId)
            {
                EspBox = boxCheck.Checked,
                EspLine = lineCheck.Checked,
                EspName = nameCheck.Checked,
                EspHealth = healthCheck.Checked,
                EspSkeleton = skeletonCheck.Checked,
                EspDistance = distanceCheck.Checked,
                Colors = colors
            };
            overlay.Show();
            connected = true;
            legitCheck.Enabled = true;
            connectButton.Text = "Desconectar";
        }
        catch (Exception ex) { memory.Disconnect(); if (!closing) statusLabel.Text = ex.Message; }
        finally { connecting = null; if (!closing) connectButton.Enabled = true; }
    }

    private void OptionsChanged(object? sender, EventArgs e)
    {
        if (session != null)
        {
            session.LegitEnabled = legitCheck.Checked;
            session.Region = (AimRegion)Math.Max(0, aimRegionCombo.SelectedIndex);
        }
        if (overlay != null)
        {
            overlay.EspBox = boxCheck.Checked;
            overlay.EspLine = lineCheck.Checked;
            overlay.EspName = nameCheck.Checked;
            overlay.EspHealth = healthCheck.Checked;
            overlay.EspSkeleton = skeletonCheck.Checked;
            overlay.EspDistance = distanceCheck.Checked;
            overlay.Colors = colors;
        }
    }

    private async Task DisconnectAsync()
    {
        legitCheck.Checked = false;
        legitCheck.Enabled = false;
        cancellation?.Cancel();
        if (worker != null)
            await worker;
        overlay?.Close();
        overlay = null;
        session = null;
        worker = null;
        cancellation?.Dispose();
        cancellation = null;
        memory.Disconnect();
        connected = false;
        connectButton.Text = "Conectar ao BlueStacks";
        statusLabel.Text = "Desconectado.";
    }

    private async void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (canClose)
            return;
        e.Cancel = true;
        if (closing)
            return;
        closing = true;
        Enabled = false;
        statusTimer.Stop();
        try
        {
            if (connecting != null)
            {
                try
                {
                    await connecting;
                }
                catch { }
            }
            await DisconnectAsync();
        }
        finally { statusTimer.Dispose(); canClose = true; Close(); }
    }
}
