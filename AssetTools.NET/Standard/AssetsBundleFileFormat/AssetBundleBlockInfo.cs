namespace AssetsTools.NET
{
    public class AssetBundleBlockInfo
    {
        /// <summary>
        /// Decompressed size of this block.
        /// </summary>
        public uint DecompressedSize { get; set; }
        /// <summary>
        /// Compressed size of this block. If uncompressed, this is the same as DecompressedSize.
        /// </summary>
        public uint CompressedSize { get; set; }
        /// <summary>
        /// Flags of this block. <br/>
        /// First 6 bits (0x3f mask): Compression mode. 0 for uncompressed, 1 for LZMA, 2/3 for LZ4/LZ4HC. <br/>
        /// 0x40: Streamed if unset (will be read in blocks) <br/>
        /// </summary>
        public ushort Flags { get; set; }
        /// <summary>
        /// Offset of this block's data, relative to the start of the file data. <br/>
        /// Only stored in bundles with version 9 or higher, where blocks can be padded to 16 bytes.
        /// -1 means the offset isn't known, in which case the block starts where the last one ends.
        /// </summary>
        public long DataOffset { get; set; } = -1;
        public byte GetCompressionType() { return (byte)(Flags & 0x3F); }
    }
}
