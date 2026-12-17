using System;
using System.IO;
using System.Runtime.InteropServices;

namespace MedTotemGames
{
    /// <summary>
    /// Decodifica JPEG pelo GDI+ do Windows. Diferente de Texture2D.LoadImage, pode rodar fora da
    /// thread principal, o que evita travar o jogo a cada quadro da webview.
    /// </summary>
    public static class JpegDecoder
    {
        private const uint ReadIntoUserBuffer = 0x1 | 0x4;
        private const int Argb32 = 0x26200A;
        private const int BytesPerPixel = 4;

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInput
        {
            public uint Version;
            public IntPtr DebugCallback;
            public int SuppressBackgroundThread;
            public int SuppressExternalCodecs;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Area
        {
            public int X;
            public int Y;
            public int Width;
            public int Height;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapData
        {
            public uint Width;
            public uint Height;
            public int Stride;
            public int PixelFormat;
            public IntPtr Scan0;
            public IntPtr Reserved;
        }

        [DllImport("gdiplus.dll")]
        private static extern int GdiplusStartup(out IntPtr token, ref StartupInput input, IntPtr output);

        [DllImport("gdiplus.dll")]
        private static extern int GdipCreateBitmapFromStream(IntPtr stream, out IntPtr bitmap);

        [DllImport("gdiplus.dll")]
        private static extern int GdipGetImageWidth(IntPtr image, out uint width);

        [DllImport("gdiplus.dll")]
        private static extern int GdipGetImageHeight(IntPtr image, out uint height);

        [DllImport("gdiplus.dll")]
        private static extern int GdipBitmapLockBits(IntPtr bitmap, ref Area area, uint flags, int format, ref BitmapData data);

        [DllImport("gdiplus.dll")]
        private static extern int GdipBitmapUnlockBits(IntPtr bitmap, ref BitmapData data);

        [DllImport("gdiplus.dll")]
        private static extern int GdipDisposeImage(IntPtr image);

        [DllImport("shlwapi.dll")]
        private static extern IntPtr SHCreateMemStream(ref byte data, uint length);

        static JpegDecoder()
        {
            var input = new StartupInput { Version = 1 };
            Check(GdiplusStartup(out _, ref input, IntPtr.Zero));
        }

        /// <summary>
        /// Grava os pixels em BGRA32, de baixo para cima como o Unity espera.
        /// O buffer só é recriado quando o tamanho da imagem muda.
        /// </summary>
        public static void Decode(byte[] buffer, int offset, int count, ref byte[] pixels, out int width, out int height)
        {
            IntPtr stream = SHCreateMemStream(ref buffer[offset], (uint)count);
            IntPtr bitmap = IntPtr.Zero;
            try
            {
                Check(GdipCreateBitmapFromStream(stream, out bitmap));
                Check(GdipGetImageWidth(bitmap, out uint imageWidth));
                Check(GdipGetImageHeight(bitmap, out uint imageHeight));
                width = (int)imageWidth;
                height = (int)imageHeight;

                int stride = width * BytesPerPixel;
                if (pixels == null || pixels.Length != stride * height)
                {
                    pixels = new byte[stride * height];
                }

                CopyPixels(bitmap, pixels, width, height, stride);
            }
            finally
            {
                if (bitmap != IntPtr.Zero)
                {
                    GdipDisposeImage(bitmap);
                }

                Marshal.Release(stream);
            }
        }

        private static void CopyPixels(IntPtr bitmap, byte[] pixels, int width, int height, int stride)
        {
            GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                var area = new Area { Width = width, Height = height };

                // O stride negativo começa pela última linha do buffer e inverte a imagem na vertical.
                var data = new BitmapData
                {
                    Width = (uint)width,
                    Height = (uint)height,
                    Stride = -stride,
                    PixelFormat = Argb32,
                    Scan0 = handle.AddrOfPinnedObject() + stride * (height - 1)
                };
                Check(GdipBitmapLockBits(bitmap, ref area, ReadIntoUserBuffer, Argb32, ref data));
                Check(GdipBitmapUnlockBits(bitmap, ref data));
            }
            finally
            {
                handle.Free();
            }
        }

        private static void Check(int status)
        {
            if (status != 0)
            {
                throw new InvalidDataException($"Falha do GDI+ ao decodificar a imagem (código {status}).");
            }
        }
    }
}
