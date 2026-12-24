using BfresSharp.Model.Material;
using BfresSharp.WiiU.Models;

namespace BfresSharp.Tests.WiiU;

/// <summary>Checks the GX2 sampler registers against the model's values, in both directions.</summary>
public sealed class SamplerCodecTests
{
    [Fact]
    public void ValuesSurviveEncodingAndDecoding()
    {
        var sampler = new Sampler
        {
            WrapU = TexWrap.Mirror,
            WrapV = TexWrap.Clamp,
            WrapW = TexWrap.ClampToEdge,
            CompareFunc = TexCompare.LessOrEqual,
            Border = TexBorder.Opaque,
            Anisotropy = TexAnisotropy.Ratio4,
            MinLod = 1,
            MaxLod = 8.5f,
            LodBias = -1,
        };
        sampler.Mip = TexFilter.Points;
        sampler.Expand = TexFilter.Points;

        Sampler read = SamplerCodec.Read(SamplerCodec.Write(sampler));

        Assert.Equal((sampler.WrapU, sampler.WrapV, sampler.WrapW), (read.WrapU, read.WrapV, read.WrapW));
        Assert.Equal((sampler.CompareFunc, sampler.Border, sampler.Anisotropy), (read.CompareFunc, read.Border, read.Anisotropy));
        Assert.Equal((sampler.MinLod, sampler.MaxLod, sampler.LodBias), (read.MinLod, read.MaxLod, read.LodBias));
        Assert.Equal((sampler.Mip, sampler.Expand, sampler.Shrink), (read.Mip, read.Expand, read.Shrink));
    }

    // Registers with bits and modes the model has no value for.
    [Theory]
    [InlineData(0xFFFFFFFFu, 0xFFFFFFFFu, 0xFFFFFFFFu)]
    [InlineData(0x00000124u, 0x12345678u, 0x80000000u)]
    public void UnchangedRegistersAreWrittenAsRead(uint first, uint second, uint third)
    {
        uint[] registers = [first, second, third];

        Assert.Equal(registers, SamplerCodec.Write(SamplerCodec.Read(registers)));
    }
}
