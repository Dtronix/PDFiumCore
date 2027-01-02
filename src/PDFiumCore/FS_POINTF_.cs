using System;
using System.Runtime.InteropServices;

namespace PDFiumCore
{
    /// <summary>
    /// A point with the memory layout of the native FS_POINTF, so that an array of it can be passed to native code.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FS_POINTF_
    {
        /// <summary>
        /// Creates a point.
        /// </summary>
        public FS_POINTF_(float x, float y)
        {
            X = x;
            Y = y;
        }

        /// <summary>
        /// Horizontal position.
        /// </summary>
        public float X { get; set; }

        /// <summary>
        /// Vertical position.
        /// </summary>
        public float Y { get; set; }
    }

    public unsafe partial class fpdf_annot
    {
        /// <summary>
        /// Adds a stroke of all the given points to an ink annotation.
        /// </summary>
        /// <returns>The index of the new stroke, or -1 on failure.</returns>
        public static int FPDFAnnotAddInkStroke(FpdfAnnotationT annot, FS_POINTF_[] points)
        {
            fixed (FS_POINTF_* pointer = points)
                return FPDFAnnotAddInkStroke(annot, (IntPtr)pointer, (ulong)(points?.Length ?? 0));
        }

        /// <summary>
        /// Gets the points of a stroke of an ink annotation.
        /// </summary>
        /// <param name="annot">The annotation.</param>
        /// <param name="path_index">The index of the stroke.</param>
        /// <param name="buffer">Receives the points if it is large enough. Null to get only their number.</param>
        /// <returns>The number of points of the stroke, or 0 on failure.</returns>
        public static ulong FPDFAnnotGetInkListPath(FpdfAnnotationT annot, ulong path_index, FS_POINTF_[] buffer)
        {
            fixed (FS_POINTF_* pointer = buffer)
                return FPDFAnnotGetInkListPath(annot, path_index, (IntPtr)pointer, (ulong)(buffer?.Length ?? 0));
        }

        /// <summary>
        /// Gets the vertices of a polygon or polyline annotation.
        /// </summary>
        /// <param name="annot">The annotation.</param>
        /// <param name="buffer">Receives the vertices if it is large enough. Null to get only their number.</param>
        /// <returns>The number of vertices, or 0 on failure.</returns>
        public static ulong FPDFAnnotGetVertices(FpdfAnnotationT annot, FS_POINTF_[] buffer)
        {
            fixed (FS_POINTF_* pointer = buffer)
                return FPDFAnnotGetVertices(annot, (IntPtr)pointer, (ulong)(buffer?.Length ?? 0));
        }

        /// <summary>
        /// Gets the start and end of a line annotation.
        /// </summary>
        /// <returns>1 on success, 0 otherwise.</returns>
        public static int FPDFAnnotGetLine(FpdfAnnotationT annot, out FS_POINTF_ start, out FS_POINTF_ end)
        {
            FS_POINTF_ first = default, second = default;
            var result = FPDFAnnotGetLine(annot, (IntPtr)(&first), (IntPtr)(&second));
            start = first;
            end = second;
            return result;
        }

        /// <summary>
        /// Gets the form field annotation at a point of a page.
        /// </summary>
        public static FpdfAnnotationT FPDFAnnotGetFormFieldAtPoint(FpdfFormHandleT hHandle, FpdfPageT page, FS_POINTF_ point)
        {
            return FPDFAnnotGetFormFieldAtPoint(hHandle, page, (IntPtr)(&point));
        }
    }

    public unsafe partial class fpdf_formfill
    {
        /// <summary>
        /// Scrolls the form at a point of a page.
        /// </summary>
        public static int FORM_OnMouseWheel(FpdfFormHandleT hHandle, FpdfPageT page, int modifier, FS_POINTF_ page_coord, int delta_x, int delta_y)
        {
            return FORM_OnMouseWheel(hHandle, page, modifier, (IntPtr)(&page_coord), delta_x, delta_y);
        }
    }

    public unsafe partial class fpdf_edit
    {
        /// <summary>
        /// Gets the two control points of a Bézier curve segment.
        /// </summary>
        /// <returns>1 on success, 0 otherwise.</returns>
        public static int FPDFPathGetBezierControlPoints(FpdfPageobjectT path, ulong index, out FS_POINTF_ first_control_point, out FS_POINTF_ second_control_point)
        {
            FS_POINTF_ first = default, second = default;
            var result = FPDFPathGetBezierControlPoints(path, index, (IntPtr)(&first), (IntPtr)(&second));
            first_control_point = first;
            second_control_point = second;
            return result;
        }
    }
}
