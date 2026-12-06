using System;
using System.Drawing;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ZipPla
{
    /// <summary>
    /// Windows Imaging Component (WIC) を利用した WebP デコーダ。
    /// Windows 10 1809 以降に標準搭載される「WebP 画像拡張機能」のコーデックを使用する。
    /// コーデックが存在しない場合は NotSupportedException を投げる。
    /// アニメーション WebP は先頭フレームのみを返す。
    /// </summary>
    public static class WebP
    {
        public const string ExtensionInLowerWithoutPeriod = "webp";

        /// <summary>RIFF....WEBP のシグネチャを持つか</summary>
        public static bool HasSignature(byte[] data)
        {
            return data != null && data.Length >= 12 &&
                data[0] == 'R' && data[1] == 'I' && data[2] == 'F' && data[3] == 'F' &&
                data[8] == 'W' && data[9] == 'E' && data[10] == 'B' && data[11] == 'P';
        }

        public static Bitmap Load(byte[] data)
        {
            if (!HasSignature(data)) throw new NotSupportedException("Not WebP data");
            try
            {
                using (var ms = new MemoryStream(data, writable: false))
                {
                    var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
                    if (decoder.Frames.Count <= 0) throw new NotSupportedException("WebP has no frame");
                    BitmapSource frame = decoder.Frames[0];
                    if (frame.Format != PixelFormats.Bgra32)
                    {
                        frame = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
                    }
                    return BitmapResizer.GetBitmap(frame);
                }
            }
            catch (NotSupportedException)
            {
                throw;
            }
            catch (Exception e)
            {
                // WIC に WebP コーデックが無い場合は主に COMException / FileFormatException になる
                throw new NotSupportedException("WebP codec is not available.", e);
            }
        }

        public static byte[] ReadAllBytes(Stream stream)
        {
            if (stream is MemoryStream m && m.Position == 0) return m.ToArray();
            using (var ms = new MemoryStream())
            {
                stream.CopyTo(ms);
                return ms.ToArray();
            }
        }
    }
}
