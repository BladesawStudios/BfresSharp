namespace BfresSharp.Model.Animation;

/// <summary>An FBVS section: the animation of bone visibility, one flag and one name per animated bone.</summary>
/// <remarks>
/// <see cref="BaseData"/> holds the visibility each named bone starts with, and <see cref="Curves"/> animate it. The
/// header's spare words are kept as read so the section writes back unchanged.
/// </remarks>
public sealed class VisibilityAnim
{
    private const ushort BakedMask = 1 << 0;
    private const ushort LoopMask = 1 << 2;

    public string Name { get; set; } = "";

    public string Path { get; set; } = "";

    /// <summary>Whether the file held a copy of the model the animation was bound to. Only modding tools write one; the games bind when they load, so it is not kept.</summary>
    public bool HadBoundModel { get; internal set; }

    public ushort Flags { get; set; }

    public ushort Pad { get; set; }

    public ushort Spare { get; set; }

    public int FrameCount { get; set; }

    public uint BakedSize { get; set; }

    public bool Loop
    {
        get => (Flags & LoopMask) != 0;
        set => Flags = (ushort)(value ? Flags | LoopMask : Flags & ~LoopMask);
    }

    public bool Baked
    {
        get => (Flags & BakedMask) != 0;
        set => Flags = (ushort)(value ? Flags | BakedMask : Flags & ~BakedMask);
    }

    public ushort[] BindIndices { get; set; } = [];

    public List<string> Names { get; set; } = [];

    public List<AnimCurve> Curves { get; set; } = [];

    public bool[] BaseData { get; set; } = [];

    public ResDict<UserData> UserData { get; set; } = new();
}
