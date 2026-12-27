using ImageMagick;
using OCM.Core.Util;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace OCM.API.Tests
{
    public sealed class ImageResizerTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("ocm-img-").FullName;

        public void Dispose() => Directory.Delete(_folder, true);

        private string PathFor(string name) => Path.Combine(_folder, name);

        private string WriteSource(string name, byte[] content)
        {
            File.WriteAllBytes(PathFor(name), content);
            return PathFor(name);
        }

        private static byte[] CreateImage(MagickFormat format, uint width, uint height)
        {
            using var image = new MagickImage(MagickColors.Red, width, height);
            return image.ToByteArray(format);
        }

        [Theory]
        [InlineData(".jpg", MagickFormat.Jpeg)]
        [InlineData(".jpeg", MagickFormat.Jpeg)]
        [InlineData(".png", MagickFormat.Png)]
        [InlineData(".gif", MagickFormat.Gif)]
        public async Task EachOutputIsScaledToItsMaxWidth(string extension, MagickFormat format)
        {
            var source = WriteSource("source" + extension, CreateImage(format, 3000, 1500));

            await ImageResizer.ResizeAsync(source,
                (PathFor("thmb" + extension), 100),
                (PathFor("medi" + extension), 400),
                (PathFor("orig" + extension), 2048));

            AssertImage(PathFor("thmb" + extension), format, 100, 50);
            AssertImage(PathFor("medi" + extension), format, 400, 200);
            AssertImage(PathFor("orig" + extension), format, 2048, 1024);
        }

        [Fact]
        public async Task SmallImagesAreNotScaledUp()
        {
            var source = WriteSource("source.png", CreateImage(MagickFormat.Png, 80, 60));

            await ImageResizer.ResizeAsync(source, (PathFor("out.png"), 100));

            AssertImage(PathFor("out.png"), MagickFormat.Png, 80, 60);
        }

        [Fact]
        public async Task ExifOrientationIsAppliedToThePixels()
        {
            // stored landscape with red on the left, tagged as needing a 90 degree clockwise turn to display
            using var image = new MagickImage(MagickColors.Blue, 600, 400);
            using (var left = new MagickImage(MagickColors.Red, 300, 400))
            {
                image.Composite(left, 0, 0, CompositeOperator.Over);
            }
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Orientation, (ushort)6);
            image.SetProfile(exif);
            image.Orientation = Orientation.RightTop;
            var source = WriteSource("source.jpg", image.ToByteArray(MagickFormat.Jpeg));

            await ImageResizer.ResizeAsync(source, (PathFor("out.jpg"), 200));

            using var output = new MagickImage(File.ReadAllBytes(PathFor("out.jpg")));
            Assert.Equal((200u, 300u), (output.Width, output.Height));

            // must not be left tagged, or viewers would rotate it a second time
            Assert.True(output.Orientation is Orientation.Undefined or Orientation.TopLeft);
            var orientation = output.GetExifProfile()?.GetValue(ExifTag.Orientation);
            Assert.True(orientation == null || orientation.Value == 1);

            using var pixels = output.GetPixels();
            var top = pixels.GetPixel(100, 30).ToColor();
            var bottom = pixels.GetPixel(100, 270).ToColor();
            Assert.True(top.R > 200 && top.B < 50, $"Expected red at the top, got {top}");
            Assert.True(bottom.B > 200 && bottom.R < 50, $"Expected blue at the bottom, got {bottom}");
        }

        [Fact]
        public async Task GifAnimationIsPreserved()
        {
            var source = WriteSource("source.gif", CreateAnimatedGif());

            await ImageResizer.ResizeAsync(source, (PathFor("out.gif"), 100));

            using var frames = new MagickImageCollection(File.ReadAllBytes(PathFor("out.gif")));
            Assert.Equal(2, frames.Count);
            Assert.All(frames, f => Assert.Equal(20u, f.AnimationDelay));

            // the second frame only updated one corner, the rest carries over from the first
            frames.Coalesce();
            Assert.All(frames, f => Assert.Equal((100u, 50u), (f.Width, f.Height)));
            using var pixels = frames[1].GetPixels();
            var updated = pixels.GetPixel(10, 10).ToColor();
            var carriedOver = pixels.GetPixel(90, 40).ToColor();
            Assert.True(updated.B > 200 && updated.R < 50, $"Expected blue, got {updated}");
            Assert.True(carriedOver.R > 200 && carriedOver.B < 50, $"Expected red, got {carriedOver}");
        }

        [Fact]
        public async Task AnimatedSourceWritesOneImageForOtherFormats()
        {
            var source = WriteSource("source.jpg", CreateAnimatedGif());

            await ImageResizer.ResizeAsync(source, (PathFor("out.jpg"), 100));

            AssertImage(PathFor("out.jpg"), MagickFormat.Jpeg, 100, 50);
            Assert.Equal(2, Directory.GetFiles(_folder).Length);
        }

        [Theory]
        [InlineData(MagickFormat.Png)]
        [InlineData(MagickFormat.WebP)]
        public async Task MislabelledImagesAreConvertedToTheRequestedType(MagickFormat actualFormat)
        {
            var source = WriteSource("source.jpg", CreateImage(actualFormat, 200, 100));

            await ImageResizer.ResizeAsync(source, (PathFor("out.jpg"), 100));

            AssertImage(PathFor("out.jpg"), MagickFormat.Jpeg, 100, 50);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not an image")]
        [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"100\"><rect width=\"200\" height=\"100\"/></svg>")]
        [InlineData("<?xml version=\"1.0\"?><image><read filename=\"other.png\"/></image>")]
        [InlineData("push graphic-context\nviewbox 0 0 200 100\nimage over 0,0 0,0 'other.png'\npop graphic-context")]
        [InlineData("%!PS-Adobe-3.0\nshowpage")]
        public async Task OtherContentIsRejectedWhateverTheExtension(string content)
        {
            var source = WriteSource("source.png", Encoding.ASCII.GetBytes(content));

            await Assert.ThrowsAsync<InvalidDataException>(() => ImageResizer.ResizeAsync(source, (PathFor("out.png"), 100)));

            Assert.False(File.Exists(PathFor("out.png")));
        }

        [Fact]
        public async Task CorruptImagesAreRejected()
        {
            var png = CreateImage(MagickFormat.Png, 200, 100);
            var source = WriteSource("source.png", png[..20]);

            await Assert.ThrowsAnyAsync<MagickException>(() => ImageResizer.ResizeAsync(source, (PathFor("out.png"), 100)));
        }

        [Fact]
        public async Task OversizedJpegIsRejectedBeforeDecoding()
        {
            var jpeg = CreateImage(MagickFormat.Jpeg, 16, 16);

            // rewrite the dimensions in the start of frame header: marker, length (2), precision (1), height (2), width (2)
            var frameHeader = jpeg.AsSpan().IndexOf(new byte[] { 0xFF, 0xC0 });
            Assert.True(frameHeader > 0);
            new byte[] { 0x4E, 0x20, 0x4E, 0x20 }.CopyTo(jpeg, frameHeader + 5); // 20000 x 20000

            await AssertTooLarge(WriteSource("source.jpg", jpeg), "out.jpg");
        }

        [Fact]
        public async Task OversizedGifCanvasIsRejectedBeforeDecoding()
        {
            var gif = CreateImage(MagickFormat.Gif, 16, 16);

            // the canvas size follows the 6 byte signature
            new byte[] { 0x20, 0x4E, 0x20, 0x4E }.CopyTo(gif, 6); // 20000 x 20000

            await AssertTooLarge(WriteSource("source.gif", gif), "out.gif");
        }

        private async Task AssertTooLarge(string source, string output)
        {
            var exp = await Assert.ThrowsAsync<InvalidDataException>(() => ImageResizer.ResizeAsync(source, (PathFor(output), 100)));
            Assert.Contains("too large", exp.Message);
        }

        private static byte[] CreateAnimatedGif()
        {
            using var frames = new MagickImageCollection
            {
                new MagickImage(MagickColors.Red, 200, 100) { AnimationDelay = 20, GifDisposeMethod = GifDisposeMethod.None },
                new MagickImage(MagickColors.Blue, 60, 40) { AnimationDelay = 20, GifDisposeMethod = GifDisposeMethod.None, Page = new MagickGeometry(0, 0, 200, 100) }
            };
            return frames.ToByteArray(MagickFormat.Gif);
        }

        private static void AssertImage(string file, MagickFormat format, uint width, uint height)
        {
            using var images = new MagickImageCollection(File.ReadAllBytes(file));
            var image = Assert.Single(images);
            Assert.Equal(format, image.Format);
            Assert.Equal((width, height), (image.Width, image.Height));
        }
    }
}
