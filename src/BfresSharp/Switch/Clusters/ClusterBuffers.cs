using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BfresSharp.Gx2;
using BfresSharp.Model.Geometry;

namespace BfresSharp.Switch.Clusters;

/// <summary>The vertex buffer and mesh a clustered shape unpacks to.</summary>
/// <remarks>
/// The full level of the cluster block is unpacked into one stream of little-endian floats for each attribute it stores, under
/// the names a material asks for, with one mesh of 32-bit indices, so that the shape can be read and drawn like any other.
/// Nothing is put in the model: the shape keeps its block. A block that cannot be read throws
/// <see cref="Errors.BfresFormatException"/>.
/// </remarks>
public static class ClusterBuffers
{
    public static (VertexBuffer Buffer, Mesh Mesh) Unpack(ClusterMesh cluster)
    {
        ClusterGeometry geometry = ClusterBlock.Read(cluster).Decode();
        VertexBuffer buffer = new() { VertexCount = (uint)geometry.Positions.Length };
        Add(buffer, "_p0", GX2AttribFormat.Format_32_32_32_Single, geometry.Positions);
        Add(buffer, "_n0", GX2AttribFormat.Format_32_32_32_Single, geometry.Normals);
        Add(buffer, "_t0", GX2AttribFormat.Format_32_32_32_32_Single, geometry.Tangents);
        Add(buffer, "_c0", GX2AttribFormat.Format_32_32_32_32_Single, geometry.Color0);
        Add(buffer, "_c1", GX2AttribFormat.Format_32_32_32_32_Single, geometry.Color1);
        Add(buffer, "_u0", GX2AttribFormat.Format_32_32_Single, geometry.Uv0);
        Add(buffer, "_u1", GX2AttribFormat.Format_32_32_Single, geometry.Uv1);
        Add(buffer, "bake", GX2AttribFormat.Format_32_32_Single, geometry.Bake);
        Mesh mesh = new() { IndexFormat = IndexFormat.UInt32, IndexData = MemoryMarshal.AsBytes(geometry.Indices.AsSpan()).ToArray() };
        mesh.SubMeshes.Add(new SubMesh(0, (uint)geometry.Indices.Length));
        return (buffer, mesh);
    }

    // The vectors are laid out as their floats, which is the layout of the format named.
    private static void Add<T>(VertexBuffer buffer, string name, GX2AttribFormat format, T[]? values) where T : unmanaged
    {
        if (values is null) return;
        buffer.Attributes.Add(name, new VertexAttrib { Name = name, Format = format, BufferIndex = (ushort)buffer.Streams.Count });
        buffer.Streams.Add(new VertexStream { Stride = (ushort)Unsafe.SizeOf<T>(), Data = MemoryMarshal.AsBytes(values.AsSpan()).ToArray() });
    }
}
