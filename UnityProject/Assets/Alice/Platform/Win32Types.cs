#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;

namespace Alice.Platform
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Win32Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Win32Rect
    {
        public int Left, Top, Right, Bottom;
    }
}
#endif
