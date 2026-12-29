using System;
using System.Collections.Generic;
using System.Text;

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

        private const int TYPE_TREE_HEADER_MAGIC = 0x7474686d;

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

                uint extTypeTreeVer = reader.ReadUInt32();
                if (version != uint.MaxValue)
                {
                    if (extTypeTreeVer != version)
                    {
                        throw new Exception($"Expected version {version} in extended type tree type, found {extTypeTreeVer}");
                    }
                }
                else
                {
                    version = extTypeTreeVer;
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
        }

        /// <summary>
        /// Write the <see cref="TypeTreeBlob"/> with the provided writer and format version.
        /// </summary>
        /// <param name="writer">The writer to use.</param>
        /// <param name="version">The version of the file.</param>
        public void Write(AssetsFileWriter writer, uint version)
        {
            if (version >= 23)
            {
                writer.Write(TYPE_TREE_HEADER_MAGIC);
                writer.Write(version);
            }

            writer.Write(Nodes.Count);
            writer.Write(StringBufferBytes.Length);

            for (int i = 0; i < Nodes.Count; i++)
            {
                Nodes[i].Write(writer, version);
            }

            writer.Write(StringBufferBytes);
        }

        /// <summary>
        /// Does a file of this format version store type trees in the nested format (each node
        /// followed by its children) instead of the blob format (node list and string table)?
        /// Versions 9 and 11 use the nested format, while versions 10, 12, and later use the blob format.
        /// </summary>
        /// <param name="version">The version of the file.</param>
        public static bool IsNestedFormat(uint version)
        {
            return version < 10 || version == 11;
        }

        /// <summary>
        /// Read a type tree stored in the nested format used by versions 9 and 11.
        /// The nodes are converted to the flat <see cref="Nodes"/> list with a new string table.
        /// </summary>
        /// <param name="reader">The reader to use.</param>
        public void ReadNested(AssetsFileReader reader)
        {
            Nodes = new List<TypeTreeNode>();
            List<byte> stringBuffer = new List<byte>();
            Dictionary<string, uint> stringOffsets = new Dictionary<string, uint>();
            ReadNestedNode(reader, 0, stringBuffer, stringOffsets);
            StringBufferBytes = stringBuffer.ToArray();
        }

        private void ReadNestedNode(AssetsFileReader reader, byte level, List<byte> stringBuffer, Dictionary<string, uint> stringOffsets)
        {
            TypeTreeNode node = new TypeTreeNode();
            node.Level = level;
            node.TypeStrOffset = AddNestedString(reader.ReadNullTerminated(), stringBuffer, stringOffsets);
            node.NameStrOffset = AddNestedString(reader.ReadNullTerminated(), stringBuffer, stringOffsets);
            node.ByteSize = reader.ReadInt32();
            node.Index = reader.ReadUInt32();
            node.TypeFlags = (TypeTreeNodeFlags)reader.ReadInt32();
            node.Version = (ushort)reader.ReadInt32();
            node.MetaFlags = reader.ReadUInt32();
            Nodes.Add(node);

            int childCount = reader.ReadInt32();
            for (int i = 0; i < childCount; i++)
            {
                ReadNestedNode(reader, (byte)(level + 1), stringBuffer, stringOffsets);
            }
        }

        private static uint AddNestedString(string str, List<byte> stringBuffer, Dictionary<string, uint> stringOffsets)
        {
            if (!stringOffsets.TryGetValue(str, out uint offset))
            {
                offset = (uint)stringBuffer.Count;
                stringBuffer.AddRange(Encoding.UTF8.GetBytes(str));
                stringBuffer.Add(0);
                stringOffsets[str] = offset;
            }
            return offset;
        }

        /// <summary>
        /// Write the type tree in the nested format used by versions 9 and 11.
        /// </summary>
        /// <param name="writer">The writer to use.</param>
        public void WriteNested(AssetsFileWriter writer)
        {
            for (int i = 0; i < Nodes.Count; i++)
            {
                TypeTreeNode node = Nodes[i];
                writer.WriteNullTerminated(node.GetTypeString(StringBufferBytes));
                writer.WriteNullTerminated(node.GetNameString(StringBufferBytes));
                writer.Write(node.ByteSize);
                writer.Write(node.Index);
                writer.Write((int)node.TypeFlags);
                writer.Write((int)node.Version);
                writer.Write(node.MetaFlags);
                writer.Write(GetNestedChildCount(i));
            }
        }

        /// <summary>
        /// Get the size of this type tree in the nested format used by versions 9 and 11.
        /// </summary>
        public long GetNestedSize()
        {
            long size = 0;
            for (int i = 0; i < Nodes.Count; i++)
            {
                TypeTreeNode node = Nodes[i];
                size += Encoding.UTF8.GetByteCount(node.GetTypeString(StringBufferBytes)) + 1;
                size += Encoding.UTF8.GetByteCount(node.GetNameString(StringBufferBytes)) + 1;
                size += 24;
            }
            return size;
        }

        private int GetNestedChildCount(int index)
        {
            int level = Nodes[index].Level;
            int childCount = 0;
            for (int i = index + 1; i < Nodes.Count; i++)
            {
                int childLevel = Nodes[i].Level;
                if (childLevel <= level)
                    break;
                if (childLevel == level + 1)
                    childCount++;
            }
            return childCount;
        }
    }
}
