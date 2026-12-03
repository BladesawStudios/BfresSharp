using System.Buffers.Binary;
using BfresSharp.Container;
using BfresSharp.Errors;
using BfresSharp.Gx2;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Model.Skeleton;
using BfresSharp.Tests.Corpus;
using McSharp;
using Xunit.Abstractions;

namespace BfresSharp.Tests.Switch;

/// <summary>A file whose buffers are in a MeshCodec mesh section is written as the body of a package, without them.</summary>
/// <remarks>
/// The body is put back together the way the mesh codec decodes a package: the file, its memory pool with the size
/// header in front, then the index data and the vertex streams where the buffer offsets point.
/// </remarks>
public sealed class MeshSectionWriteTests(ITestOutputHelper output)
{
    private const int MemoryPool = 0x88 + 0x20;
    private const int BufferInfo = 0x90 + 0x20;
    private const int PoolSize = 0x120;

    private static ResFile Build()
    {
        var file = new ResFile
        {
            Name = "synthetic",
            Platform = BfresPlatform.Switch,
            Version = new BfresVersion(BfresPlatform.Switch, 0x00090000),
            Alignment = 0x0C,
            TargetAddressSize = 0x40,
        };
        var model = new ResModel { Name = "m" };
        model.Skeleton.Bones.Add("root", new Bone { Name = "root" });
        var buffer = new VertexBuffer { VertexCount = 3 };
        buffer.Attributes.Add("_p0", new VertexAttrib { Name = "_p0", Format = GX2AttribFormat.Format_32_32_32_Single, Offset = 0, BufferIndex = 0 });
        buffer.Streams.Add(new VertexStream { Stride = 12, Data = Enumerable.Range(1, 36).Select(value => (byte)value).ToArray() });
        model.VertexBuffers.Add(buffer);
        foreach ((string name, byte first) in new[] { ("a", (byte)0), ("b", (byte)2) })
        {
            var mesh = new Mesh { PrimitiveType = GX2PrimitiveType.Triangles, IndexFormat = IndexFormat.UInt16, IndexData = new byte[] { first, 0, 1, 0, 2, 0 } };
            model.Shapes.Add(name, new Shape { Name = name, Meshes = [mesh] });
        }

        model.Materials.Add("mat", new BfresSharp.Model.Material.Material { Name = "mat" });
        file.Models.Add("m", model);
        file.ExternalFiles.Add("LoadAttachAnim.flag", new ExternalFile { Data = ReadOnlyMemory<byte>.Empty });
        return file;
    }

    // The file and the buffer data its header points at, as the mesh codec lays them out after decoding a package.
    private static byte[] Decoded(byte[] body, ReadOnlySpan<byte> buffers)
    {
        uint fileSize = BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(0x1C));
        int header = (int)((fileSize + 7) & ~7u);
        int start = (header + PoolSize + 7) & ~7;
        byte[] decoded = new byte[start + buffers.Length];
        body.CopyTo(decoded, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(decoded.AsSpan(header), (uint)start);
        BinaryPrimitives.WriteUInt32LittleEndian(decoded.AsSpan(header + 4), (uint)decoded.Length);
        buffers.CopyTo(decoded.AsSpan(start));
        return decoded;
    }

    [Fact]
    public void TheBodyLeavesTheBuffersOutAndPointsIntoTheMeshSection()
    {
        byte[] whole = BfresFile.Write(Build());
        long info = (long)BinaryPrimitives.ReadUInt64LittleEndian(whole.AsSpan(BufferInfo));
        int bufferStart = (int)BinaryPrimitives.ReadUInt64LittleEndian(whole.AsSpan((int)info + 8));
        int bufferSize = (int)BinaryPrimitives.ReadUInt32LittleEndian(whole.AsSpan((int)info + 4));

        ResFile read = BfresFile.Read(whole);
        read.ExternalFlags |= ResFile.MeshSectionFlag;
        byte[] body = BfresFile.Write(read);

        Assert.True(body.Length < bufferStart);
        Assert.Equal(0UL, BinaryPrimitives.ReadUInt64LittleEndian(body.AsSpan(MemoryPool)));
        Assert.Equal(0UL, BinaryPrimitives.ReadUInt64LittleEndian(body.AsSpan(BufferInfo)));

        ResModel model = BfresFile.Read(Decoded(body, whole.AsSpan(bufferStart, bufferSize))).Models["m"];
        Assert.Equal(new byte[] { 2, 0, 1, 0, 2, 0 }, model.Shapes["b"].Meshes[0].IndexData.ToArray());
        Assert.Equal(Enumerable.Range(1, 36).Select(value => (byte)value), model.VertexBuffers[0].Streams[0].Data.ToArray());
        Assert.True(BfresFile.Read(body).ExternalFiles.ContainsKey("LoadAttachAnim.flag"));
    }

    [Fact]
    public void EditedGeometryIsRefusedSinceTheMeshSectionStillHoldsTheOld()
    {
        ResFile read = BfresFile.Read(BfresFile.Write(Build()));
        read.ExternalFlags |= ResFile.MeshSectionFlag;
        read.Models["m"].Shapes["a"].Meshes[0].IndexData = new byte[] { 1, 0, 1, 0, 2, 0 };

        Assert.Throws<BfresUnsupportedException>(() => BfresFile.Write(read));
        read.ExternalFlags &= unchecked((byte)~ResFile.MeshSectionFlag);
        Assert.Equal(new byte[] { 1, 0, 1, 0, 2, 0 }, BfresFile.Read(BfresFile.Write(read)).Models["m"].Shapes["a"].Meshes[0].IndexData.ToArray());
    }

    [CorpusFact]
    public void MeshCodecModelsWriteBackIntoTheirPackagesMeshSection()
    {
        int identical = 0, sameGeometry = 0, refused = 0;
        var failures = new List<string>();
        foreach (string folder in GameFiles.Folders)
        {
            foreach ((string name, byte[] package) in GameFiles.BfresFiles(folder))
            {
                if (!BfresFile.IsPackage(package) || McEncoder.FindFmshOffset(package) < 0) continue;
                byte[] decoded = MeshCodec.DecompressMc(package)!;
                ResFile file = BfresFile.Read(decoded);
                byte[] body;
                try
                {
                    body = BfresFile.Write(file);
                }
                catch (BfresUnsupportedException)
                {
                    refused++;
                    continue;
                }

                int size = (int)BinaryPrimitives.ReadUInt32LittleEndian(decoded.AsSpan(0x1C));
                if (body.AsSpan().SequenceEqual(decoded.AsSpan(0, size))) identical++;
                if (SameGeometry(file, BfresFile.Read(McEncoder.Repack(package, body)))) sameGeometry++;
                else if (failures.Count < 10) failures.Add(name);
            }
        }

        output.WriteLine($"identical bodies {identical}, same geometry after repacking {sameGeometry}, refused {refused}");
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static bool SameGeometry(ResFile expected, ResFile actual)
    {
        IEnumerable<ReadOnlyMemory<byte>> Data(ResFile file) => file.Models.Values.SelectMany(model =>
            model.Shapes.Values.SelectMany(shape => shape.Meshes).Select(mesh => mesh.IndexData)
                .Concat(model.VertexBuffers.SelectMany(buffer => buffer.Streams).Select(stream => stream.Data)));
        return Data(expected).Count() == Data(actual).Count() && Data(expected).Zip(Data(actual)).All(pair => pair.First.Span.SequenceEqual(pair.Second.Span));
    }
}
