using System;
using System.Collections.Generic;
using Poyo.AvatarToolbox.BlinkLockForNFT;
using UnityEditor;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftAutoSetupResult
    {
        internal bool Succeeded;
        internal bool Canceled;
        internal int MeshCount;
        internal int AppliedKeyCount;
        internal int AppliedVisemeCount;
        internal bool AddedSet;
        internal bool AddedC03;
        internal bool SyncedBlinkName;
        internal int TargetSetIndex = -1;
        internal string Summary;
    }

    internal static class NftAutoSetup
    {
        private const string UndoName = "Auto Setup NFT Settings";

        internal static NftAutoSetupResult Run(NftAvatarTarget target,
            NftBlendShapeAnalyzer analyzer, NftSettingPresets presets,
            IList<SkinnedMeshRenderer> pendingMeshes, bool useAllTrackingKeysOption,
            bool addC03Option, int setIndex)
        {
            NftAutoSetupResult result = new NftAutoSetupResult();
            if (target == null || target.Descriptor == null ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                result.Summary = "再生中または対象アバターが未選択のため自動設定できません。";
                return result;
            }
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            SerializedProperty meshes = target.FaceTrackingMeshes;
            SerializedProperty sets = target.BlendshapesSetList;
            if (meshes == null || sets == null)
            {
                result.Summary = "設定項目を読み取れませんでした。";
                return result;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            Undo.RecordObject(target.Descriptor, UndoName);
            try
            {
                if (meshes.arraySize == 0)
                {
                    List<SkinnedMeshRenderer> detected = ValidPending(target, pendingMeshes) ?
                        new List<SkinnedMeshRenderer>(pendingMeshes) :
                        NftFaceMeshDetector.Detect(target);
                    meshes.arraySize = Mathf.Min(detected.Count, 16);
                    for (int i = 0; i < meshes.arraySize; i++)
                    {
                        meshes.GetArrayElementAtIndex(i).objectReferenceValue = detected[i];
                    }
                }
                result.MeshCount = meshes.arraySize;
                if (NftSdkFields.GetEnumName(serialized.FindProperty(
                    NftSdkFields.EyeLookEyelidType)) == "Blendshapes")
                {
                    presets.RememberBlinkName(serialized);
                }
                NftSettingPresets.WriteRecommended(target, serialized, useAllTrackingKeysOption);
                if (sets.arraySize == 0)
                {
                    result.AddedSet = NftMappingApplier.AddDefaultSet(sets);
                }
                setIndex = Mathf.Clamp(setIndex, 0, sets.arraySize - 1);
                result.TargetSetIndex = setIndex;
                // NOTE: 顔メッシュやセットを先に反映しておかないと、頂点解析が対象のメッシュを見つけられない。
                serialized.ApplyModifiedProperties();
                if (!analyzer.Analyze(target))
                {
                    result.Canceled = true;
                    result.Summary = "解析を中断しました。反映済みの変更は Ctrl+Z で元に戻せます。";
                    return result;
                }
                serialized.Update();
                List<NftMappingRow> keys = NftMappingPlanner.PlanKeys(target, analyzer, setIndex);
                if (!useAllTrackingKeysOption)
                {
                    foreach (NftMappingRow row in keys)
                    {
                        if (!NftKeyCatalog.Keys[row.Index].IsBasic)
                        {
                            row.Checked = false;
                        }
                    }
                }
                result.AppliedKeyCount = NftMappingApplier.ApplyCheckedEmptyRows(
                    sets, setIndex, keys, false);
                result.AppliedVisemeCount = NftMappingApplier.CopyLipSyncToEmpty(
                    serialized, sets, setIndex);
                serialized.ApplyModifiedProperties();
                serialized.Update();
                List<NftMappingRow> visemes = NftMappingPlanner.PlanVisemes(
                    target, analyzer, setIndex, false);
                result.AppliedVisemeCount += NftMappingApplier.ApplyCheckedEmptyRows(
                    sets, setIndex, visemes, true);
                serialized.ApplyModifiedProperties();
                if (addC03Option && target.RootGameObject
                    .GetComponentsInChildren<PATBlinkLockForNFT>(true).Length == 0)
                {
                    PATBlinkLockForNFT lockComp = Undo.AddComponent<PATBlinkLockForNFT>(
                        target.RootGameObject);
                    result.AddedC03 = lockComp != null;
                    if (lockComp != null)
                    {
                        string name = presets.RememberedBlinkName;
                        if (!string.IsNullOrEmpty(name) &&
                            name.IndexOf("blink", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            Undo.RecordObject(lockComp, UndoName);
                            SerializedObject lockSerialized = new SerializedObject(lockComp);
                            SerializedProperty names = lockSerialized.FindProperty("blinkBlendShapes");
                            if (names != null)
                            {
                                names.arraySize++;
                                names.GetArrayElementAtIndex(names.arraySize - 1).stringValue = name;
                                lockSerialized.ApplyModifiedProperties();
                                result.SyncedBlinkName = true;
                            }
                        }
                    }
                }
                result.Succeeded = true;
                result.Summary = string.Format(
                    "自動設定を完了しました（顔メッシュ: {0} 件 / 表情キー: {1} 件 / 口パク: {2} 件{3}）。Ctrl+Z で元に戻せます。",
                    result.MeshCount, result.AppliedKeyCount, result.AppliedVisemeCount,
                    result.AddedC03 ? " / 自動まばたき防止を追加" : string.Empty);
                return result;
            }
            finally
            {
                // NOTE: メッシュ検出・設定変更・セット作成・キー割り当て・C03 追加を 1 回の Ctrl+Z でまとめて戻せるようにする。
                Undo.CollapseUndoOperations(group);
            }
        }

        private static bool ValidPending(NftAvatarTarget target,
            IList<SkinnedMeshRenderer> pending)
        {
            if (pending == null || pending.Count == 0 || pending.Count > 16)
            {
                return false;
            }
            HashSet<SkinnedMeshRenderer> seen = new HashSet<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer renderer in pending)
            {
                if (renderer == null || renderer.sharedMesh == null ||
                    !renderer.transform.IsChildOf(target.RootGameObject.transform) ||
                    !seen.Add(renderer))
                {
                    return false;
                }
            }
            return true;
        }

    }
}
