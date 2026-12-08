using System.ComponentModel;

namespace VZXESP;

internal sealed class OverlayForm : Form
{
    private readonly Session session;
    private readonly uint gamePid;
    private readonly AlphaSurface surface = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool EspBox { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool EspLine { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool EspName { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool EspHealth { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool EspSkeleton { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool EspDistance { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color EspColor { get; set; } = Color.White;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public EspColors Colors { get; set; } = new();
    private readonly FrameSmoother smoother = new();
    internal string? LastRenderError
    {
        get; private set;
    }

    public OverlayForm(Session session, uint gamePid)
    {
        this.session = session;
        this.gamePid = gamePid;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000;
            return p;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        timer.Tick += (_, _) => RenderFrame();
        timer.Start();
        RenderFrame();
    }

    private void RenderFrame()
    {
        if (!GameWindow.TryBounds(gamePid, out var bounds))
        {
            if (Visible)
                Hide();
            return;
        }
        try
        {
            if (Bounds != bounds)
                Bounds = bounds;
            surface.Resize(ClientSize);
            EspRenderer.Draw(surface.Canvas, smoother.Update(session.Frame), ClientSize, EspBox, EspLine, EspName, EspHealth, EspSkeleton, EspDistance, EspColor, Colors);
            foreach (Form menu in Application.OpenForms)
            {
                if (menu == this || !menu.Visible || menu.WindowState == FormWindowState.Minimized)
                    continue;
                ClearMenuArea(surface.Canvas, Bounds, menu.Bounds);
            }
            surface.Present(Handle, Location);
            LastRenderError = null;
            if (!Visible)
                Show();
        }
        catch (Exception ex) when (ex is Win32Exception or System.Runtime.InteropServices.ExternalException or ArgumentException)
        {
            LastRenderError = ex.Message;
            if (Visible)
                Hide();
        }
    }

    internal static void ClearMenuArea(Graphics canvas, Rectangle overlayBounds, Rectangle menuBounds)
    {
        var intersection = Rectangle.Intersect(overlayBounds, menuBounds);
        if (intersection.IsEmpty)
            return;
        intersection.Offset(-overlayBounds.X, -overlayBounds.Y);
        var state = canvas.Save();
        try
        {
            canvas.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            using var transparent = new SolidBrush(Color.Transparent);
            canvas.FillRectangle(transparent, intersection);
        }
        finally { canvas.Restore(state); }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
    }

    protected override void OnPaint(PaintEventArgs e)
    {
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            surface.Dispose();
        }
        base.Dispose(disposing);
    }
}
