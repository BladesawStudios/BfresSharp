using BfresSharp.Model.Material;

namespace BfresSharp.WiiU.Models;

/// <summary>Converts between a <see cref="Sampler"/> and the three GX2 sampler registers a Wii U file stores.</summary>
/// <remarks>
/// The first register holds the wrap modes, filters, anisotropy, border and compare function, the second the LOD range
/// and bias in 64ths. Writing changes only the fields that no longer match the registers the sampler was read with, so
/// bits the model has no value for survive.
/// </remarks>
public static class SamplerCodec
{
    // A linear, repeating sampler over every level, for a sampler that was not read from a Wii U file.
    private static readonly uint[] Default = [0x02011209, 0x000D0000, 0x80000000];

    // Indexed by the GX2 clamp mode. Modes 4 and 5, the half border ones, have no counterpart and read as their edge mode.
    private static readonly TexWrap[] Wraps =
    [
        TexWrap.Repeat, TexWrap.Mirror, TexWrap.Clamp, TexWrap.MirrorOnce,
        TexWrap.Clamp, TexWrap.MirrorOnce, TexWrap.ClampToEdge, TexWrap.MirrorOnceClampToEdge,
    ];

    private static readonly int[] WrapModes = [0, 1, 2, 6, 3, 7];

    // GX2 orders the borders transparent, black, white.
    private static readonly TexBorder[] Borders = [TexBorder.Transparent, TexBorder.Opaque, TexBorder.White, TexBorder.White];

    public static Sampler Read(uint[] registers)
    {
        uint first = registers[0], lod = registers[1];
        var sampler = new Sampler
        {
            WrapU = Wraps[Bits(first, 0, 3)],
            WrapV = Wraps[Bits(first, 3, 3)],
            WrapW = Wraps[Bits(first, 6, 3)],
            Anisotropy = (TexAnisotropy)(1 << (int)Math.Min(Bits(first, 19, 3), 4)),
            Border = Borders[Bits(first, 22, 2)],
            CompareFunc = (TexCompare)Bits(first, 26, 3),
            MinLod = Bits(lod, 0, 10) / 64f,
            MaxLod = Bits(lod, 10, 10) / 64f,
            LodBias = ((int)lod >> 20) / 64f,
            Registers = registers,
        };
        sampler.Expand = XyFilter(Bits(first, 9, 2));
        sampler.Shrink = XyFilter(Bits(first, 12, 2));
        sampler.Mip = (TexFilter)Bits(first, 17, 2);
        return sampler;
    }

    public static uint[] Write(Sampler sampler)
    {
        uint[] registers = [.. sampler.Registers.Length == 3 ? sampler.Registers : Default];
        Sampler stored = Read(registers);
        ref uint first = ref registers[0];
        ref uint lod = ref registers[1];

        if (sampler.WrapU != stored.WrapU) Set(ref first, 0, 3, (uint)WrapModes[(int)sampler.WrapU]);
        if (sampler.WrapV != stored.WrapV) Set(ref first, 3, 3, (uint)WrapModes[(int)sampler.WrapV]);
        if (sampler.WrapW != stored.WrapW) Set(ref first, 6, 3, (uint)WrapModes[(int)sampler.WrapW]);
        if (sampler.Expand != stored.Expand) Set(ref first, 9, 2, sampler.Expand == TexFilter.Linear ? 1u : 0);
        if (sampler.Shrink != stored.Shrink) Set(ref first, 12, 2, sampler.Shrink == TexFilter.Linear ? 1u : 0);
        if (sampler.Mip != stored.Mip) Set(ref first, 17, 2, (uint)sampler.Mip);
        if (sampler.Anisotropy != stored.Anisotropy) Set(ref first, 19, 3, (uint)System.Numerics.BitOperations.Log2((uint)sampler.Anisotropy));
        if (sampler.Border != stored.Border) Set(ref first, 22, 2, (uint)Array.IndexOf(Borders, sampler.Border));
        if (sampler.CompareFunc != stored.CompareFunc) Set(ref first, 26, 3, (uint)sampler.CompareFunc);
        if (sampler.MinLod != stored.MinLod) Set(ref lod, 0, 10, (uint)(Math.Clamp(sampler.MinLod, 0, 1023 / 64f) * 64));
        if (sampler.MaxLod != stored.MaxLod) Set(ref lod, 10, 10, (uint)(Math.Clamp(sampler.MaxLod, 0, 1023 / 64f) * 64));
        if (sampler.LodBias != stored.LodBias) Set(ref lod, 20, 12, (uint)(int)(Math.Clamp(sampler.LodBias, -32, 2047 / 64f) * 64));
        return registers;
    }

    private static TexFilter XyFilter(uint value) => value == 0 ? TexFilter.Points : TexFilter.Linear;

    private static uint Bits(uint word, int at, int count) => (word >> at) & ((1u << count) - 1);

    private static void Set(ref uint word, int at, int count, uint value)
    {
        uint mask = ((1u << count) - 1) << at;
        word = (word & ~mask) | ((value << at) & mask);
    }
}
