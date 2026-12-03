using System.Runtime.InteropServices;
using BfresSharp.Container;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;

namespace BfresSharp.Switch.Models;

/// <summary>Places the index and vertex data of a file's models in the buffer data section.</summary>
/// <remarks>
/// Index data of every mesh comes first, then the cluster blocks of shapes that have them, each padded to 8 bytes (256 in Switch 2 files), then the streams of every vertex buffer, each aligned
/// to the buffer's GPU alignment. Offsets are relative to the start of the section, which is page aligned in the file.
/// The same layout gives the offsets of a MeshCodec model, whose mesh section holds the data in this order, and
/// <see cref="MatchesSource"/> says whether data read from such a section is still where the layout puts it.
/// </remarks>
public sealed class SwitchBufferLayout
{
    public const int PageSize = 0x1000;
    private const int Switch2FaceAlignment = 0x100;
    private const int ClusterAlignment = 0x100;
    private readonly Dictionary<Mesh, uint> _faces = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ClusterMesh, uint> _clusters = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<VertexBuffer, uint> _streams = new(ReferenceEqualityComparer.Instance);

    public SwitchBufferLayout(ResFile file)
    {
        long position = 0;
        int faceAlignment = file.Platform == BfresPlatform.Switch2 ? Switch2FaceAlignment : 8;
        foreach (Mesh mesh in file.Models.Values.SelectMany(model => model.Shapes.Values).SelectMany(shape => shape.Meshes))
        {
            position = Align(position, faceAlignment);
            _faces[mesh] = (uint)position;
            position += mesh.IndexData.Length;
        }

        IndexSize = Align(position, faceAlignment);
        foreach (ClusterMesh cluster in file.Models.Values.SelectMany(model => model.Shapes.Values).Select(shape => shape.Cluster).OfType<ClusterMesh>())
        {
            position = Align(Math.Max(position, IndexSize), ClusterAlignment);
            _clusters[cluster] = (uint)position;
            position += cluster.Data.Length;
        }

        if (_clusters.Count > 0) IndexSize = Align(position, faceAlignment);
        position = IndexSize;
        foreach (VertexBuffer buffer in file.Models.Values.SelectMany(model => model.VertexBuffers).Where(buffer => !buffer.IsBlank))
        {
            _streams[buffer] = (uint)Align(position, buffer.GpuBufferAlignment);
            foreach (VertexStream stream in buffer.Streams)
            {
                position = Align(position, buffer.GpuBufferAlignment) + stream.Data.Length;
            }
        }

        TotalSize = Align(position, PageSize);
        SplitAt = _streams.Count > 0 ? _streams.Values.Min() : IndexSize;
        Models = file.Models;
    }

    // A layout that places nothing, for a file whose buffer data is stored elsewhere.
    public static SwitchBufferLayout Empty(BfresPlatform platform) => new(new ResFile { Platform = platform });

    public ResDict<ResModel> Models { get; }

    public long IndexSize { get; }

    public long TotalSize { get; }

    // Where the vertex data starts, which is where the relocation table's index data section ends.
    public long SplitAt { get; }

    public bool IsEmpty => TotalSize == 0;

    public uint FaceOffset(Mesh mesh) => _faces[mesh];

    public uint StreamOffset(VertexBuffer buffer) => _streams.GetValueOrDefault(buffer);

    public uint ClusterOffset(ClusterMesh cluster) => _clusters[cluster];

    // Whether the section holds cluster data, which files keep apart from index and vertex data.
    public bool HasClusters => _clusters.Count > 0;

    // The index data and then the streams, as they are laid out in the section.
    public void BuildInto(Span<byte> bytes)
    {
        foreach ((ReadOnlyMemory<byte> data, long offset) in Placements()) data.Span.CopyTo(bytes[(int)offset..]);
    }

    // Whether every index and vertex stream is still a slice of one source buffer, at the offset this layout gives it.
    // A file whose buffers stay in a MeshCodec mesh section needs this, since the section keeps the data as it was read.
    public bool MatchesSource()
    {
        byte[]? source = null;
        long start = 0;
        foreach ((ReadOnlyMemory<byte> data, long offset) in Placements())
        {
            if (data.IsEmpty) continue;
            if (!MemoryMarshal.TryGetArray(data, out ArraySegment<byte> slice) || slice.Array is null) return false;
            if (source is null) (source, start) = (slice.Array, slice.Offset - offset);
            else if (!ReferenceEquals(slice.Array, source) || slice.Offset - offset != start) return false;
        }

        return true;
    }

    // Each piece of data and where it goes: index data, cluster blocks, then each stream of each vertex buffer.
    private IEnumerable<(ReadOnlyMemory<byte> Data, long Offset)> Placements()
    {
        foreach ((Mesh mesh, uint offset) in _faces) yield return (mesh.IndexData, offset);
        foreach ((ClusterMesh cluster, uint offset) in _clusters) yield return (cluster.Data, offset);
        foreach (VertexBuffer buffer in Models.Values.SelectMany(model => model.VertexBuffers).Where(buffer => !buffer.IsBlank))
        {
            long position = _streams[buffer];
            foreach (VertexStream stream in buffer.Streams)
            {
                position = Align(position, buffer.GpuBufferAlignment);
                yield return (stream.Data, position);
                position += stream.Data.Length;
            }
        }
    }

    private static long Align(long value, int alignment) => alignment <= 1 ? value : (value + alignment - 1) / alignment * alignment;
}
