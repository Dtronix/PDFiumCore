using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using NUnit.Framework;

namespace PDFiumCore.Tests
{
    /// <summary>
    /// The C types "long", "unsigned long" and "size_t" have different sizes on each platform, and callbacks have to
    /// live for as long as native code uses them. Run these in a 32-bit process as well.
    /// </summary>
    public unsafe class NativeTypeTests
    {
        private FpdfDocumentT _document;
        private FpdfPageT _page;

        [OneTimeSetUp]
        public void OneTimeSetup()
        {
            fpdfview.FPDF_InitLibrary();
            _document = fpdfview.FPDF_LoadDocument("pdf-sample.pdf", null);
            _page = fpdfview.FPDF_LoadPage(_document, 0);
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            fpdfview.FPDF_ClosePage(_page);
            fpdfview.FPDF_CloseDocument(_document);
            fpdfview.FPDF_DestroyLibrary();
        }

        [TestCase(false, 1)]
        [TestCase(true, 0)]
        public void PassesArgumentsBehindAnUnsignedLong(bool startAtLastCharacter, int found)
        {
            var textPage = fpdf_text.FPDFTextLoadPage(_page);
            var start = startAtLastCharacter ? fpdf_text.FPDFTextCountChars(textPage) - 1 : 0;
            var text = "Adobe\0".ToCharArray();

            // The flags are an unsigned long, the start index follows them.
            var search = fpdf_text.FPDFTextFindStart(textPage, ref MemoryMarshal.Cast<char, ushort>(text.AsSpan())[0], 0, start);

            Assert.AreEqual(found, fpdf_text.FPDFTextFindNext(search));
            fpdf_text.FPDFTextFindClose(search);
            fpdf_text.FPDFTextClosePage(textPage);
        }

        [Test]
        public void ReturnsAnUnsignedLong()
        {
            var textPage = fpdf_text.FPDFTextLoadPage(_page);
            var buffer = new byte[128];
            var flags = -1;

            ulong length;
            fixed (byte* pointer = buffer)
                length = fpdf_text.FPDFTextGetFontInfo(textPage, 0, (IntPtr)pointer, (ulong)buffer.Length, ref flags);

            Assert.AreEqual(13, length);
            Assert.AreEqual("Arial-BoldMT", Encoding.ASCII.GetString(buffer, 0, (int)length - 1));
            Assert.AreNotEqual(-1, flags);
            fpdf_text.FPDFTextClosePage(textPage);
        }

        [Test]
        public void WritesAnUnsignedLongThroughAPointer()
        {
            var path = fpdf_edit.FPDFPageObjCreateNewPath(0, 0);
            var mark = fpdf_edit.FPDFPageObjAddMark(path, "Tag");
            var name = new ushort[16];
            var length = ulong.MaxValue;

            Assert.AreEqual(1, fpdf_edit.FPDFPageObjMarkGetName(mark, ref name[0], 32, ref length));

            Assert.AreEqual(8, length);
            Assert.AreEqual("Tag", new string(MemoryMarshal.Cast<ushort, char>(name).Slice(0, 3)));
            fpdf_edit.FPDFPageObjDestroy(path);
        }

        [Test]
        public void WritesANegativeLongThroughAPointer()
        {
            using var test = new TestDocument();
            var buffer = stackalloc ushort[16];

            long length = 32;
            Assert.NotNull(fpdfview.FPDF_GetNamedDest(test.Document, 0, (IntPtr)buffer, ref length));
            Assert.AreEqual(16, length);
            Assert.AreEqual("Chapter", new string((char*)buffer));

            length = 2;
            fpdfview.FPDF_GetNamedDest(test.Document, 0, (IntPtr)buffer, ref length);
            Assert.AreEqual(-1, length);
        }

        [Test]
        public void ReadsUnsignedLongFields()
        {
            const int size = 200;
            var bitmap = fpdfview.FPDFBitmapCreate(size, size, 0);
            fpdfview.FPDFBitmapFillRect(bitmap, 0, 0, size, size, 0xFFFFFFFF);
            using var scheme = new FPDF_COLORSCHEME_
            {
                PathFillColor = 0xFF0000FF,
                PathStrokeColor = 0xFF0000FF,
                TextFillColor = 0xFFFF0000,
                TextStrokeColor = 0xFFFF0000
            };
            using var pause = new IFSDK_PAUSE { Version = 1, NeedToPauseNow = self => 0 };

            fpdf_progressive.FPDF_RenderPageBitmapWithColorSchemeStart(bitmap, _page, 0, 0, size, size, 0, 0, scheme, pause);
            fpdf_progressive.FPDF_RenderPageClose(_page);

            Assert.AreEqual(0xFFFF0000, scheme.TextFillColor);
            var pixels = new ReadOnlySpan<uint>((void*)fpdfview.FPDFBitmapGetBuffer(bitmap), size * size);
            var colored = 0;
            foreach (var pixel in pixels)
            {
                // Shades between the white background and the red text. The sample contains nothing but text.
                Assert.AreEqual(0xFF, (pixel >> 16) & 0xFF, "Not red: {0:X8}", pixel);
                if ((pixel & 0xFFFF) != 0xFFFF)
                    colored++;
            }

            Assert.Greater(colored, 0);
            fpdfview.FPDFBitmapDestroy(bitmap);
        }

        [Test]
        public void LoadsADocumentThroughCallbacks()
        {
            var file = File.ReadAllBytes("pdf-sample.pdf");
            using var access = CreateFileAccess(file);

            var document = fpdfview.FPDF_LoadCustomDocument(access, null);

            Assert.AreEqual(1, fpdfview.FPDF_GetPageCount(document));
            fpdfview.FPDF_CloseDocument(document);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void KeepsCallbacksAliveWhileSaving(bool copy)
        {
            // Large enough to be written in several blocks.
            var document = fpdf_edit.FPDF_CreateNewDocument();
            for (var i = 0; i < 2000; i++)
                fpdfview.FPDF_ClosePage(fpdf_edit.FPDFPageNew(document, i, 200, 200));

            var output = new MemoryStream();
            using var write = CreateFileWrite(output, copy);

            Assert.AreEqual(1, fpdf_save.FPDF_SaveAsCopy(document, write, 0));

            fpdfview.FPDF_CloseDocument(document);
            Assert.Greater(output.Length, 65536);
            Assert.AreEqual("%PDF", Encoding.ASCII.GetString(output.GetBuffer(), 0, 4));
        }

        // The callbacks are made in methods of their own, so that nothing on the stack keeps them alive.
        // They collect garbage, which takes away every callback that nothing holds.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static FPDF_FILEACCESS CreateFileAccess(byte[] file)
        {
            return new FPDF_FILEACCESS
            {
                MFileLen = (ulong)file.Length,
                MGetBlock = (param, position, buffer, size) =>
                {
                    Marshal.Copy(file, (int)position, (IntPtr)buffer, (int)size);
                    CollectGarbage();
                    return 1;
                }
            };
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static FPDF_FILEWRITE_ CreateFileWrite(Stream output, bool copy)
        {
            var write = new FPDF_FILEWRITE_
            {
                Version = 1,
                WriteBlock = (self, data, size) =>
                {
                    output.Write(new ReadOnlySpan<byte>((void*)data, (int)size));
                    CollectGarbage();
                    return 1;
                }
            };
            if (!copy)
                return write;

            using (write)
                return new FPDF_FILEWRITE_(write);
        }

        private static void CollectGarbage()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
    }
}
