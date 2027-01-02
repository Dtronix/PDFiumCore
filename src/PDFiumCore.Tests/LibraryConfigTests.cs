using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;

namespace PDFiumCore.Tests
{
    public unsafe class LibraryConfigTests
    {
        [Test]
        public void InitializesWithANewConfig()
        {
            LeaveGarbageOnTheHeap(56);
            using var config = new FPDF_LIBRARY_CONFIG_ { Version = 2 };
            Assert.AreEqual(IntPtr.Zero, config.MPUserFontPaths);

            // Reads the font paths when they are not null.
            fpdfview.FPDF_InitLibraryWithConfig(config);

            var document = fpdfview.FPDF_LoadDocument("pdf-sample.pdf", null);
            Assert.AreEqual(1, fpdfview.FPDF_GetPageCount(document));
            fpdfview.FPDF_CloseDocument(document);
            fpdfview.FPDF_DestroyLibrary();
        }

        private static void LeaveGarbageOnTheHeap(int size)
        {
            var blocks = new List<IntPtr>();
            for (var i = 0; i < 2000; i++)
            {
                var block = Marshal.AllocHGlobal(size);
                new Span<byte>((void*)block, size).Fill(0xCC);
                blocks.Add(block);
            }

            blocks.ForEach(Marshal.FreeHGlobal);
        }
    }
}
