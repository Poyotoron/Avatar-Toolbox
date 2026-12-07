using System.Collections.Generic;
using UnityEngine;

namespace Poyo.AvatarToolbox.Editor
{
    [System.Serializable]
    public sealed class NftBackupProperty
    {
        public int Section;
        public string Path;
        public int PropertyType;
        public bool BoolValue;
        public int IntValue;
        public float FloatValue;
        public string StringValue;
        public Vector2 Vector2Value;
        public Vector3 Vector3Value;
        public Vector4 Vector4Value;
        public Quaternion QuaternionValue;
        public Color ColorValue;
        public string EnumName;
        public string ObjectPath;
        public string ObjectTypeName;
    }

    [System.Serializable]
    public sealed class NftBackupBlendShapeRef
    {
        public string Path;
        public string RendererPath;
        public int Index;
        public string Name;
    }

    // NOTE: ツールや VRCSDK が使えない環境でも保存済みアセットを読めるよう、保存形式は Unity の型だけで定義する。
    public sealed class NftSettingBackupAsset : ScriptableObject
    {
        public int FormatVersion = 1;
        public string DisplayName;
        public string CapturedAt;
        public string AvatarName;
        public string AvatarPath;
        public string SdkVersion;
        public bool HasFaceTracking;
        public bool HasEyeLook;
        public bool HasLipSync;
        public List<NftBackupProperty> Properties = new List<NftBackupProperty>();
        public List<NftBackupBlendShapeRef> BlendShapeRefs =
            new List<NftBackupBlendShapeRef>();
    }
}
