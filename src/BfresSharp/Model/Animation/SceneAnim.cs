namespace BfresSharp.Model.Animation;

/// <summary>An FSCN section: the camera, light and fog animations of a scene.</summary>
/// <remarks>Only camera animations are implemented; a file with light or fog animations is refused.</remarks>
public sealed class SceneAnim
{
    public string Name { get; set; } = "";

    public string Path { get; set; } = "";

    public ResDict<CameraAnim> CameraAnims { get; set; } = new();

    public ResDict<UserData> UserData { get; set; } = new();
}
