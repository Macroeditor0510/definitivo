using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VZXESP;

internal static class GameWindow
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    private delegate bool EnumWindow(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindow callback, IntPtr parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? title);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    public static bool TryBounds(uint processId, out Rectangle rectangle)
    {
        rectangle = default;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            var main = process.MainWindowHandle;
            if (main == IntPtr.Zero || !IsWindowVisible(main) || IsIconic(main))
                return false;
            GetWindowThreadProcessId(GetForegroundWindow(), out uint foreground);
            if (foreground != processId && foreground != Environment.ProcessId)
                return false;
            IntPtr selected = IntPtr.Zero;
            foreach (var name in new[] { "BlueStacksApp", "MSIAppPlayer", "subWin" })
            {
                var child = FindWindowEx(main, IntPtr.Zero, name, null);
                if (child != IntPtr.Zero && IsWindowVisible(child) && GetClientRect(child, out var size) && size.Right > 100 && size.Bottom > 100)
                {
                    selected = child;
                    break;
                }
            }
            if (selected == IntPtr.Zero)
            {
                long largest = 0;
                EnumChildWindows(main, (child, _) =>
                {
                    if (IsWindowVisible(child) && GetClientRect(child, out var size))
                    {
                        long area = (long)size.Right * size.Bottom;
                        if (size.Right > 100 && size.Bottom > 100 && area > largest)
                        {
                            largest = area;
                            selected = child;
                        }
                    }
                    return true;
                }, IntPtr.Zero);
            }
            if (selected == IntPtr.Zero)
                selected = main;
            if (!GetClientRect(selected, out var rect))
                return false;
            var origin = new Point();
            if (!ClientToScreen(selected, ref origin))
                return false;
            rectangle = new(origin.X, origin.Y, rect.Right - rect.Left, rect.Bottom - rect.Top);
            return rectangle.Width > 100 && rectangle.Height > 100;
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }
}
