using System.Buffers.Binary;
using System.Numerics;
using BfresSharp.Errors;
using BfresSharp.Model.Geometry;

namespace BfresSharp.Switch.Clusters;

/// <summary>The data of a clustered shape, read as the clusters it holds and unpacked a level of detail at a time.</summary>
/// <remarks>
/// The block starts with the point positions are measured from, the length of one position step, the attribute word and, for each of sixteen levels, the number of clusters up to and including it. A
/// record for every cluster follows, level after level with the full one first, and then the packed vertices and triangles the records point at.
/// </remarks>
public sealed class ClusterBlock
{
    private const int LevelsAt = 0x14, RecordsAt = 0x54, MostLevels = 16;

    private const ClusterAttributes Known = ClusterAttributes.Position | ClusterAttributes.Normal | ClusterAttributes.Tangent | ClusterAttributes.Color0 | ClusterAttributes.Color1
        | ClusterAttributes.Uv0 | ClusterAttributes.Uv1 | ClusterAttributes.Bake;

    private readonly byte[] _data;
    private readonly int[] _upTo;
    private readonly int _stride;

    private ClusterBlock(byte[] data, int[] upTo, int stride, Vector3 origin, float step, ClusterAttributes attributes) =>
        (_data, _upTo, _stride, Origin, Step, Attributes) = (data, upTo, stride, origin, step, attributes);

    public Vector3 Origin { get; }

    public float Step { get; }

    public ClusterAttributes Attributes { get; }

    public int LevelCount => _upTo.Length;

    public static ClusterBlock Read(ClusterMesh mesh)
    {
        byte[] data = mesh.Data;
        int levels = mesh.Header.Length > ClusterMesh.CountIndex ? mesh.Header[ClusterMesh.CountIndex] : 0;
        if (levels is < 1 or > MostLevels) throw new BfresFormatException($"A clustered shape states {levels} levels of detail");
        if (data.Length < RecordsAt + ClusterRecord.BaseSize) throw new BfresFormatException("A cluster block is too short to hold a cluster");

        var attributes = (ClusterAttributes)U32(data, 0x10);
        if ((attributes & ~Known) != 0 || (attributes & ClusterAttributes.Position) == 0) throw new BfresFormatException($"A cluster block states the attributes 0x{(uint)attributes:X}, which are not known", 0x10);
        int[] upTo = new int[levels];
        for (int level = 0, before = 0; level < levels; level++)
        {
            uint count = U32(data, LevelsAt + level * 4);
            if (count < before || count > (data.Length - RecordsAt) / ClusterRecord.BaseSize) throw new BfresFormatException("A cluster block's levels do not add up", LevelsAt + level * 4);
            upTo[level] = before = (int)count;
        }

        int stride = ClusterRecord.BaseSize + ClusterRecord.AttributeSize * ClusterRecord.Packed(attributes);
        if (upTo[^1] == 0 || RecordsAt + (long)upTo[^1] * stride > data.Length) throw new BfresFormatException("A cluster block's records do not fit in it", LevelsAt);
        Vector3 origin = new(F32(data, 0), F32(data, 4), F32(data, 8));
        return new ClusterBlock(data, upTo, stride, origin, F32(data, 0x0C), attributes);
    }

    public int TriangleCount(int level) => Records(level).Sum(record => record.Triangles);

    public ClusterGeometry Decode(int level = 0)
    {
        ClusterRecord[] records = [.. Records(level)];
        var vertices = new ClusterVertices(records.Sum(record => record.Vertices), Attributes);
        uint[] indices = new uint[records.Sum(record => record.Triangles) * 3];
        int vertex = 0, index = 0;
        foreach (ClusterRecord record in records)
        {
            record.Unpack(_data, this, vertices, vertex, indices.AsSpan(index, record.Triangles * 3));
            vertex += record.Vertices;
            index += record.Triangles * 3;
        }

        return vertices.Geometry(indices);
    }

    private IEnumerable<ClusterRecord> Records(int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(level, LevelCount);
        for (int i = level == 0 ? 0 : _upTo[level - 1]; i < _upTo[level]; i++)
            yield return ClusterRecord.Read(_data, RecordsAt + i * _stride, RecordsAt, Attributes);
    }

    private static uint U32(byte[] data, int at) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at));

    private static float F32(byte[] data, int at) => BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(at));
}
