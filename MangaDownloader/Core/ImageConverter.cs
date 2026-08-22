using ImageMagick;
using MangaDownloader.Models;

namespace MangaDownloader.Core
{
    public sealed class ImageConverter
    {
        const int _JpegQuality = 90;
        readonly int _MaxConcurrency;

        static readonly HashSet<ImageFormat> _formatsToConvert =
        [
            ImageFormat.Avif,
            // ImageFormat.Png,
            // ImageFormat.Webp,
        ];

        public ImageConverter(int maxConcurrency = 2)
        {
            _MaxConcurrency = maxConcurrency;
        }

        public async Task<IReadOnlyList<FormattedImage>> ConvertAsync(
            IReadOnlyList<DownloadedPage> pages,
            IProgress<ProgressInfo>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var result = new FormattedImage[pages.Count];

            using var semaphore = new SemaphoreSlim(_MaxConcurrency);

            var completed = 0;

            var tasks = pages.Select(async (page, index) =>
            {
                await semaphore.WaitAsync(cancellationToken);

                try
                {
                    var formattedImage = ConvertToFormatedJpeg(page.Data);

                    formattedImage.Page = page.Page;

                    result[index] = formattedImage;

                    var current =
                        Interlocked.Increment(ref completed);

                    progress?.Report(
                        new ProgressInfo(
                            current,
                            pages.Count));
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);

            return result;
        }

        public static FormattedImage ConvertToFormatedJpeg(byte[] data)
        {
            var sourceFormat = DetectFormat(data.AsSpan());

            if (false == _formatsToConvert.Contains(sourceFormat) && sourceFormat != ImageFormat.Unknown)
            {
                return new FormattedImage
                {
                    SourceFormat = sourceFormat,
                    Format = sourceFormat,
                    Data = data
                };
            }

            try
            {
                using var image = new MagickImage(data);

                if (sourceFormat == ImageFormat.Unknown)
                    sourceFormat = ConvertFormat(image.Format);

                if (image.HasAlpha)
                {
                    image.BackgroundColor = MagickColors.White;
                    image.Alpha(AlphaOption.Remove);
                }

                image.Format = MagickFormat.Jpeg;
                image.Quality = _JpegQuality;

                return new FormattedImage
                {
                    SourceFormat = sourceFormat,
                    Format = ImageFormat.Jpeg,
                    Data = image.ToByteArray()
                };
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Failed to convert {sourceFormat} image to JPEG.",
                    ex);
            }
        }

        public static ImageFormat DetectFormat(ReadOnlySpan<byte> data)
        {
            if (data.Length >= 3 &&
                data[0] == 0xFF &&
                data[1] == 0xD8 &&
                data[2] == 0xFF)
            {
                return ImageFormat.Jpeg;
            }

            if (data.Length >= 8 &&
                data[0] == 0x89 &&
                data[1] == 0x50 &&
                data[2] == 0x4E &&
                data[3] == 0x47 &&
                data[4] == 0x0D &&
                data[5] == 0x0A &&
                data[6] == 0x1A &&
                data[7] == 0x0A)
            {
                return ImageFormat.Png;
            }

            if (data.Length >= 12 &&
                data[0] == 'R' &&
                data[1] == 'I' &&
                data[2] == 'F' &&
                data[3] == 'F' &&
                data[8] == 'W' &&
                data[9] == 'E' &&
                data[10] == 'B' &&
                data[11] == 'P')
            {
                return ImageFormat.Webp;
            }

            if (IsAvif(data))
                return ImageFormat.Avif;

            return ImageFormat.Unknown;

            bool IsAvif(ReadOnlySpan<byte> data)
            {
                if (data.Length < 12)
                    return false;

                // ISO BMFF:
                // [4 bytes size][4 bytes "ftyp"][4 bytes major_brand]

                if (data[4] != 'f' ||
                    data[5] != 't' ||
                    data[6] != 'y' ||
                    data[7] != 'p')
                {
                    return false;
                }

                return IsAvifBrand(data[8..12]);
            }

            bool IsAvifBrand(ReadOnlySpan<byte> brand)
            {
                return brand.SequenceEqual("avif"u8) ||
                       brand.SequenceEqual("avis"u8);
            }
        }

        public static ImageFormat ConvertFormat(MagickFormat format)
        {
            return format switch
            {
                MagickFormat.Jpeg => ImageFormat.Jpeg,
                MagickFormat.Png => ImageFormat.Png,
                MagickFormat.WebP => ImageFormat.Webp,
                MagickFormat.Avif => ImageFormat.Avif,

                _ => throw new NotSupportedException(
                    $"Unsupported image format: {format}")
            };
        }
    }
}