using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace PDFiumCore
{
    /// <summary>
    /// Holds the callbacks passed to methods which native code calls after the method has returned.
    /// </summary>
    internal static class NativeCallbacks
    {
        private static readonly ConcurrentDictionary<string, Delegate> Callbacks = new ConcurrentDictionary<string, Delegate>();

        /// <summary>
        /// Gets the native pointer for a callback and keeps it alive until another one takes its place.
        /// </summary>
        internal static IntPtr KeepAlive(string name, Delegate callback)
        {
            Callbacks[name] = callback;
            return Marshal.GetFunctionPointerForDelegate(callback);
        }
    }
}
