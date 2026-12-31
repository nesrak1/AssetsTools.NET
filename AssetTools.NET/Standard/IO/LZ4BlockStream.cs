using AssetsTools.NET.Extra;
using AssetsTools.NET.Extra.Decompressors.LZ4;
using System;
using System.Collections.Generic;
using System.IO;

namespace AssetsTools.NET
{
    public class LZ4BlockStream : Stream
    {
        private readonly long length;
        private readonly long blockSize;
        private readonly long[] blockStarts; // decompressed start position of every block

        private readonly AssetBundleBlockInfo[] blockInfos;
        private readonly long[] blockPoses;

        private readonly Dictionary<int, MemoryStream> decompressedBlockMap;
        private readonly Queue<int> decompressedBlockQueue;

        public int maxBlockMapSize;
        public const int DEFAULT_MAX_BLOCK_MAP_SIZE = 23; // roughly 3mb of cache

        public LZ4BlockStream(
            Stream baseStream, long baseOffset, AssetBundleBlockInfo[] blockInfos,
            int maxBlockMapSize = DEFAULT_MAX_BLOCK_MAP_SIZE
        )
        {
            if (baseOffset < 0 || baseOffset > baseStream.Length)
                throw new ArgumentOutOfRangeException(nameof(baseOffset));

            if (length >= 0 && baseOffset + length > baseStream.Length)
                throw new ArgumentOutOfRangeException(nameof(length));

            decompressedBlockMap = new Dictionary<int, MemoryStream>();
            decompressedBlockQueue = new Queue<int>();

            if (blockInfos.Length == 0)
            {
                length = 0;
                blockSize = 0x20000;

                BaseStream = new MemoryStream();
                BaseOffset = baseOffset;

                this.blockInfos = new AssetBundleBlockInfo[0];
                blockPoses = new long[0];
                blockStarts = new long[0];
                return;
            }

            // blocks are usually 0x20000 bytes when decompressed, but newer Unity versions
            // can produce blocks of different sizes (for example, when a block ends at a file
            // boundary), so we keep the start of every block and look up the block by position.

            long compressedFileOff = blockInfos[0].CompressedSize;
            blockPoses = new long[blockInfos.Length];
            blockStarts = new long[blockInfos.Length];
            blockPoses[0] = 0;
            blockStarts[0] = 0;

            blockSize = GetLz4BlockSize(blockInfos);

            length = blockInfos[0].DecompressedSize;

            for (int i = 1; i < blockInfos.Length; i++)
            {
                blockStarts[i] = length;
                length += blockInfos[i].DecompressedSize;

                blockPoses[i] = compressedFileOff;
                compressedFileOff += blockInfos[i].CompressedSize;
            }

            // version 9+ bundles store where each block starts (blocks may be padded)
            for (int i = 0; i < blockInfos.Length; i++)
            {
                if (blockInfos[i].DataOffset >= 0)
                    blockPoses[i] = blockInfos[i].DataOffset;
            }

            if (blockSize > int.MaxValue)
            {
                throw new NotImplementedException("Block size too large!");
            }

            this.blockInfos = blockInfos;
            this.maxBlockMapSize = maxBlockMapSize;

            BaseStream = baseStream;
            BaseOffset = baseOffset;
        }

        public Stream BaseStream
        {
            get;
        }

        public long BaseOffset
        {
            get;
        }

        public override long Position
        {
            get;
            set;
        }

        public override long Length
        {
            get { return length; }
        }

        public override void Flush()
        {
            BaseStream.Flush();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int readCount = 0;

            while (readCount < count)
            {
                MemoryStream blockStream;

                if (Position >= length)
                {
                    break;
                }

                int blockIndex = FindBlockIndex(Position);
                if (!decompressedBlockMap.ContainsKey(blockIndex))
                {
                    if (decompressedBlockMap.Count >= maxBlockMapSize)
                    {
                        int frontItem = decompressedBlockQueue.Dequeue();
                        decompressedBlockMap[frontItem].Close();
                        decompressedBlockMap.Remove(frontItem);
                    }

                    BaseStream.Position = BaseOffset + blockPoses[blockIndex];

                    MemoryStream compressedStream = new MemoryStream();
                    BaseStream.CopyToCompat(compressedStream, blockInfos[blockIndex].CompressedSize, (int)Math.Min(blockSize, 0x20000));
                    compressedStream.Position = 0;

                    byte compressionType = blockInfos[blockIndex].GetCompressionType();
                    if (compressionType == 0)
                    {
                        blockStream = compressedStream;
                    }
                    else if (compressionType == 2 || compressionType == 3)
                    {
                        byte[] blockData = new byte[blockInfos[blockIndex].DecompressedSize];
                        using (Lz4DecoderStream decoder = new Lz4DecoderStream(compressedStream))
                        {
                            // a block that is cut short or corrupt can give less than its size
                            int decodedSize = decoder.Read(blockData, 0, blockData.Length);
                            blockStream = new MemoryStream(blockData, 0, decodedSize);
                        }
                    }
                    else
                    {
                        throw new Exception("Invalid block compression type in supposed LZ4 only stream!");
                    }

                    decompressedBlockMap[blockIndex] = blockStream;
                    decompressedBlockQueue.Enqueue(blockIndex);
                }
                else
                {
                    blockStream = decompressedBlockMap[blockIndex];
                }

                blockStream.Position = Position - blockStarts[blockIndex];
                int thisReadCount = blockStream.Read(buffer, offset + readCount, (int)Math.Min(blockStream.Length, count - readCount));

                if (thisReadCount == 0)
                {
                    // not the end of the stream: the block has less data than its size
                    throw new InvalidDataException($"Bundle block {blockIndex} is cut short or corrupt.");
                }

                readCount += thisReadCount;
                Position += thisReadCount;
            }

            return readCount;
        }

        private int FindBlockIndex(long position)
        {
            // last block whose start is <= position
            int lo = 0;
            int hi = blockStarts.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (blockStarts[mid] <= position)
                    lo = mid;
                else
                    hi = mid - 1;
            }
            return lo;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            long newPosition;
            switch (origin)
            {
                case SeekOrigin.Begin:
                    newPosition = offset;
                    break;

                case SeekOrigin.Current:
                    newPosition = Position + offset;
                    break;

                case SeekOrigin.End:
                    newPosition = Position + Length + offset;
                    break;

                default:
                    throw new ArgumentException();
            }

            if (newPosition < 0 || newPosition > Length)
                throw new ArgumentOutOfRangeException(nameof(offset));

            Position = newPosition;
            return Position;
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException($"{nameof(LZ4BlockStream)} cannot be written to, only read from.");
        }

        private long GetLz4BlockSize(AssetBundleBlockInfo[] blockInfos)
        {
            // we need to do this instead of just reading the first block
            // because if a compressed block ends up being bigger than the
            // actual decompressed size, unity will just use an uncompressed
            // block instead. so we need to find the first compressed block.
            for (int i = 0; i < blockInfos.Length; i++)
            {
                if (blockInfos[i].GetCompressionType() == 2 || blockInfos[i].GetCompressionType() == 3)
                {
                    return blockInfos[i].DecompressedSize;
                }
            }

            if (blockInfos[0].GetCompressionType() == 0)
            {
                return blockInfos[0].DecompressedSize;
            }

            throw new Exception("No LZ4 blocks were found in block infos. Can't find block size.");
        }

        public override bool CanRead => BaseStream.CanRead;

        public override bool CanSeek => BaseStream.CanSeek;

        public override bool CanWrite => BaseStream.CanWrite;
    }
}
