using ImageMagick;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace OCM.Core.Util
{
    /// <summary>
    /// Writes scaled down copies of user submitted images.
    /// </summary>
    public static class ImageResizer
    {
        /// <summary>
        /// Upper limit on decoded size (width x height x frames), so a small file can't expand to exhaust server memory.
        /// </summary>
        public const long MaxTotalPixels = 150_000_000;

        // ImageMagick can read over 100 formats, some of which are scripts or can reference other files and URLs.
        // Uploads are untrusted so only these are ever decoded.
        private static readonly MagickFormat[] AllowedSourceFormats = { MagickFormat.Jpeg, MagickFormat.Png, MagickFormat.Gif, MagickFormat.WebP };

        /// <summary>
        /// Decodes the source image once and writes a copy per output, each scaled down to at most its max width (never scaled up).
        /// The output format is chosen from the destination file extension. Animation is preserved for GIF output.
        /// </summary>
        public static async Task ResizeAsync(string sourceFile, params (string destFile, int maxWidth)[] outputs)
        {
            var source = await File.ReadAllBytesAsync(sourceFile);
            var sourceFormat = DetectFormat(source);
            var outputFormats = outputs.Select(o => GetOutputFormat(o.destFile)).ToArray();

            // naming the format stops ImageMagick choosing a decoder itself
            var settings = new MagickReadSettings { Format = sourceFormat };
            if (sourceFormat != MagickFormat.Gif || outputFormats.Any(f => f != MagickFormat.Gif))
            {
                // the other output formats hold a single image
                settings.FrameIndex = 0;
                settings.FrameCount = 1;
            }

            using var images = new MagickImageCollection();

            // reads the dimensions only, without decoding pixels
            images.Ping(source, settings);
            var totalPixels = images.Sum(i => (long)Math.Max(i.Width, i.Page.Width) * Math.Max(i.Height, i.Page.Height));
            if (totalPixels > MaxTotalPixels)
            {
                throw new InvalidDataException($"Image is too large to process ({totalPixels} pixels)");
            }

            images.Read(source, settings);

            if (images.Count > 1)
            {
                // animation frames can be partial updates of the previous frame, expand them so each can be scaled on its own
                images.Coalesce();
            }

            foreach (var image in images)
            {
                // apply any EXIF orientation (e.g. phone photos) to the pixels so width checks use the displayed dimensions
                image.AutoOrient();
            }

            for (var i = 0; i < outputs.Length; i++)
            {
                var (destFile, maxWidth) = outputs[i];

                using var output = images.Clone();
                foreach (var image in output)
                {
                    if (image.Width > maxWidth)
                    {
                        // height of 0 preserves the aspect ratio
                        image.Resize((uint)maxWidth, 0);
                    }
                }

                using var destination = File.Create(destFile);
                await output.WriteAsync(destination, outputFormats[i]);
            }
        }

        /// <summary>
        /// Identifies the image from its leading bytes, as the submitted extension may not match the content.
        /// </summary>
        private static MagickFormat DetectFormat(byte[] source)
        {
            var format = source.Length > 0 ? MagickFormatInfo.Create(source)?.Format : null;
            if (format == null || !AllowedSourceFormats.Contains(format.Value))
            {
                throw new InvalidDataException("File is not a supported image type");
            }

            return format.Value;
        }

        private static MagickFormat GetOutputFormat(string destFile)
        {
            return Path.GetExtension(destFile).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => MagickFormat.Jpeg,
                ".png" => MagickFormat.Png,
                ".gif" => MagickFormat.Gif,
                var extension => throw new NotSupportedException($"Unsupported output image type '{extension}'")
            };
        }
    }
}
