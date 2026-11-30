using System.Buffers.Binary;
using BfresSharp.Container;
using BfresSharp.Model;
using BfresSharp.Model.Animation;

namespace BfresSharp.Tests.Switch;

/// <summary>The counts of a bone visibility animation's header stand where each version keeps them.</summary>
public sealed class VisibilityAnimHeaderTests
{
    [Theory]
    [InlineData(BfresPlatform.Switch, 0x00050003u)]
    [InlineData(BfresPlatform.Switch, 0x00090000u)]
    [InlineData(BfresPlatform.Switch2, 0x000A0400u)]
    public void TheFrameCountAndBakedSizeAreReadFromTheirOwnFields(BfresPlatform platform, uint raw)
    {
        var file = new ResFile
        {
            Name = "synthetic",
            Platform = platform,
            Version = new BfresVersion(platform, raw),
            DataAlignment = 0x2000,
            Alignment = 0x0C,
            TargetAddressSize = 0x40,
        };
        file.VisibilityAnims.Add("blink", new VisibilityAnim { Name = "blink", FrameCount = 930, BakedSize = 7488, Names = ["root"], BaseData = [true] });

        byte[] written = BfresFile.Write(file);
        VisibilityAnim read = BfresFile.Read(written).VisibilityAnims["blink"];
        Assert.Equal((930, 7488u), (read.FrameCount, read.BakedSize));

        bool modern = raw >= 0x00090000u;
        int counts = written.AsSpan().IndexOf("FBVS"u8) + (modern ? 0x50 : 0x58);
        int frames = modern ? BinaryPrimitives.ReadUInt16LittleEndian(written.AsSpan(counts)) : BinaryPrimitives.ReadInt32LittleEndian(written.AsSpan(counts + 4));
        Assert.Equal(930, frames);
    }
}
