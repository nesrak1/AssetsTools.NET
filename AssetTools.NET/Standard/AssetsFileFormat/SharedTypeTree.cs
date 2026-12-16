using System.Collections.Generic;

namespace AssetsTools.NET
{
    /// <summary>
    /// A type tree that other type trees can point to instead of repeating its nodes. Stored in the
    /// metadata of version 26 and higher files.
    /// </summary>
    public class SharedTypeTree
    {
        /// <summary>
        /// Hash of this type tree. Nodes point to a shared type tree by the hash in a
        /// <see cref="TypeTreeBlob.SubtreeHashes"/> entry.
        /// </summary>
        public Hash128 Hash { get; set; }
        /// <summary>
        /// Is the type blob a definition (includes nodes)? If not, it is an external reference (includes no nodes).
        /// </summary>
        public bool TypeBlobIsDefinition { get; set; }
        /// <summary>
        /// The type tree blob containing type nodes and the string buffer.
        /// </summary>
        public TypeTreeBlob TypeBlob { get; set; }

        /// <summary>
        /// Read the <see cref="SharedTypeTree"/> with the provided reader and format version.
        /// </summary>
        /// <param name="reader">The reader to use.</param>
        /// <param name="version">The version of the file.</param>
        public void Read(AssetsFileReader reader, uint version)
        {
            Hash = new Hash128(reader);
            int typeTreeSize = reader.ReadInt32();

            TypeBlobIsDefinition = typeTreeSize != 0;
            if (TypeBlobIsDefinition)
            {
                TypeBlob = new TypeTreeBlob();
                TypeBlob.Read(reader, version);
            }
            else
            {
                TypeBlob = new TypeTreeBlob()
                {
                    Nodes = new List<TypeTreeNode>(),
                    StringBufferBytes = new byte[0]
                };
            }
        }

        /// <summary>
        /// Write the <see cref="SharedTypeTree"/> with the provided writer and format version.
        /// </summary>
        /// <param name="writer">The writer to use.</param>
        /// <param name="version">The version of the file.</param>
        public void Write(AssetsFileWriter writer, uint version)
        {
            writer.Write(Hash.data);

            writer.Write(0); // we'll come back and fill this later
            long typeTreeDataStartPos = writer.Position;

            if (TypeBlobIsDefinition)
            {
                TypeBlob.Write(writer, version);

                long curPos = writer.Position;
                int typeTreeDataLen = (int)(curPos - typeTreeDataStartPos);

                writer.Position = typeTreeDataStartPos - 4;
                writer.Write(typeTreeDataLen);
                writer.Position = curPos;
            }
        }

        /// <summary>
        /// Get the maximum size of this shared type tree.
        /// </summary>
        /// <param name="version">The version of the file.</param>
        public long GetSize(uint version)
        {
            long size = 16 + 4;
            if (TypeBlobIsDefinition)
            {
                size += 8 + 4 + 4;
                size += TypeTreeNode.GetSize(version) * TypeBlob.Nodes.Count;
                size += TypeBlob.StringBufferBytes.Length;
                size += 4 + 16 * TypeBlob.SubtreeHashes.Length;
            }

            return size;
        }
    }
}
