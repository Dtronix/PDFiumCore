using System;
using System.Runtime.InteropServices;
using System.Text;

namespace PDFiumCore.Tests
{
    /// <summary>
    /// A document small enough to be written down here. It has no cross-reference table, which PDFium rebuilds.
    /// </summary>
    internal sealed unsafe class TestDocument : IDisposable
    {
        private const string Source = @"%PDF-1.7
1 0 obj
<< /Type /Catalog /Pages 2 0 R
   /Names << /Dests << /Names [(Chapter) [3 0 R /Fit]] >> >>
   /AcroForm << /Fields [6 0 R] >> >>
endobj
2 0 obj
<< /Type /Pages /Kids [3 0 R] /Count 1 >>
endobj
3 0 obj
<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Annots [4 0 R 5 0 R 6 0 R] >>
endobj
4 0 obj
<< /Type /Annot /Subtype /Line /Rect [0 0 50 50] /L [10 20 30 40] >>
endobj
5 0 obj
<< /Type /Annot /Subtype /Polygon /Rect [0 0 50 50] /Vertices [1 2 3 4 5 6] >>
endobj
6 0 obj
<< /Type /Annot /Subtype /Widget /FT /Tx /T (Name) /Rect [100 100 150 120] /P 3 0 R >>
endobj
trailer
<< /Root 1 0 R >>
%%EOF";

        private readonly IntPtr _data;

        public FpdfDocumentT Document { get; }

        public FpdfPageT Page { get; }

        public TestDocument()
        {
            // PDFium reads the data for as long as the document is open.
            var bytes = Encoding.ASCII.GetBytes(Source);
            _data = Marshal.AllocHGlobal(bytes.Length);
            Marshal.Copy(bytes, 0, _data, bytes.Length);

            Document = fpdfview.FPDF_LoadMemDocument64(_data, (ulong)bytes.Length, null);
            Page = fpdfview.FPDF_LoadPage(Document, 0);
        }

        public void Dispose()
        {
            fpdfview.FPDF_ClosePage(Page);
            fpdfview.FPDF_CloseDocument(Document);
            Marshal.FreeHGlobal(_data);
        }
    }
}
