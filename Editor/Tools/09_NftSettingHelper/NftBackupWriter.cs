using System;
using System.IO;
using Poyo.AvatarToolbox.Editor;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal static class NftBackupWriter
    {
        internal const string DefaultFolder =
            "Assets/zzz_pytr/Avatar-Toolbox/NftSettingBackups";
        private static readonly string[] FaceRoots =
        {
            NftSdkFields.EnableFaceTracking, NftSdkFields.UseAllTrackingKeys,
            NftSdkFields.FaceTrackingMeshes, NftSdkFields.VisemeDampenMode,
            NftSdkFields.VisemeDampenAmount, NftSdkFields.BlendshapesSetList,
            NftSdkFields.ParameterBehaviors
        };
        private static readonly string[] EyeRoots =
        {
            NftSdkFields.EnableEyeLook, NftSdkFields.EyeLookSettings
        };
        private static readonly string[] LipRoots =
        {
            NftSdkFields.LipSync, NftSdkFields.LipSyncJawBone,
            NftSdkFields.LipSyncJawClosed, NftSdkFields.LipSyncJawOpen,
            NftSdkFields.MouthOpenBlendShapeName, NftSdkFields.VisemeSkinnedMesh,
            NftSdkFields.VisemeBlendShapes
        };

        internal static string AvatarPath(Transform transform)
        {
            string path = transform.name;
            while (transform.parent != null)
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }
            return path;
        }

        internal static string RelativePath(Transform root, Transform transform)
        {
            if (transform == root)
            {
                return string.Empty;
            }
            string path = transform.name;
            while (transform.parent != null && transform.parent != root)
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }
            return transform.parent == root ? path : null;
        }

        internal static Transform Resolve(Transform root, string path)
        {
            return string.IsNullOrEmpty(path) ? root : root.Find(path);
        }

        internal static NftSettingBackupAsset Capture(NftAvatarTarget target, string displayName)
        {
            NftSettingBackupAsset asset = ScriptableObject.CreateInstance<NftSettingBackupAsset>();
            DateTime now = DateTime.Now;
            asset.AvatarName = target.RootGameObject.name;
            asset.AvatarPath = AvatarPath(target.RootGameObject.transform);
            asset.CapturedAt = now.ToString("yyyy-MM-dd HH:mm:ss");
            asset.DisplayName = string.IsNullOrEmpty(displayName) ?
                string.Format("{0} ({1})", asset.AvatarName,
                    now.ToString("yyyy-MM-dd HH:mm")) : displayName;
            UnityEditor.PackageManager.PackageInfo package =
                UnityEditor.PackageManager.PackageInfo.FindForAssembly(
                    typeof(VRCAvatarDescriptor).Assembly);
            asset.SdkVersion = package == null ? string.Empty : package.version;
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            CaptureSection(serialized, target.RootGameObject.transform, FaceRoots, 0, asset);
            CaptureSection(serialized, target.RootGameObject.transform, EyeRoots, 1, asset);
            CaptureSection(serialized, target.RootGameObject.transform, LipRoots, 2, asset);
            asset.HasFaceTracking = asset.Properties.Exists(p => p.Section == 0);
            asset.HasEyeLook = asset.Properties.Exists(p => p.Section == 1);
            asset.HasLipSync = asset.Properties.Exists(p => p.Section == 2);
            CaptureBlendShapeRefs(serialized, target.RootGameObject.transform, asset);
            return asset;
        }

        private static void CaptureSection(SerializedObject serialized, Transform root,
            string[] paths, int section, NftSettingBackupAsset asset)
        {
            foreach (string path in paths)
            {
                SerializedProperty property = serialized.FindProperty(path);
                if (property == null)
                {
                    continue;
                }
                SerializedProperty cursor = property.Copy();
                SerializedProperty end = property.GetEndProperty();
                bool hasNext;
                do
                {
                    CaptureProperty(cursor, root, section, asset);
                    hasNext = cursor.Next(cursor.propertyType == SerializedPropertyType.Generic);
                }
                while (hasNext && !SerializedProperty.EqualContents(cursor, end));
            }
        }

        private static void CaptureProperty(SerializedProperty property, Transform root,
            int section, NftSettingBackupAsset asset)
        {
            SerializedPropertyType type = property.propertyType;
            if (type == SerializedPropertyType.Generic)
            {
                return;
            }
            NftBackupProperty entry = new NftBackupProperty
            {
                Section = section,
                Path = property.propertyPath,
                PropertyType = (int)type
            };
            switch (type)
            {
                case SerializedPropertyType.Boolean: entry.BoolValue = property.boolValue; break;
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.ArraySize: entry.IntValue = property.intValue; break;
                case SerializedPropertyType.Float: entry.FloatValue = property.floatValue; break;
                case SerializedPropertyType.String: entry.StringValue = property.stringValue; break;
                case SerializedPropertyType.Enum:
                    entry.EnumName = NftSdkFields.GetEnumName(property); break;
                case SerializedPropertyType.ObjectReference:
                    UnityEngine.Object reference = property.objectReferenceValue;
                    if (reference != null)
                    {
                        Component component = reference as Component;
                        GameObject gameObject = reference as GameObject;
                        Transform transform = component != null ? component.transform :
                            gameObject != null ? gameObject.transform : null;
                        if (transform == null)
                        {
                            return;
                        }
                        entry.ObjectPath = RelativePath(root, transform);
                        entry.ObjectTypeName = reference.GetType().AssemblyQualifiedName;
                        if (entry.ObjectPath == null)
                        {
                            return;
                        }
                    }
                    break;
                case SerializedPropertyType.Vector2: entry.Vector2Value = property.vector2Value; break;
                case SerializedPropertyType.Vector3: entry.Vector3Value = property.vector3Value; break;
                case SerializedPropertyType.Vector4: entry.Vector4Value = property.vector4Value; break;
                case SerializedPropertyType.Quaternion:
                    entry.QuaternionValue = property.quaternionValue; break;
                case SerializedPropertyType.Color: entry.ColorValue = property.colorValue; break;
                default: return;
            }
            asset.Properties.Add(entry);
        }

        private static void CaptureBlendShapeRefs(SerializedObject serialized,
            Transform root, NftSettingBackupAsset asset)
        {
            SerializedProperty indices = serialized.FindProperty(NftSdkFields.EyeLookEyelidsBlendshapes);
            SerializedProperty rendererProperty = serialized.FindProperty(NftSdkFields.EyeLookEyelidsSkinnedMesh);
            SkinnedMeshRenderer renderer = rendererProperty == null ? null :
                rendererProperty.objectReferenceValue as SkinnedMeshRenderer;
            if (indices == null || renderer == null || renderer.sharedMesh == null)
            {
                return;
            }
            string rendererPath = RelativePath(root, renderer.transform);
            if (rendererPath == null)
            {
                return;
            }
            for (int i = 0; i < indices.arraySize; i++)
            {
                SerializedProperty index = indices.GetArrayElementAtIndex(i);
                if (index.intValue < 0 || index.intValue >= renderer.sharedMesh.blendShapeCount)
                {
                    continue;
                }
                asset.BlendShapeRefs.Add(new NftBackupBlendShapeRef
                {
                    Path = index.propertyPath,
                    RendererPath = rendererPath,
                    Index = index.intValue,
                    Name = renderer.sharedMesh.GetBlendShapeName(index.intValue)
                });
            }
        }

        internal static string Save(NftAvatarTarget target, string folder, string subfolder,
            string displayName)
        {
            if (target == null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "再生中または対象アバターが未選択のため保存できません。";
            }
            string normalized = folder == null ? string.Empty : folder.Trim().Replace('\\', '/').TrimEnd('/');
            if (normalized != "Assets" && !normalized.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return "保存先フォルダは Assets 配下を指定してください。";
            }
            if (!string.IsNullOrEmpty(subfolder) &&
                (subfolder == "." || subfolder == ".." ||
                 subfolder.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                 subfolder.Contains("/") || subfolder.Contains("\\")))
            {
                return "サブフォルダ名に使えない文字が含まれています。";
            }
            string[] segments = normalized.Split('/');
            string current = "Assets";
            for (int i = 1; i < segments.Length; i++)
            {
                if (string.IsNullOrEmpty(segments[i]) || segments[i] == "." || segments[i] == "..")
                {
                    return "保存フォルダを確認してください。";
                }
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next) &&
                    string.IsNullOrEmpty(AssetDatabase.CreateFolder(current, segments[i])))
                {
                    return "保存フォルダを作成できませんでした。";
                }
                current = next;
            }
            if (!string.IsNullOrEmpty(subfolder))
            {
                string next = current + "/" + subfolder;
                if (!AssetDatabase.IsValidFolder(next) &&
                    string.IsNullOrEmpty(AssetDatabase.CreateFolder(current, subfolder)))
                {
                    return "サブフォルダを作成できませんでした。";
                }
                current = next;
            }
            NftSettingBackupAsset asset = Capture(target, displayName);
            string fileName = asset.AvatarName;
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                fileName = fileName.Replace(invalid, '_');
            }
            fileName = fileName.Replace('/', '_').Replace('\\', '_').Replace(':', '_');
            string path = AssetDatabase.GenerateUniqueAssetPath(string.Format("{0}/{1}_{2}.asset",
                current, fileName, DateTime.Now.ToString("yyyyMMdd_HHmmss")));
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(asset);
            return string.Format("バックアップを保存しました: {0}", path);
        }
    }
}
