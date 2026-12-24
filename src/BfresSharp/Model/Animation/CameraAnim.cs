using System.Numerics;

namespace BfresSharp.Model.Animation;

/// <summary>An FCAM section: the values a camera starts with and the curves that animate them.</summary>
public sealed class CameraAnim
{
    public string Name { get; set; } = "";

    public ushort Flags { get; set; }

    public int FrameCount { get; set; }

    public uint BakedSize { get; set; }

    public CameraAnimData BaseData { get; set; } = new();

    public List<AnimCurve> Curves { get; set; } = [];

    public ResDict<UserData> UserData { get; set; } = new();
}

/// <summary>The starting values of a camera, in the order the file holds them.</summary>
public sealed class CameraAnimData
{
    public float ClipNear { get; set; }

    public float ClipFar { get; set; }

    public float AspectRatio { get; set; }

    public float FieldOfView { get; set; }

    public Vector3 Position { get; set; }

    public Vector3 Rotation { get; set; }

    public float Twist { get; set; }
}
