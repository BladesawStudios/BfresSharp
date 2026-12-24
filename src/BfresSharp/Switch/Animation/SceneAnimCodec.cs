using System.Numerics;
using BfresSharp.Errors;
using BfresSharp.Model;
using BfresSharp.Model.Animation;
using BfresSharp.Switch.Common;
using BfresSharp.Switch.IO;

namespace BfresSharp.Switch.Animation;

/// <summary>Reads and writes scene animations in the Switch layout used before version 9.</summary>
/// <remarks>
/// A scene is 104 bytes: the magic and header block, name and path, an array and dictionary pointer each for cameras,
/// lights, fogs and user data, then the four counts. A camera is 72 bytes: the magic, twelve unused bytes, name, curves,
/// base values, user data and then the flags, frame count, numbers of curves and user data and the baked size.
/// </remarks>
public static class SceneAnimCodec
{
    public const int Size = 0x68;
    private const int CameraSize = 0x48;

    public static SceneAnim Read(SwitchReader reader, long at)
    {
        if (reader.Profile.Modern) throw new BfresUnsupportedException("Scene animations from version 9 are not supported yet", at);
        var view = reader.View;
        if (view.U16(at + 0x64) != 0 || view.U16(at + 0x66) != 0) throw new BfresUnsupportedException("Light and fog animations are not supported yet", at + 0x64);
        return new SceneAnim
        {
            Name = reader.String(at + 0x10) ?? "",
            Path = reader.String(at + 0x18) ?? "",
            CameraAnims = reader.ReadDict(at + 0x28, at + 0x20, CameraSize, camera => ReadCamera(reader, camera)),
            UserData = UserDataCodec.ReadDict(reader, at + 0x58, at + 0x50),
        };
    }

    private static CameraAnim ReadCamera(SwitchReader reader, long at)
    {
        var view = reader.View;
        long curves = reader.Pointer(at + 0x18), data = reader.Pointer(at + 0x20);
        return new CameraAnim
        {
            Name = reader.String(at + 0x10) ?? "",
            Flags = view.U16(at + 0x38),
            FrameCount = view.I32(at + 0x3C),
            BakedSize = view.U32(at + 0x44),
            Curves = curves == 0 ? [] : CurveCodec.ReadList(reader, curves, view.U8(at + 0x40)),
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
            UserData = UserDataCodec.ReadDict(reader, at + 0x30, at + 0x28),
        };
    }

    public static Slots WriteHeader(SwitchWriter writer, SceneAnim anim)
    {
        if (writer.Profile.Modern) throw new BfresUnsupportedException("Writing scene animations from version 9 is not supported yet");
        writer.Out.Bytes("FSCN"u8);
        writer.Block();
        writer.StringPointer(anim.Name);
        writer.StringPointer(anim.Path);
        var slots = new Slots(writer.Pointer(), writer.Pointer(), writer.Pointer(), writer.Pointer(), writer.Pointer(), writer.Pointer(), writer.Pointer(), writer.Pointer());
        writer.Out.U16((ushort)anim.UserData.Count).U16((ushort)anim.CameraAnims.Count).U16(0).U16(0);
        return slots;
    }

    public static void WriteBody(SwitchWriter writer, SceneAnim anim, Slots slots)
    {
        // The game's tools leave a zeroed block the size of a scene ahead of its cameras.
        writer.Align(8).Out.Zeros(Size);
        writer.Resolve(slots.Cameras);
        var cameras = new List<(int Curves, int Data, int UserArray, int UserDict)>();
        foreach (CameraAnim camera in anim.CameraAnims.Values)
        {
            writer.Out.Bytes("FCAM"u8).Zeros(12);
            writer.StringPointer(camera.Name);
            cameras.Add((writer.Pointer(), writer.Pointer(), writer.Pointer(), writer.Pointer()));
            writer.Out.U16(camera.Flags).U16(0).U32((uint)camera.FrameCount).U8((byte)camera.Curves.Count).U8(0).U16((ushort)camera.UserData.Count).U32(camera.BakedSize);
        }

        // The arrays of the kinds the scene has none of are pointed at where they would start.
        writer.Resolve(slots.Lights);
        writer.Resolve(slots.Fogs);
        int[] sceneValues = UserDataCodec.WriteArray(writer, anim.UserData, slots.UserArray);
        if (anim.CameraAnims.Count > 0)
        {
            writer.Align(8).Resolve(slots.CameraDict);
            SwitchDictCodec.Write(writer, anim.CameraAnims);
        }

        for (int index = 0; index < cameras.Count; index++)
        {
            CameraAnim camera = anim.CameraAnims.Values[index];
            var slot = cameras[index];
            var curveSlots = CurveCodec.WriteHeaders(writer, camera.Curves, slot.Curves);
            // A camera without curves still points at where they would start.
            if (camera.Curves.Count == 0) writer.Align(8).Resolve(slot.Curves);
            CameraAnimData data = camera.BaseData;
            writer.Align(8).Resolve(slot.Data);
            writer.Out.F32(data.ClipNear).F32(data.ClipFar).F32(data.AspectRatio).F32(data.FieldOfView)
                .F32(data.Position.X).F32(data.Position.Y).F32(data.Position.Z)
                .F32(data.Rotation.X).F32(data.Rotation.Y).F32(data.Rotation.Z).F32(data.Twist);
            writer.Align(8);
            int[] values = UserDataCodec.WriteArray(writer, camera.UserData, slot.UserArray);
            CurveCodec.WriteData(writer, camera.Curves, curveSlots);
            UserDataCodec.WriteDictAndValues(writer, camera.UserData, slot.UserDict, values);
        }

        UserDataCodec.WriteDictAndValues(writer, anim.UserData, slots.UserDict, sceneValues);
    }

    public readonly record struct Slots(int Cameras, int CameraDict, int Lights, int LightDict, int Fogs, int FogDict, int UserArray, int UserDict);
}
