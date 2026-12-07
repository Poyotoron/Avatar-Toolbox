using System;
using System.Collections.Generic;
using Poyo.AvatarToolbox.Editor;
using UnityEditor;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftBackupRestoreResult
    {
        internal int Applied;
        internal int Skipped;
        internal readonly List<string> SkippedPaths = new List<string>();
        internal string Summary;
    }

    internal static class NftBackupRestorer
    {
        internal static NftBackupRestoreResult Restore(NftAvatarTarget target,
            NftSettingBackupAsset backup, bool[] sections)
        {
            NftBackupRestoreResult result = new NftBackupRestoreResult();
            if (target == null || backup == null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return result;
            }
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Restore NFT Settings");
            Undo.RecordObject(target.Descriptor, "Restore NFT Settings");
            // NOTE: 配列の長さを先に戻さないと、保存時にあった要素のパスを解決できない。
            foreach (NftBackupProperty entry in backup.Properties)
            {
                if (Selected(entry, sections) &&
                    (SerializedPropertyType)entry.PropertyType == SerializedPropertyType.ArraySize)
                {
                    Apply(serialized, target.RootGameObject.transform, backup, entry, result);
                }
            }
            foreach (NftBackupProperty entry in backup.Properties)
            {
                if (Selected(entry, sections) &&
                    (SerializedPropertyType)entry.PropertyType != SerializedPropertyType.ArraySize)
                {
                    Apply(serialized, target.RootGameObject.transform, backup, entry, result);
                }
            }
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            result.Summary = string.Format("復元が完了しました（反映: {0} 件、スキップ: {1} 件）。Ctrl+Z で元に戻せます。",
                result.Applied, result.Skipped);
            return result;
        }

        private static bool Selected(NftBackupProperty entry, bool[] sections)
        {
            return entry.Section >= 0 && entry.Section < sections.Length && sections[entry.Section];
        }

        private static void Skip(NftBackupProperty entry, NftBackupRestoreResult result)
        {
            result.Skipped++;
            result.SkippedPaths.Add(entry.Path);
        }

        private static void Apply(SerializedObject serialized, Transform root,
            NftSettingBackupAsset backup, NftBackupProperty entry,
            NftBackupRestoreResult result)
        {
            SerializedProperty property = serialized.FindProperty(entry.Path);
            SerializedPropertyType type = (SerializedPropertyType)entry.PropertyType;
            if (property == null || property.propertyType != type)
            {
                Skip(entry, result);
                return;
            }
            switch (type)
            {
                case SerializedPropertyType.Boolean: property.boolValue = entry.BoolValue; break;
                case SerializedPropertyType.Integer:
                    NftBackupBlendShapeRef blendRef = backup.BlendShapeRefs.Find(
                        item => item.Path == entry.Path);
                    if (blendRef != null)
                    {
                        Transform rendererTransform = NftBackupWriter.Resolve(root,
                            blendRef.RendererPath);
                        SkinnedMeshRenderer renderer = rendererTransform == null ? null :
                            rendererTransform.GetComponent<SkinnedMeshRenderer>();
                        // NOTE: メッシュ内の並び順が変わっても同じまばたきブレンドシェイプを指すよう、現在の sharedMesh から名前で引き直す。
                        Mesh mesh = renderer == null ? null : renderer.sharedMesh;
                        int index = mesh == null ? -1 : mesh.GetBlendShapeIndex(blendRef.Name);
                        if (index < 0)
                        {
                            Skip(entry, result);
                            return;
                        }
                        property.intValue = index;
                    }
                    else
                    {
                        property.intValue = entry.IntValue;
                    }
                    break;
                case SerializedPropertyType.ArraySize: property.intValue = entry.IntValue; break;
                case SerializedPropertyType.Float: property.floatValue = entry.FloatValue; break;
                case SerializedPropertyType.String: property.stringValue = entry.StringValue; break;
                case SerializedPropertyType.Enum:
                    if (!NftSdkFields.SetEnumByName(property, entry.EnumName))
                    {
                        Skip(entry, result);
                        return;
                    }
                    break;
                case SerializedPropertyType.ObjectReference:
                    if (string.IsNullOrEmpty(entry.ObjectTypeName))
                    {
                        property.objectReferenceValue = null;
                        break;
                    }
                    Transform transform = NftBackupWriter.Resolve(root, entry.ObjectPath);
                    Type objectType = Type.GetType(entry.ObjectTypeName);
                    if (transform == null || objectType == null)
                    {
                        Skip(entry, result);
                        return;
                    }
                    UnityEngine.Object reference = objectType == typeof(GameObject) ?
                        (UnityEngine.Object)transform.gameObject : transform.GetComponent(objectType);
                    if (reference == null)
                    {
                        Skip(entry, result);
                        return;
                    }
                    property.objectReferenceValue = reference;
                    break;
                case SerializedPropertyType.Vector2: property.vector2Value = entry.Vector2Value; break;
                case SerializedPropertyType.Vector3: property.vector3Value = entry.Vector3Value; break;
                case SerializedPropertyType.Vector4: property.vector4Value = entry.Vector4Value; break;
                case SerializedPropertyType.Quaternion:
                    property.quaternionValue = entry.QuaternionValue; break;
                case SerializedPropertyType.Color: property.colorValue = entry.ColorValue; break;
                default:
                    Skip(entry, result);
                    return;
            }
            result.Applied++;
        }
    }
}
