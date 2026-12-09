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
    /// 形式の判別は WIC に任せるため、拡張子が .webp でも中身が JPEG/PNG 等であれば読み込める。
    /// アニメーション WebP は先頭フレームのみを返す。
    /// </summary>
    public static class WebP
    {
        public const string ExtensionInLowerWithoutPeriod = "webp";

        // 1x1 ロスレス WebP（コーデック有無の判定用）
        private static readonly byte[] probeImage = new byte[]
        {
            0x52, 0x49, 0x46, 0x46, 0x1C, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50, 0x38, 0x4C,
            0x0F, 0x00, 0x00, 0x00, 0x2F, 0x00, 0x00, 0x00, 0x00, 0x07, 0x10, 0xFD, 0x8F, 0xFE, 0x07, 0x22,
            0xA2, 0xFF, 0x01, 0x00
        };

        private static readonly Lazy<bool> isCodecAvailable = new Lazy<bool>(() =>
        {
            try
            {
                using (var bmp = Load(probeImage))
                {
                    return bmp != null && bmp.Width == 1 && bmp.Height == 1;
                }
            }
            catch
            {
                return false;
            }
        });

        /// <summary>WIC で WebP をデコードできる環境か（初回のみ判定し、結果を保持する）</summary>
        public static bool IsCodecAvailable => isCodecAvailable.Value;

        public static Bitmap Load(byte[] data)
        {
            if (data == null || data.Length == 0) throw new NotSupportedException("Empty data");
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
