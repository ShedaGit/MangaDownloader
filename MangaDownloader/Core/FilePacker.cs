using MangaDownloader.Models;

namespace MangaDownloader.Core
{
    public class FilePacker
    {
        public PackedFile Pack(FormattedImage formatedImage)
        {
            return new PackedFile
            {
                Name = $"{formatedImage.Page:0000}.{formatedImage.Format}",
                Data = formatedImage.Data
            };
        }

        public IReadOnlyList<PackedFile> Pack(IReadOnlyList<FormattedImage> formatedImages, IProgress<ProgressInfo>? progress = null)
        {
            List<PackedFile> result = [];

            int counter = 0;
            foreach (var item in formatedImages)
            {
                var file = new PackedFile
                {
                    Name = $"{item.Page:0000}.{item.Format}",
                    Data = item.Data
                };

                result.Add(file);
                counter++;
                progress?.Report(new ProgressInfo(counter, formatedImages.Count));
            }

            return result;
        }
    }
}
