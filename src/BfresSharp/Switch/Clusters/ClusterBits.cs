namespace BfresSharp.Switch.Clusters;

/// <summary>Reads numbers packed bit after bit, the lowest bit of each byte first.</summary>
/// <remarks><see cref="Position"/> is the bit the next read starts at. Bits beyond the data read as zero.</remarks>
internal ref struct ClusterBits(ReadOnlySpan<byte> data, long position)
{
    private readonly ReadOnlySpan<byte> _data = data;

    public long Position { get; private set; } = position;

    // The next number of up to 32 bits.
    public uint Next(int width)
    {
        long first = Position >> 3;
        ulong window = 0;
        for (int i = 0; i < 5 && first + i < _data.Length; i++) window |= (ulong)_data[(int)(first + i)] << (8 * i);
        uint value = (uint)((window >> (int)(Position & 7)) & ((1UL << width) - 1));
        Position += width;
        return value;
    }
}
