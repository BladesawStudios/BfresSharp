using System.Buffers.Binary;
using BfresSharp.Container;
using BfresSharp.Model;
using BfresSharp.Model.Animation;

namespace BfresSharp.Tests.WiiU;

/// <summary>Modding tools bind animations to a copy of their model, which the games' own files never do.</summary>
public sealed class BoundModelTests
{
    [Fact]
    public void AnAnimationWithABoundModelIsReadWithoutIt()
    {
        const int BoundModel = 0x1C;
        var file = new ResFile { Name = "synthetic", Platform = BfresPlatform.WiiU, Version = new BfresVersion(BfresPlatform.WiiU, 0x04050003), DataAlignment = 4, Alignment = 8 };
        file.VisibilityAnims.Add("blink", new VisibilityAnim { Name = "blink", FrameCount = 930, Names = ["root"], BaseData = [true] });
        byte[] plain = BfresFile.Write(file), bound = [.. plain];
        BinaryPrimitives.WriteInt32BigEndian(bound.AsSpan(bound.AsSpan().IndexOf("FVIS"u8) + BoundModel), 0x40);

        ResFile read = BfresFile.Read(bound);

        Assert.True(read.VisibilityAnims["blink"].HadBoundModel);
        Assert.False(BfresFile.Read(plain).VisibilityAnims["blink"].HadBoundModel);
        Assert.Equal(BfresFile.Write(BfresFile.Read(plain)), BfresFile.Write(read));
    }
}
