using System.Buffers.Binary;
using System.Numerics;
using BfresSharp.Gx2;
using BfresSharp.Model.Geometry;
using BfresSharp.Switch.Clusters;

namespace BfresSharp.Tests.Switch;

/// <summary>A hand-packed cluster block unpacks to the stream and the mesh a renderer draws.</summary>
/// <remarks>The block holds one triangle of three positions, packed in two bits an axis.</remarks>
public sealed class ClusterBuffersTests
{
    private static ClusterMesh Triangle()
    {
        const int Records = 0x54, Stride = 32, VertexBits = 6;
        byte[] data = new byte[Records + Stride + 8];
        Span<byte> bytes = data;
        BinaryPrimitives.WriteSingleLittleEndian(bytes[0x0C..], 0.5f);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[0x10..], 1);
        for (int level = 0; level < 16; level++) BinaryPrimitives.WriteUInt32LittleEndian(bytes[(0x14 + level * 4)..], 1);

        Span<byte> record = bytes[Records..];
        BinaryPrimitives.WriteUInt64LittleEndian(record[8..], (3UL << 42) | (3UL << 21) | 3);
        (record[0x12], record[0x13]) = (1, 3);
        BinaryPrimitives.WriteUInt32LittleEndian(record[0x14..], Stride << 4);
        BinaryPrimitives.WriteUInt32LittleEndian(record[0x18..], VertexBits);

        // Corners at the origin, two steps along X and two along Y, then the triangle over them in two bits a corner.
        int bit = (Records + Stride) * 8;
        void Put(uint value, int width)
        {
            for (int i = 0; i < width; i++, bit++) data[bit / 8] |= (byte)(((value >> i) & 1) << (bit % 8));
        }

        foreach (uint step in new uint[] { 0, 0, 0, 2, 0, 0, 0, 2, 0, }) Put(step, 2);
        foreach (uint corner in new uint[] { 0, 1, 2 }) Put(corner, 2);
        byte[] header = new byte[ClusterMesh.HeaderLength];
        header[ClusterMesh.CountIndex] = 1;
        return new ClusterMesh { Header = header, Data = data };
    }

    [Fact]
    public void TheBlockBecomesAStreamForEachAttributeAndOneMesh()
    {
        (VertexBuffer buffer, Mesh mesh) = ClusterBuffers.Unpack(Triangle());
        Assert.Equal(3u, buffer.VertexCount);
        Assert.Equal(["_p0"], buffer.Attributes.Keys);
        Assert.Equal(GX2AttribFormat.Format_32_32_32_Single, buffer.Attributes["_p0"].Format);
        Assert.Equal(12, buffer.Streams[0].Stride);
        Assert.Equal(new Vector3(1, 0, 0), System.Runtime.InteropServices.MemoryMarshal.Read<Vector3>(buffer.Streams[0].Data.Span[12..]));
        Assert.Equal((IndexFormat.UInt32, 3), (mesh.IndexFormat, mesh.IndexCount));
        Assert.Equal([new SubMesh(0, 3)], mesh.SubMeshes);
    }
}
