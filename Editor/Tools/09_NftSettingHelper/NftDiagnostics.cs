using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Poyo.AvatarToolbox.BlinkLockForNFT;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftDiagnosticItem
    {
        internal readonly string Id;
        internal readonly MessageType Level;
        internal readonly GUIContent Content;
        internal readonly SkinnedMeshRenderer MeshToAdd;

        internal NftDiagnosticItem(string id, MessageType level, string message,
            SkinnedMeshRenderer meshToAdd = null)
        {
            Id = id;
            Level = level;
            Content = new GUIContent(message);
            MeshToAdd = meshToAdd;
        }
    }

    internal sealed class NftDiagnostics
    {
        private readonly List<NftDiagnosticItem> _items = new List<NftDiagnosticItem>();
        internal Func<List<NftDiagnosticItem>> AdditionalItems;
        internal IReadOnlyList<NftDiagnosticItem> Items { get { return _items; } }

        internal void Rebuild(NftAvatarTarget target, NftBlendShapeAnalyzer analyzer)
        {
            _items.Clear();
            if (target == null || target.Descriptor == null)
            {
                return;
            }
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            bool enabled = Bool(serialized, NftSdkFields.EnableFaceTracking);
            bool allKeys = Bool(serialized, NftSdkFields.UseAllTrackingKeys);
            string lipSync = Enum(serialized, NftSdkFields.LipSync);
            string eyelids = Enum(serialized, NftSdkFields.EyeLookEyelidType);
            string gaze = Enum(serialized, NftSdkFields.EyeLookGazeMode);
            string dampen = Enum(serialized, NftSdkFields.VisemeDampenMode);
            bool hasKeys = HasAnyKey(target.BlendshapesSetList);
            NftKeyInfo closedRight = NftKeyCatalog.Find("EyeClosedRight");
            NftKeyInfo closedLeft = NftKeyCatalog.Find("EyeClosedLeft");
            bool closed = closedRight != null && HasKey(target.BlendshapesSetList, closedRight.Index) ||
                closedLeft != null && HasKey(target.BlendshapesSetList, closedLeft.Index);
            if (enabled && !hasKeys)
            {
                Add("D1", MessageType.Warning,
                    "Face Tracking が有効ですが、表情キーが 1 件も割り当てられていません。");
            }
            if (lipSync == "VisemeBlendShapeFaceTracking" && !enabled)
            {
                Add("D2", MessageType.Warning,
                    "LipSync が Face Tracking 連動になっていますが、Face Tracking 本体が無効です。");
            }
            if (dampen != "None" && dampen != "Disabled" && dampen != "Off" &&
                (!allKeys || lipSync != "VisemeBlendShapeFaceTracking"))
            {
                Add("D3", MessageType.Warning,
                    "Viseme Dampen を使うには、「すべてのトラッキングキーを使う」と「LipSync の Face Tracking 連動」の両方が必要です。");
            }
            if (eyelids == "FaceTracking" && (!enabled || !closed))
            {
                Add("D4", MessageType.Warning,
                    "まぶたが Face Tracking 設定ですが、Face Tracking が無効か EyeClosed 系キーが未割り当てです。");
            }
            if (closed && eyelids == "Blendshapes")
            {
                Add("D5", MessageType.Info,
                    "EyeClosed 系キーが割り当て済みです。標準まばたきとの干渉を防ぐため、まぶたの制御を Face Tracking に切り替えることをおすすめします。");
            }
            if (eyelids == "FaceTracking" && gaze == "BoneRotation")
            {
                Add("D6", MessageType.Warning,
                    "まぶたが Face Tracking で視線が Bone Rotation のため、まぶたが正しく追従しないことがあります。");
            }
            if (lipSync == "VisemeBlendShape" || lipSync == "VisemeBlendShapeFaceTracking")
            {
                SerializedProperty mesh = serialized.FindProperty(NftSdkFields.VisemeSkinnedMesh);
                if (mesh == null || mesh.objectReferenceValue == null ||
                    !NftSettingPresets.HasCompleteVisemes(serialized))
                {
                    Add("D7", MessageType.Warning,
                        "LipSync の Viseme メッシュまたは 15 個の口パク設定に未入力があります。");
                }
            }
            DiagnoseMappings(target, analyzer);
            if (target.FaceTrackingMeshes == null || target.FaceTrackingMeshes.arraySize > 16 ||
                target.BlendshapesSetList == null || target.BlendshapesSetList.arraySize > 128 ||
                HasInvalidMesh(target.FaceTrackingMeshes, target.RootGameObject.transform))
            {
                Add("D10", MessageType.Error,
                    "顔メッシュの上限（16 件）またはセットの上限（128 件）を超えているか、無効なメッシュ参照が含まれています。");
            }
            if ((eyelids == "FaceTracking" || enabled) &&
                target.RootGameObject.GetComponentInChildren<PATBlinkLockForNFT>(true) == null)
            {
                Add("D11", MessageType.Info,
                    "PAT Blink Lock For NFT が未導入です。FX に自動まばたきがある場合は追加をおすすめします。");
            }
            DiagnoseBehaviors(target, allKeys, lipSync);
            if (AdditionalItems != null)
            {
                List<NftDiagnosticItem> extra = AdditionalItems();
                if (extra != null)
                {
                    _items.AddRange(extra);
                }
            }
        }

        private void DiagnoseBehaviors(NftAvatarTarget target, bool allKeys, string lipSync)
        {
            SerializedProperty behaviors = target.ParameterBehaviors;
            if (behaviors == null)
            {
                return;
            }
            for (int i = 0; i < behaviors.arraySize; i++)
            {
                SerializedProperty behavior = behaviors.GetArrayElementAtIndex(i);
                string mode = NftSdkFields.GetEnumName(behavior.FindPropertyRelative(
                    NftSdkFields.BehaviorTargetMode));
                string targetName = null;
                bool valid = true;
                if (mode == "ForwardToAnimator")
                {
                    targetName = behavior.FindPropertyRelative(
                        NftSdkFields.BehaviorOutputParameterName).stringValue;
                    valid = !string.IsNullOrWhiteSpace(targetName);
                }
                else if (mode == "ApplyBlendSetWeight")
                {
                    targetName = behavior.FindPropertyRelative(
                        NftSdkFields.BehaviorTargetBlendSetName).stringValue;
                    valid = HasSet(target.BlendshapesSetList, targetName);
                }
                else if (mode == "ApplyToBlendshape" || mode == "LimitBlendshapeMax" ||
                    mode == "LimitBlendshapeMin")
                {
                    targetName = behavior.FindPropertyRelative(
                        NftSdkFields.BehaviorTargetBlendshapeName).stringValue;
                    valid = !string.IsNullOrEmpty(targetName) &&
                        Exists(target.FaceTrackingMeshes, targetName);
                }
                if (!valid)
                {
                    Add("D12", MessageType.Error, string.Format(
                        "動作ルール #{0}: 対象「{1}」が未設定か見つかりません。",
                        i + 1, targetName));
                }
                if (NftSdkFields.GetEnumName(behavior.FindPropertyRelative(
                    NftSdkFields.BehaviorCombineMode)) == "Custom")
                {
                    NftExpressionResult result = NftExpressionValidator.Validate(
                        behavior.FindPropertyRelative(
                            NftSdkFields.BehaviorCustomExpression).stringValue,
                        allKeys, lipSync);
                    if (result.Error != null)
                    {
                        Add("D12", MessageType.Error, string.Format(
                            "動作ルール #{0}: 式に誤りがあります（{1}）", i + 1,
                            result.Error));
                    }
                }
            }
            int total = NftExpressionValidator.CountCustomInstructions(behaviors,
                allKeys, lipSync);
            if (NftExpressionValidator.ExceedsTotal(total))
            {
                Add("D12", MessageType.Error, string.Format(
                    "動作ルール全体: Custom 式の合計命令数が上限 2048 を超えています（現在 {0}）。",
                    total));
            }
        }

        private static bool HasSet(SerializedProperty sets, string name)
        {
            if (sets == null || string.IsNullOrEmpty(name))
            {
                return false;
            }
            for (int i = 0; i < sets.arraySize; i++)
            {
                if (sets.GetArrayElementAtIndex(i).FindPropertyRelative(
                    NftSdkFields.SetName).stringValue == name)
                {
                    return true;
                }
            }
            return false;
        }

        private void DiagnoseMappings(NftAvatarTarget target, NftBlendShapeAnalyzer analyzer)
        {
            SerializedProperty sets = target.BlendshapesSetList;
            if (sets == null)
            {
                return;
            }
            SkinnedMeshRenderer[] all = target.RootGameObject.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int s = 0; s < sets.arraySize; s++)
            {
                SerializedProperty set = sets.GetArrayElementAtIndex(s);
                SerializedProperty names = set.FindPropertyRelative(NftSdkFields.SetFaceTrackingNames);
                SerializedProperty visemes = set.FindPropertyRelative(NftSdkFields.SetVisemeNames);
                string setName = set.FindPropertyRelative(NftSdkFields.SetName).stringValue;
                Dictionary<string, List<string>> used = new Dictionary<string, List<string>>();
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                HashSet<string> seenNearZero = new HashSet<string>(StringComparer.Ordinal);
                for (int k = 0; names != null && k < names.arraySize; k++)
                {
                    string name = names.GetArrayElementAtIndex(k).stringValue;
                    if (string.IsNullOrEmpty(name))
                    {
                        continue;
                    }
                    List<string> keys;
                    if (!used.TryGetValue(name, out keys))
                    {
                        keys = new List<string>();
                        used.Add(name, keys);
                    }
                    keys.Add(k < NftKeyCatalog.Keys.Length ? NftKeyCatalog.Keys[k].Name : k.ToString());
                    DiagnoseName(target, analyzer, all, name, false, seen, seenNearZero);
                }
                for (int v = 0; visemes != null && v < visemes.arraySize; v++)
                {
                    string name = visemes.GetArrayElementAtIndex(v).stringValue;
                    if (!string.IsNullOrEmpty(name))
                    {
                        DiagnoseName(target, analyzer, all, name, v == 0, seen, seenNearZero);
                    }
                }
                foreach (KeyValuePair<string, List<string>> pair in used)
                {
                    if (pair.Value.Count < 2 || IsPair(pair.Value))
                    {
                        continue;
                    }
                    Add("D9", MessageType.Warning,
                        string.Format("セット「{0}」で「{1}」が左右ペア以外の複数キー（{2}）に重複して割り当てられています。",
                            setName, pair.Key, string.Join("、", pair.Value.ToArray())));
                }
            }
        }

        private void DiagnoseName(NftAvatarTarget target, NftBlendShapeAnalyzer analyzer,
            SkinnedMeshRenderer[] all, string name, bool silentViseme,
            HashSet<string> seen, HashSet<string> seenNearZero)
        {
            bool inFace = Exists(target.FaceTrackingMeshes, name);
            if (seen.Add(name))
            {
                if (!inFace)
                {
                    SkinnedMeshRenderer other = FindOther(all, name);
                    if (other != null)
                    {
                        _items.Add(new NftDiagnosticItem("D8", MessageType.Error,
                            string.Format("割り当て先「{0}」は顔メッシュ一覧に入っていません（別メッシュ「{1}」に存在）。",
                                name, other.name), other));
                    }
                    else
                    {
                        Add("D8b", MessageType.Error,
                            string.Format("割り当て先「{0}」がアバター内のどのメッシュにも見つかりません。", name));
                    }
                }
            }
            if (!inFace || silentViseme || analyzer == null || !seenNearZero.Add(name))
            {
                return;
            }
            bool inPool = false;
            bool nearZero = analyzer.ZeroDeltaShapeNames.Contains(name);
            foreach (NftBlendShapePoolEntry entry in analyzer.CandidatePool)
            {
                if (entry.Name != name)
                {
                    continue;
                }
                inPool = true;
                nearZero |= entry.PrimaryEntry.IsNearZero;
                break;
            }
            if (nearZero || !inPool)
            {
                Add("D8c", MessageType.Warning,
                    string.Format("割り当て先「{0}」は頂点の動きがほとんどないブレンドシェイプです。", name));
            }
        }

        private static bool IsPair(List<string> keys)
        {
            if (keys.Count != 2)
            {
                return false;
            }
            NftKeyInfo first = NftKeyCatalog.Find(keys[0]);
            // NOTE: EyeLookOutRight と EyeLookInLeft のような共役の視線ペアは、両眼共通の視線ブレンドシェイプを共有できる。
            NftKeyInfo gazePartner = NftKeyCatalog.GetGazePartner(first);
            return first != null && (first.PairKey == keys[1] ||
                gazePartner != null && gazePartner.Name == keys[1]);
        }

        private static bool HasInvalidMesh(SerializedProperty meshes, Transform root)
        {
            if (meshes == null)
            {
                return true;
            }
            for (int i = 0; i < meshes.arraySize; i++)
            {
                SkinnedMeshRenderer renderer = meshes.GetArrayElementAtIndex(i).objectReferenceValue as SkinnedMeshRenderer;
                if (renderer == null || renderer.sharedMesh == null ||
                    !renderer.transform.IsChildOf(root))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Exists(SerializedProperty meshes, string name)
        {
            if (meshes == null)
            {
                return false;
            }
            // NOTE: 同名のブレンドシェイプが複数メッシュにあっても解決されるため、顔メッシュ全件を調べる。
            for (int i = 0; i < meshes.arraySize; i++)
            {
                SkinnedMeshRenderer renderer = meshes.GetArrayElementAtIndex(i).objectReferenceValue as SkinnedMeshRenderer;
                if (renderer != null && renderer.sharedMesh != null &&
                    renderer.sharedMesh.GetBlendShapeIndex(name) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static SkinnedMeshRenderer FindOther(SkinnedMeshRenderer[] all, string name)
        {
            foreach (SkinnedMeshRenderer renderer in all)
            {
                if (renderer != null && renderer.sharedMesh != null &&
                    renderer.sharedMesh.GetBlendShapeIndex(name) >= 0)
                {
                    return renderer;
                }
            }
            return null;
        }

        private static bool HasAnyKey(SerializedProperty sets)
        {
            if (sets == null)
            {
                return false;
            }
            for (int i = 0; i < sets.arraySize; i++)
            {
                SerializedProperty names = sets.GetArrayElementAtIndex(i)
                    .FindPropertyRelative(NftSdkFields.SetFaceTrackingNames);
                if (names != null)
                {
                    for (int j = 0; j < names.arraySize; j++)
                    {
                        if (!string.IsNullOrEmpty(names.GetArrayElementAtIndex(j).stringValue))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static bool HasKey(SerializedProperty sets, int key)
        {
            if (sets == null)
            {
                return false;
            }
            for (int i = 0; i < sets.arraySize; i++)
            {
                SerializedProperty names = sets.GetArrayElementAtIndex(i)
                    .FindPropertyRelative(NftSdkFields.SetFaceTrackingNames);
                if (names != null && key < names.arraySize &&
                    !string.IsNullOrEmpty(names.GetArrayElementAtIndex(key).stringValue))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Bool(SerializedObject serialized, string path)
        {
            SerializedProperty prop = serialized.FindProperty(path);
            return prop != null && prop.boolValue;
        }

        private static string Enum(SerializedObject serialized, string path)
        {
            return NftSdkFields.GetEnumName(serialized.FindProperty(path));
        }

        private void Add(string id, MessageType level, string message)
        {
            _items.Add(new NftDiagnosticItem(id, level, message));
        }
    }
}
