using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftPreviewSession
    {
        private sealed class SavedRenderer
        {
            internal SkinnedMeshRenderer Renderer;
            internal UnityEngine.Object SourceRenderer;
            internal float[] Weights;
            internal readonly HashSet<int> TouchedIndices = new HashSet<int>();
        }

        private readonly List<SavedRenderer> _saved = new List<SavedRenderer>();
        private readonly Dictionary<GameObject, PropertyModification[]> _prefabModifications =
            new Dictionary<GameObject, PropertyModification[]>();
        private readonly List<SkinnedMeshRenderer> _faceMeshes =
            new List<SkinnedMeshRenderer>();
        private SkinnedMeshRenderer _visemeMesh;
        private string _name;
        private string _pairName;
        private float _multiplier;
        private float _pairMultiplier;
        private float _weight = 1f;
        private bool _lipSync;
        private bool _bothSides;
        private bool _subscribed;

        internal bool IsActive { get; private set; }
        internal int ActiveIndex { get; private set; }
        internal bool ActiveViseme { get; private set; }
        internal bool ActiveLipSync { get; private set; }

        internal void Begin(NftAvatarTarget target, NftMappingRow row,
            NftMappingRow pair, bool viseme, bool lipSync, float weight,
            bool bothSides)
        {
            StopAndRestore();
            if (target == null || row == null || string.IsNullOrEmpty(EffectiveName(row)))
            {
                return;
            }
            target.SerializedObject.Update();
            _faceMeshes.Clear();
            SerializedProperty meshes = target.FaceTrackingMeshes;
            if (meshes != null)
            {
                for (int i = 0; i < meshes.arraySize; i++)
                {
                    SkinnedMeshRenderer renderer = meshes.GetArrayElementAtIndex(i)
                        .objectReferenceValue as SkinnedMeshRenderer;
                    if (renderer != null && renderer.sharedMesh != null &&
                        !_faceMeshes.Contains(renderer))
                    {
                        _faceMeshes.Add(renderer);
                    }
                }
            }
            SerializedProperty visemeProperty = target.SerializedObject.FindProperty(
                NftSdkFields.VisemeSkinnedMesh);
            _visemeMesh = visemeProperty == null ? null :
                visemeProperty.objectReferenceValue as SkinnedMeshRenderer;
            foreach (SkinnedMeshRenderer renderer in _faceMeshes)
            {
                Save(renderer);
            }
            Save(_visemeMesh);
            if (_saved.Count == 0)
            {
                return;
            }
            _name = EffectiveName(row);
            _pairName = pair == null ? null : EffectiveName(pair);
            _multiplier = row.PendingMultiplier;
            _pairMultiplier = pair == null ? 1f : pair.PendingMultiplier;
            _weight = Mathf.Clamp01(weight);
            _lipSync = lipSync;
            _bothSides = bothSides;
            ActiveIndex = row.Index;
            ActiveViseme = viseme;
            ActiveLipSync = lipSync;
            IsActive = true;
            Subscribe();
            Apply();
        }

        internal void Update(float weight, bool bothSides, NftMappingRow row,
            NftMappingRow pair)
        {
            if (!IsActive)
            {
                return;
            }
            _weight = Mathf.Clamp01(weight);
            _bothSides = bothSides;
            _name = EffectiveName(row);
            _multiplier = row.PendingMultiplier;
            _pairName = pair == null ? null : EffectiveName(pair);
            _pairMultiplier = pair == null ? 1f : pair.PendingMultiplier;
            RestoreWeights();
            Apply();
        }

        internal void StopAndRestore()
        {
            if (IsActive)
            {
                RestoreWeights();
                RestorePrefabModifications();
            }
            Unsubscribe();
            _saved.Clear();
            _prefabModifications.Clear();
            _faceMeshes.Clear();
            _visemeMesh = null;
            _name = null;
            _pairName = null;
            IsActive = false;
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private void Save(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer.sharedMesh == null)
            {
                return;
            }
            foreach (SavedRenderer existing in _saved)
            {
                if (existing.Renderer == renderer)
                {
                    return;
                }
            }
            float[] weights = new float[renderer.sharedMesh.blendShapeCount];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = renderer.GetBlendShapeWeight(i);
            }
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(renderer);
            _saved.Add(new SavedRenderer
            {
                Renderer = renderer,
                SourceRenderer = root == null ? null :
                    PrefabUtility.GetCorrespondingObjectFromSource(renderer),
                Weights = weights
            });
            if (root != null && !_prefabModifications.ContainsKey(root))
            {
                _prefabModifications.Add(root, PrefabUtility.GetPropertyModifications(root));
            }
        }

        private void Apply()
        {
            if (!IsActive)
            {
                return;
            }
            float value = _lipSync ? _weight * 100f :
                Mathf.Clamp(_weight * _multiplier * 100f, 0f, 100f);
            if (_lipSync)
            {
                Set(_visemeMesh, _name, value);
            }
            else
            {
                // NOTE: 同名のブレンドシェイプは複数の顔メッシュにまたがって解決されるため、全件に重みを反映する。
                foreach (SkinnedMeshRenderer renderer in _faceMeshes)
                {
                    if (_bothSides && !string.IsNullOrEmpty(_pairName))
                    {
                        float pairValue = Mathf.Clamp(
                            _weight * _pairMultiplier * 100f, 0f, 100f);
                        if (_pairName == _name)
                        {
                            Set(renderer, _name, Mathf.Max(value, pairValue));
                        }
                        else
                        {
                            Set(renderer, _name, value);
                            Set(renderer, _pairName, pairValue);
                        }
                    }
                    else
                    {
                        Set(renderer, _name, value);
                    }
                }
            }
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private void Set(SkinnedMeshRenderer renderer, string name, float weight)
        {
            if (renderer == null || string.IsNullOrEmpty(name))
            {
                return;
            }
            // NOTE: プレビュー中にメッシュが差し替わる場合があるため、書き込み直前に範囲を確かめる。
            Mesh mesh = renderer.sharedMesh;
            if (mesh == null)
            {
                return;
            }
            int index = mesh.GetBlendShapeIndex(name);
            if (index >= 0 && index < mesh.blendShapeCount)
            {
                foreach (SavedRenderer saved in _saved)
                {
                    if (saved.Renderer == renderer &&
                        !Mathf.Approximately(renderer.GetBlendShapeWeight(index), weight))
                    {
                        // NOTE: 一時表示を Undo 履歴や保存対象に含めないよう、Renderer の重みだけを変更する。
                        saved.TouchedIndices.Add(index);
                        renderer.SetBlendShapeWeight(index, weight);
                        break;
                    }
                }
            }
        }

        private void RestoreWeights()
        {
            foreach (SavedRenderer saved in _saved)
            {
                // NOTE: Unity の破棄済みオブジェクトは通常の null と異なるため Unity の等価判定を使う。
                if (saved.Renderer == null)
                {
                    continue;
                }
                Mesh mesh = saved.Renderer.sharedMesh;
                int count = mesh == null ? 0 :
                    Mathf.Min(saved.Weights.Length, mesh.blendShapeCount);
                // NOTE: 未変更スロットへ SetBlendShapeWeight を呼ぶと Prefab の短い重み配列が拡張される。
                foreach (int i in saved.TouchedIndices)
                {
                    if (i < count &&
                        !Mathf.Approximately(saved.Renderer.GetBlendShapeWeight(i), saved.Weights[i]))
                    {
                        saved.Renderer.SetBlendShapeWeight(i, saved.Weights[i]);
                    }
                }
                saved.TouchedIndices.Clear();
            }
        }

        private void RestorePrefabModifications()
        {
            foreach (KeyValuePair<GameObject, PropertyModification[]> snapshot in _prefabModifications)
            {
                GameObject root = snapshot.Key;
                if (root == null)
                {
                    continue;
                }
                List<PropertyModification> merged = new List<PropertyModification>();
                PropertyModification[] current = PrefabUtility.GetPropertyModifications(root);
                if (current != null)
                {
                    foreach (PropertyModification modification in current)
                    {
                        if (!IsSavedWeightModification(modification))
                        {
                            merged.Add(modification);
                        }
                    }
                }
                if (snapshot.Value != null)
                {
                    foreach (PropertyModification modification in snapshot.Value)
                    {
                        if (IsSavedWeightModification(modification))
                        {
                            merged.Add(modification);
                        }
                    }
                }
                // NOTE: プレビュー中に生じた重みの Prefab Override だけを除き、他のプロパティ変更は残す。
                PrefabUtility.SetPropertyModifications(root, merged.ToArray());
            }
        }

        private bool IsSavedWeightModification(PropertyModification modification)
        {
            if (modification == null || modification.propertyPath == null ||
                !modification.propertyPath.StartsWith("m_BlendShapeWeights.",
                    System.StringComparison.Ordinal))
            {
                return false;
            }
            foreach (SavedRenderer saved in _saved)
            {
                // NOTE: PropertyModification.target はシーン上のインスタンスではなく Prefab アセット側のオブジェクトを指すため、対応する元の Renderer で照合する。
                if (saved.SourceRenderer != null && modification.target == saved.SourceRenderer)
                {
                    return true;
                }
            }
            return false;
        }

        private static string EffectiveName(NftMappingRow row)
        {
            return !row.Manual && string.IsNullOrEmpty(row.PendingName) ?
                row.CurrentName : row.PendingName;
        }

        private void Subscribe()
        {
            if (_subscribed)
            {
                return;
            }
            AssemblyReloadEvents.beforeAssemblyReload += StopAndRestore;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            PrefabStage.prefabSaving += OnPrefabSaving;
            Undo.undoRedoPerformed += StopAndRestore;
            EditorApplication.quitting += StopAndRestore;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
            {
                return;
            }
            AssemblyReloadEvents.beforeAssemblyReload -= StopAndRestore;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            PrefabStage.prefabSaving -= OnPrefabSaving;
            Undo.undoRedoPerformed -= StopAndRestore;
            EditorApplication.quitting -= StopAndRestore;
            _subscribed = false;
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                StopAndRestore();
            }
        }

        private void OnSceneSaving(Scene scene, string path)
        {
            // NOTE: 保存ファイルに一時的な表情が残らないよう、保存開始前に元へ戻す。
            StopAndRestore();
        }

        private void OnPrefabSaving(GameObject root)
        {
            // NOTE: Prefab の保存にも一時的な重みが残らないよう、保存開始前に元へ戻す。
            StopAndRestore();
        }
    }
}
