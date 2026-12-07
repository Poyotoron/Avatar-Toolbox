using System.Collections.Generic;
using System;
using Poyo.AvatarToolbox.Editor;
using UnityEditor;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftBackupDiff
    {
        internal string Path;
        internal string DisplayPath;
        internal string Saved;
        internal string Current;
        internal int Section;
    }

    internal static class NftBackupComparer
    {
        // NOTE: アセット検索は描画のたびに行うと負荷が高いため、呼び出し元の更新契機でだけ実行する。
        internal static List<NftSettingBackupAsset> FindAll()
        {
            List<NftSettingBackupAsset> result = new List<NftSettingBackupAsset>();
            foreach (string guid in AssetDatabase.FindAssets("t:NftSettingBackupAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                NftSettingBackupAsset asset = AssetDatabase.LoadAssetAtPath<NftSettingBackupAsset>(path);
                if (asset != null)
                {
                    result.Add(asset);
                }
            }
            result.Sort((a, b) => string.CompareOrdinal(b.CapturedAt, a.CapturedAt));
            return result;
        }

        internal static List<NftBackupDiff> Compare(NftAvatarTarget target,
            NftSettingBackupAsset backup, bool[] sections)
        {
            List<NftBackupDiff> result = new List<NftBackupDiff>();
            if (target == null || backup == null)
            {
                return result;
            }
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            foreach (NftBackupProperty entry in backup.Properties)
            {
                if (entry.Section < 0 || entry.Section >= sections.Length || !sections[entry.Section])
                {
                    continue;
                }
                SerializedProperty current = serialized.FindProperty(entry.Path);
                NftBackupBlendShapeRef blendRef = backup.BlendShapeRefs.Find(
                    item => item.Path == entry.Path);
                string savedValue = blendRef == null ? FormatSaved(entry) : blendRef.Name;
                string currentValue = current == null ? "（項目なし）" :
                    FormatCurrent(current, target, blendRef);
                if (savedValue != currentValue)
                {
                    result.Add(new NftBackupDiff
                    {
                        Path = entry.Path,
                        DisplayPath = FormatPath(entry.Path),
                        Saved = savedValue,
                        Current = currentValue,
                        Section = entry.Section
                    });
                }
            }
            return result;
        }

        private static string FormatPath(string path)
        {
            int setNumber = 0;
            string setMarker = NftSdkFields.BlendshapesSetList + ".Array.data[";
            if (path.StartsWith(setMarker, StringComparison.Ordinal))
            {
                int end = path.IndexOf(']', setMarker.Length);
                if (end > setMarker.Length && int.TryParse(path.Substring(setMarker.Length,
                    end - setMarker.Length), out int setIndex))
                {
                    setNumber = setIndex + 1;
                }
            }
            string marker = ".faceTrackingBlendshapeNames.Array.data[";
            int markerAt = path.IndexOf(marker, StringComparison.Ordinal);
            if (markerAt >= 0)
            {
                int begin = markerAt + marker.Length;
                int end = path.IndexOf(']', begin);
                if (end > begin && int.TryParse(path.Substring(begin, end - begin), out int index) &&
                    index >= 0 && index < NftKeyCatalog.Keys.Length)
                {
                    return string.Format("セット {0} / 表情キー / {1}",
                        setNumber, NftKeyCatalog.Keys[index].Name);
                }
            }
            marker = ".visemeBlendshapeNames.Array.data[";
            markerAt = path.IndexOf(marker, StringComparison.Ordinal);
            if (markerAt >= 0)
            {
                int begin = markerAt + marker.Length;
                int end = path.IndexOf(']', begin);
                if (end > begin && int.TryParse(path.Substring(begin, end - begin), out int index) &&
                    index >= 0 && index < NftKeyCatalog.VisemeSlots.Length)
                {
                    return string.Format("セット {0} / 口パク / {1}",
                        setNumber, NftKeyCatalog.VisemeSlots[index]);
                }
            }
            marker = ".faceTrackingBlendshapeMultipliers.Array.data[";
            markerAt = path.IndexOf(marker, StringComparison.Ordinal);
            if (markerAt >= 0)
            {
                int begin = markerAt + marker.Length;
                int end = path.IndexOf(']', begin);
                if (end > begin && int.TryParse(path.Substring(begin, end - begin), out int index) &&
                    index >= 0 && index < NftKeyCatalog.Keys.Length)
                {
                    return string.Format("セット {0} / 表情キー / {1} / 倍率",
                        setNumber, NftKeyCatalog.Keys[index].Name);
                }
            }
            marker = ".visemeBlendshapeMultipliers.Array.data[";
            markerAt = path.IndexOf(marker, StringComparison.Ordinal);
            if (markerAt >= 0)
            {
                int begin = markerAt + marker.Length;
                int end = path.IndexOf(']', begin);
                if (end > begin && int.TryParse(path.Substring(begin, end - begin), out int index) &&
                    index >= 0 && index < NftKeyCatalog.VisemeSlots.Length)
                {
                    return string.Format("セット {0} / 口パク / {1} / 倍率",
                        setNumber, NftKeyCatalog.VisemeSlots[index]);
                }
            }
            if (path.StartsWith(NftSdkFields.BlendshapesSetList, StringComparison.Ordinal))
            {
                return "セット / " + path.Substring(NftSdkFields.BlendshapesSetList.Length);
            }
            if (path.StartsWith(NftSdkFields.EyeLookSettings, StringComparison.Ordinal))
            {
                return "視線・まぶた / " + path.Substring(NftSdkFields.EyeLookSettings.Length);
            }
            if (path.StartsWith(NftSdkFields.ParameterBehaviors, StringComparison.Ordinal))
            {
                return "動作ルール / " + path.Substring(NftSdkFields.ParameterBehaviors.Length);
            }
            return path;
        }

        private static string FormatSaved(NftBackupProperty entry)
        {
            switch ((SerializedPropertyType)entry.PropertyType)
            {
                case SerializedPropertyType.Boolean: return entry.BoolValue.ToString();
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.ArraySize: return entry.IntValue.ToString();
                case SerializedPropertyType.Float: return entry.FloatValue.ToString("R");
                case SerializedPropertyType.String: return entry.StringValue ?? string.Empty;
                case SerializedPropertyType.Enum: return entry.EnumName ?? string.Empty;
                case SerializedPropertyType.ObjectReference:
                    if (entry.ObjectTypeName == null)
                    {
                        return "（なし）";
                    }
                    Type objectType = Type.GetType(entry.ObjectTypeName);
                    return string.Format("{0} ({1})", entry.ObjectPath,
                        objectType == null ? entry.ObjectTypeName : objectType.Name);
                case SerializedPropertyType.Vector2: return FormatVector2(entry.Vector2Value);
                case SerializedPropertyType.Vector3: return FormatVector3(entry.Vector3Value);
                case SerializedPropertyType.Vector4: return FormatVector4(entry.Vector4Value);
                case SerializedPropertyType.Quaternion: return FormatQuaternion(entry.QuaternionValue);
                case SerializedPropertyType.Color: return entry.ColorValue.ToString();
                default: return string.Empty;
            }
        }

        private static string FormatCurrent(SerializedProperty entry, NftAvatarTarget target,
            NftBackupBlendShapeRef blendRef)
        {
            if (blendRef != null)
            {
                UnityEngine.Transform transform = NftBackupWriter.Resolve(
                    target.RootGameObject.transform, blendRef.RendererPath);
                UnityEngine.SkinnedMeshRenderer renderer = transform == null ? null :
                    transform.GetComponent<UnityEngine.SkinnedMeshRenderer>();
                UnityEngine.Mesh mesh = renderer == null ? null : renderer.sharedMesh;
                int index = entry.intValue;
                return mesh == null || index < 0 || index >= mesh.blendShapeCount ?
                    "（ブレンドシェイプなし）" : mesh.GetBlendShapeName(index);
            }
            switch (entry.propertyType)
            {
                case SerializedPropertyType.Boolean: return entry.boolValue.ToString();
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.ArraySize: return entry.intValue.ToString();
                case SerializedPropertyType.Float: return entry.floatValue.ToString("R");
                case SerializedPropertyType.String: return entry.stringValue ?? string.Empty;
                case SerializedPropertyType.Enum: return NftSdkFields.GetEnumName(entry) ?? string.Empty;
                case SerializedPropertyType.ObjectReference:
                    UnityEngine.Object reference = entry.objectReferenceValue;
                    if (reference == null)
                    {
                        return "（なし）";
                    }
                    UnityEngine.Component component = reference as UnityEngine.Component;
                    UnityEngine.GameObject gameObject = reference as UnityEngine.GameObject;
                    UnityEngine.Transform pathTransform = component != null ? component.transform :
                        gameObject != null ? gameObject.transform : null;
                    string path = pathTransform == null ? reference.name :
                        NftBackupWriter.RelativePath(target.RootGameObject.transform, pathTransform);
                    return string.Format("{0} ({1})", path, reference.GetType().Name);
                case SerializedPropertyType.Vector2: return FormatVector2(entry.vector2Value);
                case SerializedPropertyType.Vector3: return FormatVector3(entry.vector3Value);
                case SerializedPropertyType.Vector4: return FormatVector4(entry.vector4Value);
                case SerializedPropertyType.Quaternion: return FormatQuaternion(entry.quaternionValue);
                case SerializedPropertyType.Color: return entry.colorValue.ToString();
                default: return string.Empty;
            }
        }

        private static string FormatVector2(Vector2 value)
        {
            return string.Format("({0}, {1})", value.x.ToString("R"),
                value.y.ToString("R"));
        }

        private static string FormatVector3(Vector3 value)
        {
            return string.Format("({0}, {1}, {2})", value.x.ToString("R"),
                value.y.ToString("R"), value.z.ToString("R"));
        }

        private static string FormatVector4(Vector4 value)
        {
            return string.Format("({0}, {1}, {2}, {3})", value.x.ToString("R"),
                value.y.ToString("R"), value.z.ToString("R"), value.w.ToString("R"));
        }

        private static string FormatQuaternion(Quaternion value)
        {
            return string.Format("({0}, {1}, {2}, {3})", value.x.ToString("R"),
                value.y.ToString("R"), value.z.ToString("R"), value.w.ToString("R"));
        }
    }
}
