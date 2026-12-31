using NUnit.Framework;
using System.IO;
using System.Linq;

namespace AssetsTools.NET.Tests
{
    public class Lz4BlockTests
    {
        private const int BLOCK_SIZE = 32;

        // an LZ4 block of literals only
        private static byte[] LiteralBlock(byte value)
        {
            return new byte[] { 0xf0, BLOCK_SIZE - 15 }.Concat(Enumerable.Repeat(value, BLOCK_SIZE)).ToArray();
        }

        private static LZ4BlockStream Open(byte[] data, params int[] compressedSizes)
        {
            return new LZ4BlockStream(new MemoryStream(data), 0, compressedSizes.Select(s => new AssetBundleBlockInfo
            {
                CompressedSize = (uint)s,
                DecompressedSize = BLOCK_SIZE,
                Flags = 2,
                DataOffset = -1
            }).ToArray());
        }

        [Test]
        public void WholeBlocksAreRead()
        {
            byte[] a = LiteralBlock(1), b = LiteralBlock(2);
            LZ4BlockStream stream = Open(a.Concat(b).ToArray(), a.Length, b.Length);
            byte[] read = new byte[2 * BLOCK_SIZE + 1];
            Assert.AreEqual(2 * BLOCK_SIZE, stream.Read(read, 0, read.Length));
            Assert.AreEqual(1, read[BLOCK_SIZE - 1]);
            Assert.AreEqual(2, read[2 * BLOCK_SIZE - 1]);
            Assert.AreEqual(0, stream.Read(read, 0, 1));
        }

        [Test]
        public void BlockCutShortIsReadUpToTheCut()
        {
            byte[] a = LiteralBlock(1), b = LiteralBlock(2);
            LZ4BlockStream stream = Open(a.Concat(b).Take(a.Length + b.Length - 8).ToArray(), a.Length, b.Length);
            byte[] read = new byte[2 * BLOCK_SIZE];
            Assert.AreEqual(2 * BLOCK_SIZE - 8, stream.Read(read, 0, 2 * BLOCK_SIZE - 8));
            Assert.AreEqual(2, read[2 * BLOCK_SIZE - 9]);
            Assert.Throws<InvalidDataException>(() => stream.Read(read, 0, 1));
            stream.Position = 0;
            Assert.Throws<InvalidDataException>(() => stream.Read(read, 0, read.Length));
        }

        [Test]
        public void ZeroedBlockIsNotRead()
        {
            LZ4BlockStream stream = Open(new byte[2 * BLOCK_SIZE], 2 * BLOCK_SIZE);
            Assert.Throws<InvalidDataException>(() => stream.Read(new byte[BLOCK_SIZE], 0, BLOCK_SIZE));
        }
    }
}
