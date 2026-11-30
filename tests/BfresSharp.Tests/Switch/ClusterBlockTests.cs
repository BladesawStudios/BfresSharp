using System.Buffers.Binary;
using System.Numerics;
using BfresSharp.Errors;
using BfresSharp.Model.Geometry;
using BfresSharp.Switch.Clusters;

namespace BfresSharp.Tests.Switch;

/// <summary>A hand-packed cluster block is unpacked into the vertices and triangles that went into it.</summary>
public sealed class ClusterBlockTests
{
    private const ClusterAttributes Stored = ClusterAttributes.Position | ClusterAttributes.Normal | ClusterAttributes.Tangent | ClusterAttributes.Color0 | ClusterAttributes.Uv0;

    // One triangle in one cluster. Its corners sit 0, 2 and 3 steps along X, Y and Z from a corner 10 steps along X; the red channel varies and the others are stated once.
    private static ClusterMesh Triangle(ClusterAttributes attributes = Stored)
    {
        const int Records = 0x54, Stride = 48, VertexBits = 6 + 12 + 17 + 8 + 16;
        byte[] data = new byte[Records + Stride + 24];
        Span<byte> bytes = data;
        BinaryPrimitives.WriteSingleLittleEndian(bytes, 1f);
        BinaryPrimitives.WriteSingleLittleEndian(bytes[0x0C..], 0.5f);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[0x10..], (uint)attributes);
        for (int level = 0; level < 16; level++) BinaryPrimitives.WriteUInt32LittleEndian(bytes[(0x14 + level * 4)..], 1);

        Span<byte> record = bytes[Records..];
        BinaryPrimitives.WriteUInt64LittleEndian(record, 10);
        BinaryPrimitives.WriteUInt64LittleEndian(record[8..], (3UL << 42) | (3UL << 21) | 3);
        (record[0x12], record[0x13]) = (1, 3);
        BinaryPrimitives.WriteUInt32LittleEndian(record[0x14..], Stride << 4);
        BinaryPrimitives.WriteUInt32LittleEndian(record[0x18..], VertexBits);
        BinaryPrimitives.WriteUInt32LittleEndian(record[0x1C..], 2);
        // Texture coordinates: offsets -256 and 256, eight bits each, in steps of 1/4096.
        BinaryPrimitives.WriteInt16LittleEndian(record[32..], -256);
        BinaryPrimitives.WriteInt16LittleEndian(record[34..], 256);
        BinaryPrimitives.WriteUInt32LittleEndian(record[36..], 0x77004004);
        // Colour: green, blue and alpha are constant, and all four fit a byte.
        BinaryPrimitives.WriteUInt32LittleEndian(record[40..], 0xFE);
        BinaryPrimitives.WriteUInt32LittleEndian(record[44..], 0xFF336600);

        int bit = (Records + Stride) * 8;
        void Put(uint value, int width)
        {
            for (int i = 0; i < width; i++, bit++) data[bit / 8] |= (byte)(((value >> i) & 1) << (bit % 8));
        }

        uint[][] corners = [[0, 0, 0], [2, 0, 0], [0, 3, 1]];
        for (uint v = 0; v < 3; v++)
        {
            foreach (uint step in corners[v]) Put(step, 2);
            // A normal along Z and a tangent along Y, its bitangent turned over.
            Put(31, 6); Put(31, 6);
            Put(1, 1); Put(124, 8); Put(248, 8);
            Put(v * 51, 8);
            Put(v, 8); Put(v * 2, 8);
        }

        foreach (uint corner in new uint[] { 0, 1, 2 }) Put(corner, 2);
        byte[] header = new byte[ClusterMesh.HeaderLength];
        header[ClusterMesh.CountIndex] = 1;
        return new ClusterMesh { Header = header, Data = data };
    }

    [Fact]
    public void EachFieldOfAVertexIsUnpacked()
    {
        ClusterBlock block = ClusterBlock.Read(Triangle());
        Assert.Equal((1, 1), (block.LevelCount, block.TriangleCount(0)));
        Assert.Equal(Stored, block.Attributes);
        ClusterGeometry geometry = block.Decode();
        Assert.Equal([0u, 1u, 2u], geometry.Indices);
        Assert.Equal([new Vector3(6, 0, 0), new Vector3(7, 0, 0), new Vector3(6, 1.5f, 0.5f)], geometry.Positions);
        Assert.All(geometry.Normals!, normal => Assert.Equal(Vector3.UnitZ, normal));
        Assert.All(geometry.Tangents!, tangent => Assert.Equal(new Vector4(0, 1, 0, -1), tangent));
        Assert.Equal(new Vector2(-255 / 4096f, 258 / 4096f), geometry.Uv0![1]);
        Assert.Equal(new Vector4(102 / 255f, 0x66 / 255f, 0x33 / 255f, 1f), geometry.Color0![2]);
        Assert.Null(geometry.Uv1);
        Assert.Null(geometry.Bake);
        Assert.Null(geometry.Color1);
    }

    [Fact]
    public void AnUnknownAttributeIsRefused() => Assert.Throws<BfresFormatException>(() => ClusterBlock.Read(Triangle(Stored | (ClusterAttributes)0x80000000)));

    [Fact]
    public void ABlockCutShortIsRefused()
    {
        ClusterMesh mesh = Triangle();
        mesh.Data = mesh.Data[..140];
        Assert.Throws<BfresFormatException>(() => ClusterBlock.Read(mesh).Decode());
    }

    [Fact]
    public void ABlockWithNoRoomForARecordIsRefused() => Assert.Throws<BfresFormatException>(() => ClusterBlock.Read(new ClusterMesh { Header = Triangle().Header, Data = new byte[16] }));
}
