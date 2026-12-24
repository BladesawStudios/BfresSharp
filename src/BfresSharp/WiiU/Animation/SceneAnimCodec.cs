using System.Numerics;
using BfresSharp.Errors;
using BfresSharp.Model.Animation;
using BfresSharp.WiiU.Common;
using BfresSharp.WiiU.IO;

namespace BfresSharp.WiiU.Animation;

/// <summary>Reads and writes scene animations in the Wii U layout from version 3.4.</summary>
/// <remarks>
/// A scene is 36 bytes: the magic, name and path, the numbers of user data, cameras, lights and fogs, then the offsets
/// of their dictionaries. A camera is 36 bytes: the magic, flags, frame count, numbers of curves and user data, baked
/// size, name, curves, base values and user data. The cameras of a scene come first, then their dictionary, then what
/// each camera points to.
/// </remarks>
public static class SceneAnimCodec
{
    private const uint MinVersion = 0x03040000;

    public static SceneAnim Read(WiiUReader reader, long at)
    {
        if (!reader.AtLeast(MinVersion)) throw new BfresUnsupportedException("Scene animations before version 3.4 are not supported yet", at);
        if (reader.Offset(at + 0x18) != 0 || reader.Offset(at + 0x1C) != 0) throw new BfresUnsupportedException("Light and fog animations are not supported yet", at + 0x18);
        return new SceneAnim
        {
            Name = reader.String(at + 4) ?? "",
            Path = reader.String(at + 8) ?? "",
            CameraAnims = reader.ReadDict(at + 0x14, camera => ReadCamera(reader, camera)),
            UserData = UserDataCodec.ReadDict(reader, at + 0x20),
        };
    }

    private static CameraAnim ReadCamera(WiiUReader reader, long at)
    {
        var view = reader.View;
        long data = reader.Offset(at + 0x1C);
        return new CameraAnim
        {
            Flags = view.U16(at + 4),
            FrameCount = view.I32(at + 8),
            BakedSize = view.U32(at + 0x10),
            Name = reader.String(at + 0x14) ?? "",
            Curves = CurveCodec.ReadList(reader, at + 0x18, view.U8(at + 0xC)),
            BaseData = new CameraAnimData
            {
                ClipNear = view.F32(data),
                ClipFar = view.F32(data + 4),
                AspectRatio = view.F32(data + 8),
                FieldOfView = view.F32(data + 0xC),
                Position = new Vector3(view.F32(data + 0x10), view.F32(data + 0x14), view.F32(data + 0x18)),
                Rotation = new Vector3(view.F32(data + 0x1C), view.F32(data + 0x20), view.F32(data + 0x24)),
                Twist = view.F32(data + 0x28),
            },
            UserData = UserDataCodec.ReadDict(reader, at + 0x20),
        };
    }

    public static void Write(WiiUWriter writer, SceneAnim anim)
    {
        var o = writer.Out;
        o.Bytes("FSCN"u8);
        writer.Name(anim.Name);
        writer.Name(anim.Path);
        o.U16((ushort)anim.UserData.Count).U16((ushort)anim.CameraAnims.Count).U16(0).U16(0);
        writer.Dict(anim.CameraAnims, (camera, _) => WriteCamera(writer, camera));
        o.U32(0).U32(0);
        UserDataCodec.WriteDict(writer, anim.UserData);
        writer.PlaceValues(anim.CameraAnims);
        writer.Place(anim.CameraAnims);
        foreach (CameraAnim camera in anim.CameraAnims.Values)
        {
            writer.Place(camera.Curves, camera.BaseData);
            CurveCodec.PlaceData(writer, camera.Curves);
            writer.PlaceAll(camera.UserData);
        }

        writer.PlaceAll(anim.UserData);
    }

    private static void WriteCamera(WiiUWriter writer, CameraAnim camera)
    {
        var o = writer.Out;
        o.Bytes("FCAM"u8);
        o.U16(camera.Flags).U16(0).U32((uint)camera.FrameCount).U8((byte)camera.Curves.Count).U8(0).U16((ushort)camera.UserData.Count).U32(camera.BakedSize);
        writer.Name(camera.Name);
        CurveCodec.WriteList(writer, camera.Curves);
        CameraAnimData data = camera.BaseData;
        writer.Custom(data, () => o.F32(data.ClipNear).F32(data.ClipFar).F32(data.AspectRatio).F32(data.FieldOfView)
            .F32(data.Position.X).F32(data.Position.Y).F32(data.Position.Z)
            .F32(data.Rotation.X).F32(data.Rotation.Y).F32(data.Rotation.Z).F32(data.Twist));
        UserDataCodec.WriteDict(writer, camera.UserData);
    }
}
