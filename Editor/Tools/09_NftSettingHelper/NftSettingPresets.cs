using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftSettingPresets
    {
        internal const string IncompleteLipSync =
            "口パク（VisemeBlendShapes）の 15 項目が揃っていないため、LipSync の方式は変更しません。";
        private const string ApplyUndo = "Apply NFT Preset";
        private const string AlignUndo = "Align NFT Viseme Dampen";
        private string _rememberedBlinkName;

        internal string RememberedBlinkName { get { return _rememberedBlinkName; } }
        internal bool LastDialogShown { get; private set; }

        internal void ClearRememberedBlinkName()
        {
            _rememberedBlinkName = null;
        }

        internal static bool HasCompleteVisemes(SerializedObject serialized)
        {
            SerializedProperty names = serialized.FindProperty(NftSdkFields.VisemeBlendShapes);
            if (names == null || names.arraySize < NftKeyCatalog.VisemeSlots.Length)
            {
                return false;
            }
            for (int i = 0; i < NftKeyCatalog.VisemeSlots.Length; i++)
            {
                if (string.IsNullOrEmpty(names.GetArrayElementAtIndex(i).stringValue))
                {
                    return false;
                }
            }
            return true;
        }

        internal int CountDifferences(NftAvatarTarget target, bool faceTracking,
            List<string> differences)
        {
            differences.Clear();
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            if (faceTracking)
            {
                CompareBool(serialized, NftSdkFields.EnableFaceTracking, true,
                    "Face Tracking", differences);
            }
            CompareBool(serialized, NftSdkFields.EnableEyeLook, true,
                "Eye Look", differences);
            CompareEnum(serialized, NftSdkFields.EyeLookEyelidType, "FaceTracking",
                "Eyelids", differences);
            string gaze = target.ConfiguredLeftEye != null && target.ConfiguredRightEye != null ?
                "Both" : "FaceTracking";
            CompareEnum(serialized, NftSdkFields.EyeLookGazeMode, gaze,
                "Eye Gaze Mode", differences);
            if (faceTracking && HasCompleteVisemes(serialized))
            {
                CompareEnum(serialized, NftSdkFields.LipSync,
                    "VisemeBlendShapeFaceTracking", "LipSync", differences);
            }
            return differences.Count;
        }

        internal bool Apply(NftAvatarTarget target, bool faceTracking)
        {
            LastDialogShown = false;
            List<string> differences = new List<string>();
            if (CountDifferences(target, faceTracking, differences) == 0)
            {
                return false;
            }
            bool incomplete = faceTracking && !HasCompleteVisemes(target.SerializedObject);
            if (incomplete)
            {
                differences.Add(IncompleteLipSync);
            }
            LastDialogShown = true;
            if (!EditorUtility.DisplayDialog("プリセットの適用",
                string.Join("\n", differences.ToArray()), "適用", "キャンセル"))
            {
                return false;
            }
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            if (NftSdkFields.GetEnumName(serialized.FindProperty(NftSdkFields.EyeLookEyelidType)) ==
                "Blendshapes")
            {
                RememberBlinkName(serialized);
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(ApplyUndo);
            Undo.RecordObject(target.Descriptor, ApplyUndo);
            if (faceTracking)
            {
                serialized.FindProperty(NftSdkFields.EnableFaceTracking).boolValue = true;
            }
            serialized.FindProperty(NftSdkFields.EnableEyeLook).boolValue = true;
            // NOTE: SDK の更新で列挙値の並びが変わっても意図した値を書けるよう、名前で選ぶ。
            NftSdkFields.SetEnumByName(serialized.FindProperty(NftSdkFields.EyeLookEyelidType),
                "FaceTracking");
            NftSdkFields.SetEnumByName(serialized.FindProperty(NftSdkFields.EyeLookGazeMode),
                target.ConfiguredLeftEye != null && target.ConfiguredRightEye != null ?
                    "Both" : "FaceTracking");
            if (faceTracking && !incomplete)
            {
                NftSdkFields.SetEnumByName(serialized.FindProperty(NftSdkFields.LipSync),
                    "VisemeBlendShapeFaceTracking");
            }
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            return true;
        }

        internal bool AlignVisemeDampen(NftAvatarTarget target)
        {
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            if (!HasCompleteVisemes(serialized))
            {
                return false;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(AlignUndo);
            Undo.RecordObject(target.Descriptor, AlignUndo);
            serialized.FindProperty(NftSdkFields.UseAllTrackingKeys).boolValue = true;
            // NOTE: LipSync の列挙値の番号に依存しないよう、名前で書き込む。
            NftSdkFields.SetEnumByName(serialized.FindProperty(NftSdkFields.LipSync),
                "VisemeBlendShapeFaceTracking");
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            return true;
        }

        internal void RememberBlinkName(SerializedObject serialized)
        {
            SerializedProperty rendererProperty = serialized.FindProperty(
                NftSdkFields.EyeLookEyelidsSkinnedMesh);
            SkinnedMeshRenderer renderer = rendererProperty == null ? null :
                rendererProperty.objectReferenceValue as SkinnedMeshRenderer;
            SerializedProperty indices = serialized.FindProperty(NftSdkFields.EyeLookEyelidsBlendshapes);
            if (renderer == null || renderer.sharedMesh == null || indices == null ||
                indices.arraySize == 0)
            {
                return;
            }
            int index = indices.GetArrayElementAtIndex(0).intValue;
            if (index >= 0 && index < renderer.sharedMesh.blendShapeCount)
            {
                _rememberedBlinkName = renderer.sharedMesh.GetBlendShapeName(index);
            }
        }

        internal static void WriteRecommended(NftAvatarTarget target, SerializedObject serialized,
            bool useAllTrackingKeys)
        {
            serialized.FindProperty(NftSdkFields.EnableFaceTracking).boolValue = true;
            serialized.FindProperty(NftSdkFields.UseAllTrackingKeys).boolValue = useAllTrackingKeys;
            serialized.FindProperty(NftSdkFields.EnableEyeLook).boolValue = true;
            NftSdkFields.SetEnumByName(serialized.FindProperty(NftSdkFields.EyeLookEyelidType),
                "FaceTracking");
            NftSdkFields.SetEnumByName(serialized.FindProperty(NftSdkFields.EyeLookGazeMode),
                target.ConfiguredLeftEye != null && target.ConfiguredRightEye != null ?
                    "Both" : "FaceTracking");
            if (HasCompleteVisemes(serialized))
            {
                NftSdkFields.SetEnumByName(serialized.FindProperty(NftSdkFields.LipSync),
                    "VisemeBlendShapeFaceTracking");
            }
        }

        private static void CompareBool(SerializedObject serialized, string path,
            bool desired, string label, List<string> differences)
        {
            SerializedProperty property = serialized.FindProperty(path);
            if (property != null && property.boolValue != desired)
            {
                differences.Add(string.Format("{0}: {1} → {2}", label,
                    property.boolValue ? "有効" : "無効", desired ? "有効" : "無効"));
            }
        }

        private static void CompareEnum(SerializedObject serialized, string path,
            string desired, string label, List<string> differences)
        {
            string current = NftSdkFields.GetEnumName(serialized.FindProperty(path));
            if (current != desired)
            {
                differences.Add(string.Format("{0}: {1} → {2}", label, current, desired));
            }
        }
    }
}
