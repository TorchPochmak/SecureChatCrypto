using SecureChat.Common;
using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace SecureChat.NewClient.Converters
{
    public class ByteArrayToImageConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value == null || !(value is byte[] binaryData))
                return null;

            try
            {
                var bmp = new System.Windows.Media.Imaging.BitmapImage();

                using (var stream = new System.IO.MemoryStream(binaryData))
                {
                    stream.Position = 0;
                    bmp.BeginInit();
                    bmp.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = stream;
                    bmp.EndInit();
                }

                if (bmp.CanFreeze)
                    bmp.Freeze();

                return bmp;
            }
            catch (Exception)
            {
                return null;
            }
        }
        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value == null)
                return null;

            var bmp = (System.Windows.Media.Imaging.BitmapSource)value;

            int stride = bmp.PixelWidth * ((bmp.Format.BitsPerPixel + 7) / 8);

            byte[] binaryData = new byte[bmp.PixelHeight * stride];

            bmp.CopyPixels(binaryData, stride, 0);

            return binaryData;
        }
    }
}
