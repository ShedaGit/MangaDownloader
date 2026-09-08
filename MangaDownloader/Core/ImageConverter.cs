using ImageMagick;
using MangaDownloader.Extensions;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Core
{
    public sealed class ImageConverter
    {
        readonly ImageOptions _Options;

        public ImageConverter(ImageOptions options)
        {
            _Options = options;
        }

        public async Task<IReadOnlyList<FormattedImage>> ConvertAsync(
            IReadOnlyList<DownloadedPage> pages,
            IProgress<ProgressInfo>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var result = new FormattedImage[pages.Count];

            using var semaphore = new SemaphoreSlim(_Options.MaxConcurrency);

            var completed = 0;

            var tasks = pages.Select(async (page, index) =>
            {
                await semaphore.WaitAsync(cancellationToken);

                try
                {
                    var formattedImage = await Task.Run(() => Convert(page.Data), cancellationToken);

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

        public FormattedImage Convert(byte[] data)
        {
            var sourceFormat = DetectFormat(data.AsSpan());

            if (false == _Options.ConvertFrom.Contains(sourceFormat))
            {
                return new FormattedImage
                {
                    SourceFormat = sourceFormat,
                    Format = sourceFormat,
                    Data = data,
                    SourceData = data,
                };
            }

            if (_Options.ConvertFrom.SingleOrDefault() == ImageFormat.Unknown)
            {
                return new FormattedImage
                {
                    SourceFormat = sourceFormat,
                    Format = sourceFormat,
                    Data = data,
                    SourceData = data,
                };
            }

            try
            {
                using var image = new MagickImage(data);

                if (sourceFormat == ImageFormat.Unknown)
                    sourceFormat = image.Format.Parse<ImageFormat>();

                var targetFormat = _Options.ConvertTo;
                var quality = _Options.Quality;

                if (ExceedsFormatLimit(image, targetFormat))
                {
                    switch (_Options.Fallback.OnLimit)
                    {
                        case OnFormatLimit.KeepSource:
                            return new FormattedImage
                            {
                                SourceFormat = sourceFormat,
                                Format = sourceFormat,
                                Data = data,
                                SourceData = data,
                            };

                        case OnFormatLimit.Convert:
                            targetFormat = _Options.Fallback.Format;
                            quality = _Options.Fallback.Quality;
                            break;

                        case OnFormatLimit.Fail:
                            throw new InvalidOperationException(
                                $"Image {image.Width}x{image.Height} exceeds " +
                                $"the limits of {targetFormat}.");
                    }
                }

                if (targetFormat is ImageFormat.Jpeg && image.HasAlpha)
                {
                    image.BackgroundColor = MagickColors.White;
                    image.Alpha(AlphaOption.Remove);
                }

                image.Format = targetFormat.Parse<MagickFormat>();
                image.Quality = quality;

                return new FormattedImage
                {
                    SourceFormat = sourceFormat,
                    Format = targetFormat,
                    Data = image.ToByteArray(),
                    SourceData = data,
                };
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to convert {sourceFormat} image to {_Options.ConvertTo}.", ex);
            }
        }

        static bool ExceedsFormatLimit(MagickImage image, ImageFormat format)
        {
            return format switch
            {
                ImageFormat.WebP =>
                    image.Width > 16383 ||
                    image.Height > 16383,

                _ => false
            };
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
                return ImageFormat.WebP;
            }

            if (IsAvif(data))
                return ImageFormat.Avif;

            if (data.Length >= 6 
                && data[0] == (byte)'G' 
                && data[1] == (byte)'I' 
                && data[2] == (byte)'F' 
                && data[3] == (byte)'8' 
                && (data[4] == (byte)'7' 
                || data[4] == (byte)'9') 
                && data[5] == (byte)'a')
            {
                return ImageFormat.Gif;
            }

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
    }
}