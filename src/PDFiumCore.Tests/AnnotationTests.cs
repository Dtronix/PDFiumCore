using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NUnit.Framework;

namespace PDFiumCore.Tests
{
    public class AnnotationTests
    {
        private TestDocument _test;

        [OneTimeSetUp]
        public void OneTimeSetup()
        {
            fpdfview.FPDF_InitLibrary();
            _test = new TestDocument();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _test.Dispose();
            fpdfview.FPDF_DestroyLibrary();
        }

        [Test]
        public void WritesAndReadsInkStrokes()
        {
            var annotation = fpdf_annot.FPDFPageCreateAnnot(_test.Page, 15);
            var points = new[] { new FS_POINTF_(10, 11), new FS_POINTF_(20, 21), new FS_POINTF_(30, 31) };

            Assert.AreEqual(0, fpdf_annot.FPDFAnnotAddInkStroke(annotation, points));

            Assert.AreEqual(3, fpdf_annot.FPDFAnnotGetInkListPath(annotation, 0, null));
            var read = new FS_POINTF_[3];
            Assert.AreEqual(3, fpdf_annot.FPDFAnnotGetInkListPath(annotation, 0, read));
            CollectionAssert.AreEqual(points, read);
            fpdf_annot.FPDFPageCloseAnnot(annotation);
        }

        [Test]
        public void ReadsALine()
        {
            var annotation = fpdf_annot.FPDFPageGetAnnot(_test.Page, 0);

            Assert.AreEqual(1, fpdf_annot.FPDFAnnotGetLine(annotation, out var start, out var end));

            Assert.AreEqual(new FS_POINTF_(10, 20), start);
            Assert.AreEqual(new FS_POINTF_(30, 40), end);
            fpdf_annot.FPDFPageCloseAnnot(annotation);
        }

        [Test]
        public void ReadsVertices()
        {
            var annotation = fpdf_annot.FPDFPageGetAnnot(_test.Page, 1);
            var vertices = new FS_POINTF_[fpdf_annot.FPDFAnnotGetVertices(annotation, null)];

            fpdf_annot.FPDFAnnotGetVertices(annotation, vertices);

            CollectionAssert.AreEqual(new[] { new FS_POINTF_(1, 2), new FS_POINTF_(3, 4), new FS_POINTF_(5, 6) }, vertices);
            fpdf_annot.FPDFPageCloseAnnot(annotation);
        }

        [Test]
        public void ReadsControlPoints()
        {
            var path = fpdf_edit.FPDFPageObjCreateNewPath(0, 0);
            fpdf_edit.FPDFPathBezierTo(path, 1, 2, 3, 4, 5, 6);

            // The index is that of the segment which ends the curve.
            Assert.AreEqual(1, fpdf_edit.FPDFPathGetBezierControlPoints(path, 3, out var first, out var second));

            Assert.AreEqual(new FS_POINTF_(1, 2), first);
            Assert.AreEqual(new FS_POINTF_(3, 4), second);
            fpdf_edit.FPDFPageObjDestroy(path);
        }

        [Test]
        public void FindsAFormFieldAtAPoint()
        {
            using var info = new FPDF_FORMFILLINFO { Version = 2 };
            var form = fpdf_formfill.FPDFDOC_InitFormFillEnvironment(_test.Document, info);

            Assert.IsNull(fpdf_annot.FPDFAnnotGetFormFieldAtPoint(form, _test.Page, new FS_POINTF_(10, 10)));
            var field = fpdf_annot.FPDFAnnotGetFormFieldAtPoint(form, _test.Page, new FS_POINTF_(125, 110));
            Assert.IsNotNull(field);

            var name = new ushort[16];
            Assert.AreEqual(10, fpdf_annot.FPDFAnnotGetFormFieldName(form, field, ref name[0], 32));
            Assert.AreEqual("Name", new string(MemoryMarshal.Cast<ushort, char>(name).Slice(0, 4)));
            fpdf_annot.FPDFPageCloseAnnot(field);
            fpdf_formfill.FPDFDOC_ExitFormFillEnvironment(form);
        }

        [Test]
        public void ClearsAnAppearanceStream()
        {
            var annotation = fpdf_annot.FPDFPageCreateAnnot(_test.Page, 5);
            using var rect = new FS_RECTF_ { Left = 10, Bottom = 10, Right = 50, Top = 50 };
            fpdf_annot.FPDFAnnotSetRect(annotation, rect);
            var appearance = "0 0 10 10 re f\0".ToCharArray();
            fpdf_annot.FPDFAnnotSetAP(annotation, 0, ref MemoryMarshal.Cast<char, ushort>(appearance.AsSpan())[0]);
            Assert.AreEqual(1, fpdf_annot.FPDFAnnotHasKey(annotation, "AP"));

            Assert.AreEqual(1, fpdf_annot.FPDFAnnotSetAP(annotation, 0, ref Unsafe.NullRef<ushort>()));

            Assert.AreEqual(0, fpdf_annot.FPDFAnnotHasKey(annotation, "AP"));
            fpdf_annot.FPDFPageCloseAnnot(annotation);
        }
    }
}
