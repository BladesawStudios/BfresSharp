using System.Numerics;
using BfresSharp.Model.Geometry;

namespace BfresSharp.Switch.Clusters;

/// <summary>The vertex arrays of a level while its clusters are unpacked into them.</summary>
/// <remarks>It has an array for each attribute the block stores and none for the others.</remarks>
internal sealed class ClusterVertices(int count, ClusterAttributes attributes)
{
    public Vector3[] Positions { get; } = new Vector3[count];

    public Vector3[]? Normals { get; } = (attributes & ClusterAttributes.Normal) != 0 ? new Vector3[count] : null;

    public Vector4[]? Tangents { get; } = (attributes & ClusterAttributes.Tangent) != 0 ? new Vector4[count] : null;

    private Vector2[]? Uv0 { get; } = (attributes & ClusterAttributes.Uv0) != 0 ? new Vector2[count] : null;

    private Vector2[]? Uv1 { get; } = (attributes & ClusterAttributes.Uv1) != 0 ? new Vector2[count] : null;

    private Vector2[]? Bake { get; } = (attributes & ClusterAttributes.Bake) != 0 ? new Vector2[count] : null;

    private Vector4[]? Color0 { get; } = (attributes & ClusterAttributes.Color0) != 0 ? new Vector4[count] : null;

    private Vector4[]? Color1 { get; } = (attributes & ClusterAttributes.Color1) != 0 ? new Vector4[count] : null;

    public Vector2[] Texture(ClusterAttributes set) => (set switch { ClusterAttributes.Uv0 => Uv0, ClusterAttributes.Uv1 => Uv1, _ => Bake })!;

    public Vector4[] Color(ClusterAttributes set) => (set == ClusterAttributes.Color0 ? Color0 : Color1)!;

    public ClusterGeometry Geometry(uint[] indices) =>
        new() { Positions = Positions, Normals = Normals, Tangents = Tangents, Uv0 = Uv0, Uv1 = Uv1, Bake = Bake, Color0 = Color0, Color1 = Color1, Indices = indices };
}
