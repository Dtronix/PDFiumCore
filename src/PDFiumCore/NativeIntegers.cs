using System;
using System.Runtime.InteropServices;

namespace PDFiumCore
{
    /// <summary>
    /// The size of the C type "long", which is 32 bits on Windows and as wide as a pointer elsewhere.
    /// </summary>
    internal static class NativeIntegers
    {
        internal static readonly int LongSize =
            RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? sizeof(int) : IntPtr.Size;

        /// <summary>
        /// Corrects an integer of which native code may have written only the lower half.
        /// </summary>
        internal static ulong Normalize(ulong value)
        {
            return LongSize == sizeof(int) ? (uint)value : value;
        }

        /// <summary>
        /// Corrects an integer of which native code may have written only the lower half.
        /// </summary>
        internal static long Normalize(long value)
        {
            return LongSize == sizeof(int) ? (int)value : value;
        }
    }
}
