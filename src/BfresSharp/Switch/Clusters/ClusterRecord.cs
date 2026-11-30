using System.Buffers.Binary;
using System.Numerics;
using BfresSharp.Errors;

namespace BfresSharp.Switch.Clusters;

/// <summary>The record of one cluster: how many vertices and triangles it has, how wide each of their fields is, and where they are packed.</summary>
/// <remarks>
/// A vertex is a run of bit fields: its position in steps from the cluster's corner, its normal and, where the cluster has one, its tangent as two octahedral numbers each, its colours and then its
/// texture coordinates. The triangles follow the vertices, each corner a number just wide enough for the cluster's last vertex. After the record's first thirty-two bytes, eight describe each set of
/// texture coordinates and then each colour.
/// </remarks>
internal readonly struct ClusterRecord
{
    public const int BaseSize = 32, AttributeSize = 8;

    private const int PositionBits = 21, NormalBits = 6, TangentBits = 8, TangentStored = 2;

    private const ClusterAttributes Textures = ClusterAttributes.Uv0 | ClusterAttributes.Uv1 | ClusterAttributes.Bake;

    private static readonly ClusterAttributes[] TextureSets = [ClusterAttributes.Uv0, ClusterAttributes.Uv1, ClusterAttributes.Bake];
    private static readonly ClusterAttributes[] ColorSets = [ClusterAttributes.Color0, ClusterAttributes.Color1];

    private readonly int _at, _data, _stride, _normalBits;
    private readonly bool _tangent;
    private readonly ulong _corner, _extent;

    private ClusterRecord(ReadOnlySpan<byte> block, int at, int records, ClusterAttributes attributes)
    {
        _at = at;
        _corner = BinaryPrimitives.ReadUInt64LittleEndian(block[at..]);
        _extent = BinaryPrimitives.ReadUInt64LittleEndian(block[(at + 8)..]);
        Triangles = block[at + 0x12];
        Vertices = block[at + 0x13];
        uint place = BinaryPrimitives.ReadUInt32LittleEndian(block[(at + 0x14)..]);
        _normalBits = NormalBits + (int)(place & 15);
        _data = records + (int)(place >> 4);
        _stride = (int)(BinaryPrimitives.ReadUInt32LittleEndian(block[(at + 0x18)..]) & 0x1FF);
        _tangent = BinaryPrimitives.ReadUInt32LittleEndian(block[(at + 0x1C)..]) == TangentStored;
        if (_tangent != ((attributes & ClusterAttributes.Tangent) != 0)) throw new BfresFormatException("A cluster disagrees with its block about tangents", at);
    }

    public int Triangles { get; }

    public int Vertices { get; }

    private int IndexBits => Math.Max(1, BitOperations.Log2((uint)Math.Max(1, Vertices - 1)) + 1);

    // How many of the attributes have eight describing bytes in each record.
    public static int Packed(ClusterAttributes attributes) => TextureSets.Concat(ColorSets).Count(set => (attributes & set) != 0);

    public static ClusterRecord Read(ReadOnlySpan<byte> block, int at, int records, ClusterAttributes attributes) => new(block, at, records, attributes);

    // Writes the cluster's vertices from the one given on, and its triangles as numbers of those vertices.
    public void Unpack(ReadOnlySpan<byte> block, ClusterBlock owner, ClusterVertices into, int first, Span<uint> indices)
    {
        long end = _data * 8L + (long)Vertices * _stride + (long)Triangles * 3 * IndexBits;
        if (Vertices == 0 || end > block.Length * 8L) throw new BfresFormatException("A cluster's data does not fit in its block", _at);
        for (int v = 0; v < Vertices; v++)
        {
            ClusterBits bits = new(block, _data * 8L + (long)v * _stride);
            into.Positions[first + v] = Position(ref bits, owner);
            Vector3 normal = (owner.Attributes & ClusterAttributes.Normal) != 0 ? Direction(ref bits, _normalBits) : default;
            if (into.Normals is { } normals) normals[first + v] = normal;
            if (_tangent)
            {
                float sign = bits.Next(1) == 0 ? 1f : -1f;
                into.Tangents![first + v] = new Vector4(Direction(ref bits, TangentBits), sign);
            }

            // The record describes the texture coordinates first, and a vertex packs its colours first.
            int coordinates = _at + BaseSize, colors = coordinates + AttributeSize * Packed(owner.Attributes & Textures);
            foreach (ClusterAttributes set in ColorSets)
                if ((owner.Attributes & set) != 0) { into.Color(set)[first + v] = Color(ref bits, block[colors..]); colors += AttributeSize; }
            foreach (ClusterAttributes set in TextureSets)
                if ((owner.Attributes & set) != 0) { into.Texture(set)[first + v] = Coordinates(ref bits, block[coordinates..]); coordinates += AttributeSize; }

            if (bits.Position != _data * 8L + (long)(v + 1) * _stride) throw new BfresFormatException("A cluster's fields do not add up to its vertex size", _at);
        }

        ClusterBits corners = new(block, _data * 8L + (long)Vertices * _stride);
        for (int i = 0; i < indices.Length; i++)
        {
            uint corner = corners.Next(IndexBits);
            if (corner >= Vertices) throw new BfresFormatException("A cluster's triangle names a vertex it does not have", _at);
            indices[i] = (uint)first + corner;
        }
    }

    private Vector3 Position(ref ClusterBits bits, ClusterBlock owner)
    {
        Span<float> at = stackalloc float[3];
        Span<float> origin = [owner.Origin.X, owner.Origin.Y, owner.Origin.Z];
        for (int axis = 0; axis < 3; axis++)
        {
            const uint Mask = (1u << PositionBits) - 1;
            uint corner = (uint)(_corner >> (axis * PositionBits)) & Mask, extent = (uint)(_extent >> (axis * PositionBits)) & Mask;
            uint steps = corner + bits.Next(32 - BitOperations.LeadingZeroCount(extent));
            at[axis] = (float)(steps * (double)owner.Step + origin[axis]);
        }

        return new Vector3(at[0], at[1], at[2]);
    }

    // A unit vector from two numbers that give its place on an octahedron unfolded into a square. At six bits 31 of their steps make a unit, and each further bit halves the step.
    private static Vector3 Direction(ref ClusterBits bits, int width)
    {
        float unit = 31 << (width - NormalBits);
        float x = bits.Next(width) / unit - 1f, y = bits.Next(width) / unit - 1f;
        float z = 1f - MathF.Abs(x) - MathF.Abs(y), under = MathF.Max(-z, 0f);
        Vector3 direction = new(x >= 0f ? x - under : x + under, y >= 0f ? y - under : y + under, z);
        return Vector3.Normalize(direction);
    }

    // Each coordinate is a whole number added to a signed one the cluster states, then scaled by a power of two.
    private static Vector2 Coordinates(ref ClusterBits bits, ReadOnlySpan<byte> described)
    {
        short u = BinaryPrimitives.ReadInt16LittleEndian(described), v = BinaryPrimitives.ReadInt16LittleEndian(described[2..]);
        uint form = BinaryPrimitives.ReadUInt32LittleEndian(described[4..]);
        int across = (int)((form >> 24) & 15) + 1, down = (int)(form >> 28) + 1;
        float x = (u + (long)bits.Next(across)) * MathF.ScaleB(1f, (int)(form & 15) - 16);
        float y = (v + (long)bits.Next(down)) * MathF.ScaleB(1f, (int)((form >> 12) & 15) - 16);
        return new Vector2(x, y);
    }

    // A channel that is the same all over the cluster is stated as a byte. The others are packed as bytes where the cluster says all four fit one, and as floats otherwise.
    private static Vector4 Color(ref ClusterBits bits, ReadOnlySpan<byte> described)
    {
        uint form = BinaryPrimitives.ReadUInt32LittleEndian(described);
        bool bytes = ((form >> 4) & 15) == 15;
        Span<float> channels = stackalloc float[4];
        for (int c = 0; c < 4; c++)
            channels[c] = ((form >> c) & 1) != 0 ? described[4 + c] / 255f : bytes ? bits.Next(8) / 255f : BitConverter.UInt32BitsToSingle(bits.Next(32));
        return new Vector4(channels[0], channels[1], channels[2], channels[3]);
    }
}
