using System;
using System.Collections.Generic;

namespace AssetsTools.NET
{
    public class TypeTreeBlob
    {
        /// <summary>
        /// Nodes for this type. This list will be empty if the type is stripped.
        /// </summary>
        public List<TypeTreeNode> Nodes { get; set; }
        /// <summary>
        /// String table bytes for this type.
        /// </summary>
        public byte[] StringBufferBytes { get; set; }
        /// <summary>
        /// Version from the blob header. Only used in versions &gt;= 23. This is 23 in version 23 files
        /// and 32 or 33 in later ones. 0 means it isn't set, and a version is picked when writing.
        /// </summary>
        public uint BlobVersion { get; set; }
        /// <summary>
        /// Hashes of the shared type trees (see <see cref="AssetsFileMetadata.SharedTypeTrees"/>) that nodes
        /// in this blob point to. Only used when <see cref="BlobVersion"/> is 33 or higher.
        /// </summary>
        public Hash128[] SubtreeHashes { get; set; } = new Hash128[0];

        private const int TYPE_TREE_HEADER_MAGIC = 0x7474686d;
        private const uint SUBTREE_HASHES_BLOB_VERSION = 33;

        /// <summary>
        /// Read the <see cref="TypeTreeBlob"/> with the provided reader and format version.
        /// <paramref name="version"/> must be set in versions &lt; 23. In versions &gt;= 32,
        /// setting version to <see cref="uint.MaxValue"/> will read a version from the header.
        /// <see cref="uint.MaxValue"/> should be used when reading external type trees.
        /// </summary>
        /// <param name="reader">The reader to use.</param>
        /// <param name="version">The version of the file, or max int to auto-detect.</param>
        public void Read(AssetsFileReader reader, uint version)
        {
            if (version >= 23 || version == uint.MaxValue)
            {
                uint extTypeTreeMagic = reader.ReadUInt32();
                if (extTypeTreeMagic != TYPE_TREE_HEADER_MAGIC)
                {
                    throw new Exception("Expected tthm in extended type tree type");
                }

                BlobVersion = reader.ReadUInt32();
                if (version == uint.MaxValue)
                {
                    version = BlobVersion;
                }
            }

            int typeTreeNodeCount = reader.ReadInt32();
            int stringBufferLen = reader.ReadInt32();

            Nodes = new List<TypeTreeNode>(typeTreeNodeCount);
            for (int i = 0; i < typeTreeNodeCount; i++)
            {
                TypeTreeNode typeField = new TypeTreeNode();
                typeField.Read(reader, version);
                Nodes.Add(typeField);
            }

            StringBufferBytes = reader.ReadBytes(stringBufferLen);

            if (BlobVersion >= SUBTREE_HASHES_BLOB_VERSION)
            {
                int subtreeHashCount = reader.ReadInt32();
                SubtreeHashes = new Hash128[subtreeHashCount];
                for (int i = 0; i < subtreeHashCount; i++)
                {
                    SubtreeHashes[i] = new Hash128(reader);
                }
            }
        }

        /// <summary>
        /// Write the <see cref="TypeTreeBlob"/> with the provided writer and format version.
        /// </summary>
        /// <param name="writer">The writer to use.</param>
        /// <param name="version">The version of the file.</param>
        public void Write(AssetsFileWriter writer, uint version)
        {
            uint blobVersion = BlobVersion;
            if (version >= 23)
            {
                if (blobVersion == 0)
                {
                    if (version == 23)
                    {
                        blobVersion = 23;
                    }
                    else
                    {
                        blobVersion = SubtreeHashes.Length > 0 ? SUBTREE_HASHES_BLOB_VERSION : 32;
                    }
                }

                writer.Write(TYPE_TREE_HEADER_MAGIC);
                writer.Write(blobVersion);
            }

            writer.Write(Nodes.Count);
            writer.Write(StringBufferBytes.Length);

            for (int i = 0; i < Nodes.Count; i++)
            {
                Nodes[i].Write(writer, version);
            }

            writer.Write(StringBufferBytes);

            if (version >= 23 && blobVersion >= SUBTREE_HASHES_BLOB_VERSION)
            {
                writer.Write(SubtreeHashes.Length);
                for (int i = 0; i < SubtreeHashes.Length; i++)
                {
                    writer.Write(SubtreeHashes[i].data);
                }
            }
        }
    }
}
