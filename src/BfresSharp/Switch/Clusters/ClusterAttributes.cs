namespace BfresSharp.Switch.Clusters;

/// <summary>The vertex attributes a cluster block says it stores.</summary>
/// <remarks>Each value is the bit of the block's attribute word that stands for it.</remarks>
[Flags]
public enum ClusterAttributes : uint
{
    Position = 0x1,
    Normal = 0x20,
    Tangent = 0x40,
    Color0 = 0x400,
    Color1 = 0x800,
    Uv0 = 0x1000,
    Uv1 = 0x2000,
    Bake = 0x10000,
}
