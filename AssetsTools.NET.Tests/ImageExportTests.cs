using AssetsTools.NET.Texture;
using NUnit.Framework;
using System.IO;

namespace AssetsTools.NET.Tests
{
    public class ImageExportTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void OverwritingLargerImageRemovesTrailingData(bool useInstance)
        {
            var texture = new TextureFile
            {
                m_Width = 1,
                m_Height = 1,
                m_TextureFormat = (int)TextureFormat.RGBA32
            };
            byte[] pixel = { 10, 20, 30, 255 };
            using var expected = new MemoryStream();
            Assert.IsTrue(texture.DecodeTextureImage(pixel, expected, ImageExportType.Png));

            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(path, new byte[expected.Length + 100]);
                bool success = useInstance
                    ? texture.DecodeTextureImage(pixel, path, ImageExportType.Png)
                    : TextureFile.DecodeManagedImage(pixel, TextureFormat.RGBA32, 1, 1, path, ImageExportType.Png);

                Assert.IsTrue(success);
                CollectionAssert.AreEqual(expected.ToArray(), File.ReadAllBytes(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void UnsupportedFormatLeavesExistingFileIntact()
        {
            string path = Path.GetTempFileName();
            try
            {
                byte[] original = { 1, 2, 3 };
                File.WriteAllBytes(path, original);
                Assert.IsFalse(TextureFile.DecodeManagedImage(
                    new byte[4], (TextureFormat)(-1), 1, 1, path, ImageExportType.Png));
                CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
