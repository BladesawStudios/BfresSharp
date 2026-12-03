using BfresSharp.Errors;

namespace BfresSharp.Text;

/// <summary>The short form of a texture pattern: its keys as frames and texture names, with how they are stored worked out.</summary>
/// <remarks>
/// Tears of the Kingdom stores every pattern curve the same way: a step curve whose 8-bit keys are offsets from the
/// middle of the texture indices it uses, rounded down, with the change from the first key to the last as its delta.
/// <see cref="Compact"/> writes a curve stored that way as just its keys, and <see cref="Expand"/> stores keys that way
/// again, with 16-bit keys or full-width frames where 8 bits can't hold them. A curve stored any other way keeps its long form.
/// </remarks>
internal static class PatternShortForm
{
    public static void Compact(PatternDocument pattern, List<string> textures)
    {
        if (pattern is not { Curve: { Keys: { Count: > 0 } keys } curve, CurveIndex: null, BeginConstant: null } || !keys.All(Plain)) return;
        CurveDocument expected;
        try
        {
            expected = Curve(pattern.Name, keys, textures, curve.PreWrap, curve.PostWrap);
        }
        catch (BfresFormatException)
        {
            return;
        }

        if (!SameStorage(curve, expected)) return;
        pattern.PreWrap = curve.PreWrap;
        pattern.PostWrap = curve.PostWrap;
        pattern.Keys = keys;
        pattern.Curve = null;
    }

    public static PatternDocument Expand(PatternDocument source, List<string> textures)
    {
        if (source.Keys is null)
        {
            if (source.PreWrap is not null || source.PostWrap is not null) throw new BfresFormatException($"Pattern \"{source.Name}\" has preWrap or postWrap without keys; a curve gives its own");
            return source;
        }

        if (source.Curve is not null || source.Constant is not null || source.Texture is not null)
            throw new BfresFormatException($"Pattern \"{source.Name}\" has keys and also a curve, constant or texture; give it only one of them");
        return new PatternDocument
        {
            Name = source.Name,
            SubBind = source.SubBind,
            CurveIndex = source.CurveIndex,
            BeginConstant = source.BeginConstant,
            Curve = Curve(source.Name, source.Keys, textures, source.PreWrap, source.PostWrap),
        };
    }

    private static CurveDocument Curve(string? name, List<KeyDocument> keys, List<string> textures, string? preWrap, string? postWrap)
    {
        if (keys.Count == 0) throw new BfresFormatException($"Pattern \"{name}\" needs at least one key");
        var indices = new long[keys.Count];
        for (int index = 0; index < keys.Count; index++)
        {
            KeyDocument key = keys[index];
            if (!Plain(key)) throw new BfresFormatException($"Pattern \"{name}\" key {index} needs a frame and a texture, and nothing else");
            if (index > 0 && key.Frame <= keys[index - 1].Frame) throw new BfresFormatException($"Pattern \"{name}\" key {index} is at frame {key.Frame}, which is not after the key before it");
            indices[index] = key.Texture is { } texture ? AnimMapper.TextureIndex(texture, textures) : key.Int!.Value;
        }

        long low = indices.Min(), high = indices.Max();
        long bias = (long)Math.Floor((low + high) / 2.0);
        string keyType = low - bias >= sbyte.MinValue && high - bias <= sbyte.MaxValue ? "SByte"
            : low - bias >= short.MinValue && high - bias <= short.MaxValue ? "Int16"
            : throw new BfresFormatException($"Pattern \"{name}\" uses texture indices {low} to {high}, too far apart for one curve");
        bool byteFrames = keys.All(key => key.Frame >= 0 && key.Frame <= byte.MaxValue && key.Frame == MathF.Round(key.Frame));
        int delta = (int)(indices[^1] - indices[0]);
        return new CurveDocument
        {
            Type = "StepInt",
            KeyType = keyType,
            FrameType = byteFrames ? "Byte" : null,
            PreWrap = preWrap,
            PostWrap = postWrap,
            Start = keys[0].Frame,
            End = keys[^1].Frame,
            Bias = bias == 0 ? null : BitConverter.Int32BitsToSingle((int)bias),
            Delta = delta == 0 ? null : BitConverter.Int32BitsToSingle(delta),
            Keys = keys,
        };
    }

    // A key of a frame and one texture, by name or index.
    private static bool Plain(KeyDocument key)
        => (key.Texture is null) != (key.Int is null) && key.Value is null && key.Slope is null && key.Delta is null
        && key.C1 is null && key.C2 is null && key.C3 is null && key.Bool is null;

    // The bias and delta are integers in float fields, so they are compared bit for bit.
    private static bool SameStorage(CurveDocument left, CurveDocument right)
        => left.Offset == right.Offset && left.Type == right.Type && left.KeyType == right.KeyType && left.FrameType == right.FrameType
        && left.PreWrap == right.PreWrap && left.PostWrap == right.PostWrap && left.Start == right.Start && left.End == right.End
        && left.Scale == right.Scale && Bits(left.Bias) == Bits(right.Bias) && Bits(left.Delta) == Bits(right.Delta)
        && left.Compressed == right.Compressed && left.OtherFlags == right.OtherFlags && left.HeaderWord == right.HeaderWord;

    private static int Bits(float? value) => value is { } number ? BitConverter.SingleToInt32Bits(number) : 0;
}
