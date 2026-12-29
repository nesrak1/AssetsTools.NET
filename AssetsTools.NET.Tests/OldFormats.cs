using NUnit.Framework;
using System.IO;
using System.Linq;

namespace AssetsTools.NET.Tests
{
    public class OldFormatTests
    {
        private const int TEXT_ASSET = 49;

        // writes one TextAsset type tree in the nested format of versions 9 and 11
        private static void WriteNestedTextAssetTree(AssetsFileWriter w)
        {
            void Node(string type, string name, int size, int index, int isArray, int metaFlag, int childCount)
            {
                w.WriteNullTerminated(type);
                w.WriteNullTerminated(name);
                w.Write(size);
                w.Write(index);
                w.Write(isArray);
                w.Write(1); // version
                w.Write(metaFlag);
                w.Write(childCount);
            }

            Node("TextAsset", "Base", -1, 0, 0, 0x8000, 3);
            Node("string", "m_Name", -1, 1, 0, 0x8000, 1);
            Node("Array", "Array", -1, 2, 1, 0x4000, 2);
            Node("int", "size", 4, 3, 0, 0, 0);
            Node("char", "data", 1, 4, 0, 0, 0);
            Node("string", "m_Script", -1, 5, 0, 0x8000, 1);
            Node("Array", "Array", -1, 6, 1, 0x4000, 2);
            Node("int", "size", 4, 7, 0, 0, 0);
            Node("char", "data", 1, 8, 0, 0, 0);
            Node("string", "m_PathName", -1, 9, 0, 0x8000, 1);
            Node("Array", "Array", -1, 10, 1, 0x4000, 2);
            Node("int", "size", 4, 11, 0, 0, 0);
            Node("char", "data", 1, 12, 0, 0, 0);
        }

        // builds metadata for a version 9 or 11 file by hand
        private static byte[] BuildMetadata(uint version, bool bigId, bool withTypeTree)
        {
            MemoryStream ms = new MemoryStream();
            AssetsFileWriter w = new AssetsFileWriter(ms);
            w.WriteNullTerminated("4.6.7f1");
            w.Write(5); // target platform

            if (withTypeTree)
            {
                w.Write(1);
                w.Write(TEXT_ASSET);
                WriteNestedTextAssetTree(w);
            }
            else
            {
                w.Write(0);
            }

            w.Write(bigId ? 1 : 0);

            // objects (no alignment before version 14)
            w.Write(2);
            for (int i = 0; i < 2; i++)
            {
                if (bigId)
                    w.Write(0x100000000L + i);
                else
                    w.Write(1 + i);
                w.Write((uint)(i * 32)); // byte offset
                w.Write(28u); // byte size
                w.Write(TEXT_ASSET);
                w.Write((ushort)TEXT_ASSET);
                w.Write(version < 11 ? (ushort)0 : (ushort)0xffff);
            }

            if (version >= 11)
            {
                w.Write(1);
                w.Write(1); // file id
                w.Write(-5); // 32-bit path id
            }

            w.Write(1);
            w.WriteNullTerminated("");
            w.Write(new byte[16]);
            w.Write(0);
            w.WriteNullTerminated("library/unity default resources");

            w.WriteNullTerminated("");
            return ms.ToArray();
        }

        [TestCase(9u, false, false)]
        [TestCase(9u, true, true)]
        [TestCase(11u, false, true)]
        [TestCase(11u, true, false)]
        public void TestOldMetadataReadWrite(uint version, bool bigId, bool withTypeTree)
        {
            byte[] metadataBytes = BuildMetadata(version, bigId, withTypeTree);

            AssetsFileMetadata metadata = new AssetsFileMetadata();
            metadata.Read(new AssetsFileReader(new MemoryStream(metadataBytes)), version);

            Assert.AreEqual("4.6.7f1", metadata.UnityVersion);
            Assert.AreEqual(withTypeTree, metadata.TypeTreeEnabled);
            Assert.AreEqual(bigId, metadata.BigIdEnabled);
            Assert.AreEqual(withTypeTree ? 1 : 0, metadata.TypeTreeTypes.Count);
            Assert.AreEqual(2, metadata.AssetInfos.Count);
            Assert.AreEqual(bigId ? 0x100000001L : 2L, metadata.AssetInfos[1].PathId);
            Assert.AreEqual(32, metadata.AssetInfos[1].ByteOffset);
            Assert.AreEqual(TEXT_ASSET, metadata.AssetInfos[1].TypeId);
            Assert.AreEqual(version >= 11 ? 1 : 0, metadata.ScriptTypes.Count);
            if (version >= 11)
            {
                Assert.AreEqual(1, metadata.ScriptTypes[0].FileId);
                Assert.AreEqual(-5, metadata.ScriptTypes[0].PathId);
            }
            Assert.AreEqual(1, metadata.Externals.Count);
            Assert.AreEqual("Resources/unity default resources", metadata.Externals[0].PathName);

            if (withTypeTree)
            {
                TypeTreeType type = metadata.TypeTreeTypes[0];
                Assert.AreEqual(13, type.Nodes.Count);
                Assert.AreEqual(3, type.Nodes[12].Level);
                Assert.AreEqual("m_PathName", type.Nodes[9].GetNameString(type.StringBufferBytes));
                Assert.IsTrue(type.Nodes[10].TypeFlags.HasFlag(TypeTreeNodeFlags.Array));

                AssetTypeTemplateField template = new AssetTypeTemplateField();
                template.FromTypeTree(type);
                Assert.AreEqual(new[] { "m_Name", "m_Script", "m_PathName" }, template.Children.Select(c => c.Name).ToArray());
                Assert.AreEqual(AssetValueType.String, template.Children[0].ValueType);
            }

            MemoryStream outStream = new MemoryStream();
            metadata.Write(new AssetsFileWriter(outStream), version);
            Assert.AreEqual(metadataBytes, outStream.ToArray());
            Assert.AreEqual(metadataBytes.Length, metadata.GetSize(version));
        }
    }
}
