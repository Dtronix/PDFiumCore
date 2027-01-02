namespace PDFiumCore
{
    // Written by hand because "unsigned long", the type of its fields, is 32 bits wide on Windows
    // and as wide as a pointer elsewhere.
    public unsafe partial class FPDF_COLORSCHEME_
    {
        /// <summary>
        /// Color to fill paths with, as 0xAARRGGBB.
        /// </summary>
        public ulong PathFillColor
        {
            get => GetColor(0);
            set => SetColor(0, value);
        }

        /// <summary>
        /// Color to stroke paths with, as 0xAARRGGBB.
        /// </summary>
        public ulong PathStrokeColor
        {
            get => GetColor(1);
            set => SetColor(1, value);
        }

        /// <summary>
        /// Color to fill text with, as 0xAARRGGBB.
        /// </summary>
        public ulong TextFillColor
        {
            get => GetColor(2);
            set => SetColor(2, value);
        }

        /// <summary>
        /// Color to stroke text with, as 0xAARRGGBB.
        /// </summary>
        public ulong TextStrokeColor
        {
            get => GetColor(3);
            set => SetColor(3, value);
        }

        private ulong GetColor(int index)
        {
            var field = (byte*)__Instance + index * NativeIntegers.LongSize;
            return NativeIntegers.LongSize == sizeof(uint) ? *(uint*)field : *(ulong*)field;
        }

        private void SetColor(int index, ulong value)
        {
            var field = (byte*)__Instance + index * NativeIntegers.LongSize;
            if (NativeIntegers.LongSize == sizeof(uint))
                *(uint*)field = (uint)value;
            else
                *(ulong*)field = value;
        }
    }
}
