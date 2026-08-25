using MangaDownloader.Models;

namespace MangaDownloader.Core
{
    public class FilePacker
    {
        public ChapterPack Pack(IReadOnlyList<FormattedImage> formattedImages, IProgress<ProgressInfo>? progress = null)
        {
            List<PackedFile> convertedImages = [];
            List<PackedFile> sourceImages = [];

            int counter = 0;
            foreach (var item in formattedImages)
            {
                convertedImages.Add(new PackedFile
                {
                    Name = $"{item.Page:0000}.{item.Format}",
                    Data = item.Data
                });

                sourceImages.Add(new PackedFile
                {
                    Name = $"{item.Page:0000}.{item.SourceFormat}",
                    Data = item.SourceData
                });

                counter++;
                progress?.Report(new ProgressInfo(counter, formattedImages.Count));
            }

            return new ChapterPack() 
            {
                ConvertedFiles = convertedImages,
                SourceFiles = sourceImages,
            };
        }
    }
}
