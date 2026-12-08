using System.ComponentModel;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VZXESP;

internal sealed class AlphaSurface : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint HeaderSize; public int Width, Height; public ushort Planes, BitCount;
        public uint Compression, ImageSize; public int XPels, YPels; public uint Used, Important;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public int Width, Height;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction
    {
        public byte Operation, Flags, Alpha, Format;
    }

    [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr value);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr value);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDc, ref NativePoint destination,
        ref NativeSize size, IntPtr sourceDc, ref NativePoint source, uint colorKey, ref BlendFunction blend, uint flags);
    private IntPtr dc, dib, previous;
    private Bitmap? bitmap;
    private Graphics? graphics;
    public Graphics Canvas => graphics ?? throw new InvalidOperationException("Superfície não criada.");

    public void Resize(Size size)
    {
        if (bitmap?.Size == size)
            return;
        Dispose();
        if (size.Width < 1 || size.Height < 1)
            throw new ArgumentOutOfRangeException(nameof(size));
        dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        var info = new BitmapInfo { HeaderSize = (uint)Marshal.SizeOf<BitmapInfo>(), Width = size.Width, Height = -size.Height, Planes = 1, BitCount = 32 };
        dib = CreateDIBSection(dc, ref info, 0, out var bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero || bits == IntPtr.Zero)
        {
            var error = Marshal.GetLastWin32Error();
            Dispose();
            throw new Win32Exception(error);
        }
        previous = SelectObject(dc, dib);
        if (previous == IntPtr.Zero || previous == new IntPtr(-1))
        {
            Dispose();
            throw new Win32Exception("Não foi possível selecionar o bitmap do overlay.");
        }
        bitmap = new Bitmap(size.Width, size.Height, checked(size.Width * 4), PixelFormat.Format32bppPArgb, bits);
        graphics = Graphics.FromImage(bitmap);
    }

    public void Present(IntPtr window, Point location)
    {
        if (bitmap == null)
            return;
        Canvas.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
        var destination = new NativePoint { X = location.X, Y = location.Y };
        var origin = new NativePoint();
        var size = new NativeSize { Width = bitmap.Width, Height = bitmap.Height };
        var blend = new BlendFunction { Alpha = 255, Format = 1 }; // AC_SRC_OVER / AC_SRC_ALPHA
        if (!UpdateLayeredWindow(window, IntPtr.Zero, ref destination, ref size, dc, ref origin, 0, ref blend, 2))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void Dispose()
    {
        graphics?.Dispose();
        graphics = null;
        bitmap?.Dispose();
        bitmap = null;
        if (dc != IntPtr.Zero && previous != IntPtr.Zero && previous != new IntPtr(-1))
            SelectObject(dc, previous);
        if (dib != IntPtr.Zero)
            DeleteObject(dib);
        if (dc != IntPtr.Zero)
            DeleteDC(dc);
        dc = dib = previous = IntPtr.Zero;
    }
}
