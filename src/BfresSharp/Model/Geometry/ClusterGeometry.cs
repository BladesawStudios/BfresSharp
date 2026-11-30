using System.Numerics;

namespace BfresSharp.Model.Geometry;

/// <summary>One level of detail of a clustered shape, unpacked: its vertices attribute by attribute and the triangles over them.</summary>
/// <remarks>
/// Every vertex array holds one entry a vertex, cluster by cluster, so a vertex that two clusters share is listed by each. An attribute the shape does not store is null.
/// <see cref="Tangents"/> hold in W the sign of the bitangent, and <see cref="Bake"/> is the set of texture coordinates the files name <c>bake</c>. <see cref="Indices"/> are a triangle list.
/// </remarks>
public sealed class ClusterGeometry
{
    public required Vector3[] Positions { get; init; }

    public Vector3[]? Normals { get; init; }

    public Vector4[]? Tangents { get; init; }

    public Vector2[]? Uv0 { get; init; }

    public Vector2[]? Uv1 { get; init; }

    public Vector2[]? Bake { get; init; }

    public Vector4[]? Color0 { get; init; }

    public Vector4[]? Color1 { get; init; }

    public required uint[] Indices { get; init; }
}
