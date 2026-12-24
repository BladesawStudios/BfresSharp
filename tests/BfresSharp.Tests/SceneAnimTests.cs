using System.Numerics;
using BfresSharp.Container;
using BfresSharp.Model;
using BfresSharp.Model.Animation;

namespace BfresSharp.Tests;

/// <summary>Round-trips scene animations built in code, on both platforms.</summary>
public sealed class SceneAnimTests
{
    [Theory]
    [InlineData(BfresPlatform.WiiU, 0x04050003u)]
    [InlineData(BfresPlatform.Switch, 0x00050003u)]
    public void CameraAnimationsSurviveWritingAndReading(BfresPlatform platform, uint raw)
    {
        var camera = new CameraAnim
        {
            Name = "camera",
            Flags = 0x500,
            FrameCount = 30,
            BaseData = new CameraAnimData { ClipNear = 0.1f, ClipFar = 1000, AspectRatio = 1.5f, FieldOfView = 0.8f, Position = new Vector3(1, 2, 3), Twist = 0.5f },
        };
        var scene = new SceneAnim { Name = "scene" };
        scene.CameraAnims.Add(camera.Name, camera);
        var file = new ResFile { Name = "synthetic", Platform = platform, Version = new BfresVersion(platform, raw), DataAlignment = 4, Alignment = 8 };
        file.SceneAnims.Add(scene.Name, scene);

        byte[] first = BfresFile.Write(file);
        ResFile read = BfresFile.Read(first);
        CameraAnim result = read.SceneAnims.Values[0].CameraAnims.Values[0];

        Assert.Equal((camera.Name, camera.Flags, camera.FrameCount), (result.Name, result.Flags, result.FrameCount));
        Assert.Equal(camera.BaseData.Position, result.BaseData.Position);
        Assert.Equal(camera.BaseData.Twist, result.BaseData.Twist);
        Assert.Equal(first, BfresFile.Write(read));
    }
}
