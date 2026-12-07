using System.Collections.Generic;
using System;
using Poyo.AvatarToolbox.BlinkLockForNFT;
using Poyo.AvatarToolbox.Editor;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed partial class NftSettingHelperWindow : EditorWindow
    {
        private static readonly string[] Tabs =
        {
            "概要", "トラッキングキー", "Viseme", "Parameter Behaviors", "バックアップ"
        };
        private static readonly GUIContent AvatarLabel = new GUIContent("対象アバター");
        private static readonly GUIContent MeshLabel = new GUIContent("メッシュ");
        private static readonly string[] RowFilters = { "すべて", "変更あり", "未設定のみ" };
        private static readonly string[] Regions =
        {
            "全部位", "目", "眉", "鼻", "頬", "顎", "唇", "口", "舌", "喉", "その他"
        };
        private static readonly string[] VisemeTargets =
        {
            "セットの Viseme", "LipSync の Viseme"
        };
        private static readonly Color PreviewColor = new Color(0.7f, 0.15f, 0.15f);
        private static readonly Color C03HighlightColor = new Color(1f, 0.9f, 0.45f);
        private const string Title = "09_NFT Setting Helper";
        private const string ApplyMeshUndo = "Apply NFT Face Tracking Meshes";

        private VRCAvatarDescriptor _descriptor;
        private NftAvatarTarget _target;
        private readonly List<SkinnedMeshRenderer> _pendingMeshes = new List<SkinnedMeshRenderer>();
        private readonly NftBlendShapeAnalyzer _analyzer = new NftBlendShapeAnalyzer();
        private readonly NftDiagnostics _diagnostics = new NftDiagnostics();
        private readonly NftSettingPresets _presets = new NftSettingPresets();
        private readonly NftPreviewSession _preview = new NftPreviewSession();
        private readonly List<string> _presetDifferences = new List<string>();
        private List<NftMappingRow> _keyRows = new List<NftMappingRow>();
        private List<NftMappingRow> _visemeSetRows = new List<NftMappingRow>();
        private List<NftMappingRow> _visemeLipRows = new List<NftMappingRow>();
        private string[] _setNames = new string[0];
        private int _selectedSet;
        private int _rowFilter;
        private int _regionFilter;
        private int _visemeTarget;
        private string _search = string.Empty;
        private bool _overwrite;
        private Vector2 _scroll;
        private string _summaryLabel = string.Empty;
        private bool _recommendedMatches;
        private bool _eyeOnlyMatches;
        private bool _useAllTrackingKeys;
        private bool _incompleteVisemes;
        private bool _rowLabelsQueued;
        private bool _pickerRefreshQueued;
        private int _tab;
        private bool IsPreviewing { get { return _preview.IsActive; } }
        private float _previewWeight = 1f;
        private bool _previewBothSides;
        private bool _analysisCanceled;
        private bool _rebuildQueued;
        private Vector2 _overviewScroll;
        private bool _highlightC03;
        private PATBlinkLockForNFT[] _blinkLocks = new PATBlinkLockForNFT[0];
        private string _blinkSyncName;
        private string _blinkSyncMessage;
        private string _backupFolder = NftBackupWriter.DefaultFolder;
        private string _backupSubfolder = string.Empty;
        private string _backupDisplayName = string.Empty;
        private string _backupMessage = string.Empty;
        private readonly bool[] _backupSections = { true, true, true };
        private List<NftSettingBackupAsset> _backups = new List<NftSettingBackupAsset>();
        private string[] _backupNames = new string[0];
        private List<NftBackupDiff> _backupDiffs = new List<NftBackupDiff>();
        private NftBackupRestoreResult _restoreResult;
        private int _backupSelection;
        private bool _showAllBackups;
        private VRCAvatarDescriptor _backupDisplayAvatar;

        internal static void Open()
        {
            NftSettingHelperWindow window = GetWindow<NftSettingHelperWindow>();
            window.titleContent = new GUIContent(Title);
            window.minSize = new Vector2(760f, 860f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent(Title);
            minSize = new Vector2(760f, 860f);
            Undo.undoRedoPerformed += OnUndoRedo;
            InitializeBehaviorChoices();
            EditorApplication.delayCall += RefreshBackups;
            QueueRebuild();
        }

        private void OnDisable()
        {
            _preview.StopAndRestore();
            Undo.undoRedoPerformed -= OnUndoRedo;
            EditorApplication.delayCall -= RebuildTarget;
            EditorApplication.delayCall -= RefreshBackups;
            EditorApplication.delayCall -= RefreshBackupDiffs;
            EditorApplication.delayCall -= SaveBackup;
            EditorApplication.delayCall -= RestoreBackup;
            EditorApplication.delayCall -= AddBlinkLock;
            EditorApplication.delayCall -= SelectBlinkLock;
            EditorApplication.delayCall -= AddBlinkName;
        }

        private void OnDestroy()
        {
            _preview.StopAndRestore();
        }

        private void OnUndoRedo()
        {
            _preview.StopAndRestore();
            QueueRebuild();
        }

        private void QueueRebuild()
        {
            if (_rebuildQueued)
            {
                return;
            }
            // NOTE: 頂点解析と表示文字列の生成を描画処理から外し、画面更新を軽く保つ。
            _rebuildQueued = true;
            EditorApplication.delayCall += RebuildTarget;
        }

        private void RebuildTarget()
        {
            _preview.StopAndRestore();
            _rebuildQueued = false;
            _highlightC03 = false;
            if (this == null)
            {
                return;
            }
            _target = _descriptor == null ? null : new NftAvatarTarget(_descriptor);
            if (_backupDisplayAvatar != _descriptor)
            {
                _backupDisplayAvatar = _descriptor;
                _backupDisplayName = _target == null ? string.Empty : string.Format(
                    "{0} ({1})", _target.RootGameObject.name,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                _restoreResult = null;
            }
            BuildBehaviorList();
            _pendingMeshes.Clear();
            if (_target != null)
            {
                ReadPendingMeshes();
                Analyze();
            }
            RefreshBlinkLocks();
            BuildBackupChoices();
            Repaint();
        }

        private void ReadPendingMeshes()
        {
            SerializedProperty meshes = _target.FaceTrackingMeshes;
            if (meshes == null)
            {
                return;
            }
            _target.SerializedObject.Update();
            for (int i = 0; i < meshes.arraySize; i++)
            {
                SkinnedMeshRenderer renderer = meshes.GetArrayElementAtIndex(i).objectReferenceValue as SkinnedMeshRenderer;
                if (renderer != null && !_pendingMeshes.Contains(renderer))
                {
                    _pendingMeshes.Add(renderer);
                }
            }
        }

        private void Analyze()
        {
            _analysisCanceled = !_analyzer.Analyze(_target);
            _diagnostics.Rebuild(_target, _analyzer);
            BuildMappings();
            UpdateOverviewCache();
            Repaint();
        }

        private void DetectMeshes()
        {
            if (_target == null)
            {
                return;
            }
            List<SkinnedMeshRenderer> detected = NftFaceMeshDetector.Detect(_target);
            _pendingMeshes.Clear();
            _pendingMeshes.AddRange(detected);
            Repaint();
        }

        private void ApplyMeshes()
        {
            if (_target == null || EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing)
            {
                return;
            }
            SerializedObject serialized = _target.SerializedObject;
            serialized.Update();
            SerializedProperty meshes = serialized.FindProperty(NftSdkFields.FaceTrackingMeshes);
            if (meshes == null)
            {
                return;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(ApplyMeshUndo);
            Undo.RecordObject(_target.Descriptor, ApplyMeshUndo);
            meshes.arraySize = _pendingMeshes.Count;
            for (int i = 0; i < _pendingMeshes.Count; i++)
            {
                meshes.GetArrayElementAtIndex(i).objectReferenceValue = _pendingMeshes[i];
            }
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            QueueRebuild();
        }

        private void OnGUI()
        {
            EditorGUI.BeginDisabledGroup(IsPreviewing);
            VRCAvatarDescriptor selected = EditorGUILayout.ObjectField(
                AvatarLabel, _descriptor, typeof(VRCAvatarDescriptor), true) as VRCAvatarDescriptor;
            Rect avatarRect = GUILayoutUtility.GetLastRect();
            Event current = Event.current;
            if (avatarRect.Contains(current.mousePosition) &&
                (current.type == EventType.DragUpdated || current.type == EventType.DragPerform))
            {
                foreach (UnityEngine.Object dragged in DragAndDrop.objectReferences)
                {
                    GameObject gameObject = dragged as GameObject;
                    if (gameObject == null)
                    {
                        continue;
                    }
                    VRCAvatarDescriptor dropped = gameObject.GetComponent<VRCAvatarDescriptor>();
                    if (dropped == null)
                    {
                        continue;
                    }
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (current.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        selected = dropped;
                    }
                    current.Use();
                    break;
                }
            }
            if (selected != _descriptor)
            {
                _preview.StopAndRestore();
                _descriptor = selected;
                _presets.ClearRememberedBlinkName();
                QueueRebuild();
            }
            EditorGUI.EndDisabledGroup();

            int nextTab = GUILayout.Toolbar(_tab, Tabs);
            if (nextTab != _tab)
            {
                _highlightC03 = false;
                _tab = nextTab;
            }
            DrawPreviewStrip();
            if (IsPreviewing)
            {
                Color previous = GUI.backgroundColor;
                GUI.backgroundColor = PreviewColor;
                EditorGUILayout.HelpBox("プレビュー中: 保存・適用・対象変更は無効です", MessageType.Error);
                GUI.backgroundColor = previous;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Play Mode 中は編集とプレビューを行えません。", MessageType.Info);
            }
            if (_target == null)
            {
                EditorGUILayout.HelpBox("VRCAvatarDescriptor を持つアバターを指定してください。", MessageType.Info);
                return;
            }
            if (_tab == 0)
            {
                _overviewScroll = EditorGUILayout.BeginScrollView(_overviewScroll);
                EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
                DrawBasicSettings();
                DrawMeshSection();
                DrawPresets();
                DrawVisemeDampen();
                EditorGUI.EndDisabledGroup();
                DrawDiagnostics();
                DrawC03();
                EditorGUILayout.EndScrollView();
            }
            else if (_tab == 1)
            {
                DrawTrackingKeys();
            }
            else if (_tab == 2)
            {
                DrawVisemes();
            }
            else if (_tab == 3)
            {
                DrawBehaviorsTab();
            }
            else if (_tab == 4)
            {
                DrawBackups();
            }
        }

        private void BuildMappings()
        {
            if (_target == null)
            {
                return;
            }
            SerializedProperty sets = _target.BlendshapesSetList;
            int count = sets == null ? 0 : sets.arraySize;
            _setNames = new string[count];
            for (int i = 0; i < count; i++)
            {
                _setNames[i] = sets.GetArrayElementAtIndex(i)
                    .FindPropertyRelative(NftSdkFields.SetName).stringValue;
            }
            _selectedSet = Mathf.Clamp(_selectedSet, 0, Mathf.Max(0, count - 1));
            if (count > 0)
            {
                _keyRows = NftMappingPlanner.PlanKeys(_target, _analyzer, _selectedSet);
                _visemeSetRows = NftMappingPlanner.PlanVisemes(_target, _analyzer,
                    _selectedSet, false);
            }
            else
            {
                _keyRows.Clear();
                _visemeSetRows.Clear();
            }
            _visemeLipRows = NftMappingPlanner.PlanVisemes(_target, _analyzer,
                _selectedSet, true);
            PreparePickers(_keyRows, false);
            PreparePickers(_visemeSetRows, false);
            PreparePickers(_visemeLipRows, true);
            RefreshBehaviorChoices();
        }

        private void UpdateOverviewCache()
        {
            if (_target == null)
            {
                return;
            }
            int meshes = _target.FaceTrackingMeshes == null ? 0 : _target.FaceTrackingMeshes.arraySize;
            int sets = _target.BlendshapesSetList == null ? 0 : _target.BlendshapesSetList.arraySize;
            int behaviors = _target.ParameterBehaviors == null ? 0 : _target.ParameterBehaviors.arraySize;
            _summaryLabel = string.Format("メッシュ: {0} 件 / セット: {1} 件 / Behavior: {2} 件",
                meshes, sets, behaviors);
            _incompleteVisemes = !NftSettingPresets.HasCompleteVisemes(_target.SerializedObject);
            SerializedProperty allKeys = _target.SerializedObject.FindProperty(
                NftSdkFields.UseAllTrackingKeys);
            _useAllTrackingKeys = allKeys != null && allKeys.boolValue;
            _recommendedMatches = _presets.CountDifferences(_target, true,
                _presetDifferences) == 0;
            _eyeOnlyMatches = _presets.CountDifferences(_target, false,
                _presetDifferences) == 0;
        }

        private void QueueRowLabelRefresh()
        {
            if (_rowLabelsQueued)
            {
                return;
            }
            _rowLabelsQueued = true;
            EditorApplication.delayCall += RefreshRowLabels;
        }

        private void RefreshRowLabels()
        {
            _rowLabelsQueued = false;
            RefreshLabels(_keyRows);
            RefreshLabels(_visemeSetRows);
            RefreshLabels(_visemeLipRows);
            Repaint();
        }

        private static void RefreshLabels(List<NftMappingRow> rows)
        {
            foreach (NftMappingRow row in rows)
            {
                row.UpdateLabels();
            }
        }

        private void PreparePickers(List<NftMappingRow> rows, bool lipSync)
        {
            List<string> all = new List<string>();
            all.Add("（選択）");
            if (lipSync)
            {
                foreach (NftBlendShapeEntry entry in _analyzer.VisemeEntries)
                {
                    if (!entry.IsExcluded && entry.MaxDelta > 1e-6f)
                    {
                        all.Add(entry.Name);
                    }
                }
            }
            else
            {
                foreach (NftBlendShapePoolEntry entry in _analyzer.CandidatePool)
                {
                    if (entry.PrimaryEntry.MaxDelta > 1e-6f)
                    {
                        all.Add(entry.Name);
                    }
                }
            }
            string[] names = all.ToArray();
            foreach (NftMappingRow row in rows)
            {
                row.AllPickerNames = names;
                FilterPickerNames(row);
                List<string> candidates = new List<string>();
                candidates.Add("候補");
                foreach (NftMappingCandidate candidate in row.Candidates)
                {
                    candidates.Add(candidate.Shape.Name);
                }
                row.CandidateNames = candidates.ToArray();
            }
        }

        private void QueuePickerRefresh()
        {
            if (_pickerRefreshQueued)
            {
                return;
            }
            _pickerRefreshQueued = true;
            EditorApplication.delayCall += RefreshPickers;
        }

        private void RefreshPickers()
        {
            _pickerRefreshQueued = false;
            RefreshPickers(_keyRows);
            RefreshPickers(_visemeSetRows);
            RefreshPickers(_visemeLipRows);
            Repaint();
        }

        private static void RefreshPickers(List<NftMappingRow> rows)
        {
            foreach (NftMappingRow row in rows)
            {
                FilterPickerNames(row);
            }
        }

        private static void FilterPickerNames(NftMappingRow row)
        {
            List<string> filtered = new List<string>();
            filtered.Add("（選択）");
            if (row.AllPickerNames != null)
            {
                for (int i = 1; i < row.AllPickerNames.Length; i++)
                {
                    string name = row.AllPickerNames[i];
                    if (string.IsNullOrEmpty(row.PickerSearch) ||
                        name.IndexOf(row.PickerSearch,
                            System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        filtered.Add(name);
                    }
                }
            }
            row.PickerNames = filtered.ToArray();
            row.PickerIndex = 0;
        }

        private void DrawSetBar()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(IsPreviewing || _setNames.Length == 0);
            int selected = _selectedSet;
            if (_setNames.Length > 0)
            {
                selected = EditorGUILayout.Popup("対象セット", _selectedSet, _setNames);
            }
            else
            {
                EditorGUILayout.LabelField("対象セット", "（なし）");
            }
            if (selected != _selectedSet)
            {
                _preview.StopAndRestore();
                _selectedSet = selected;
                QueueRebuild();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUI.BeginDisabledGroup(IsPreviewing ||
                EditorApplication.isPlayingOrWillChangePlaymode || _setNames.Length >= 128);
            if (GUILayout.Button("セットを追加", GUILayout.Width(110f)))
            {
                if (NftMappingApplier.AddSet(_target))
                {
                    _selectedSet = _setNames.Length;
                    QueueRebuild();
                }
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawTrackingKeys()
        {
            DrawSetBar();
            if (_target.FaceTrackingMeshes == null || _target.FaceTrackingMeshes.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "先に概要タブで「メッシュ一覧を反映」を押してください。", MessageType.Info);
                return;
            }
            if (_setNames.Length == 0)
            {
                EditorGUILayout.HelpBox("セットを追加してください。", MessageType.Info);
                return;
            }
            _rowFilter = GUILayout.Toolbar(_rowFilter, RowFilters);
            _regionFilter = EditorGUILayout.Popup("部位", _regionFilter, Regions);
            _search = EditorGUILayout.TextField("検索", _search);
            _overwrite = EditorGUILayout.Toggle("既存の割り当てを上書き", _overwrite);
            EditorGUI.BeginDisabledGroup(IsPreviewing || EditorApplication.isPlayingOrWillChangePlaymode);
            if (GUILayout.Button("チェック項目を適用"))
            {
                if (NftMappingApplier.ApplyKeys(_target, _selectedSet, _keyRows, _overwrite))
                {
                    QueueRebuild();
                }
            }
            EditorGUI.EndDisabledGroup();
            DrawRows(_keyRows, false);
        }

        private void DrawVisemes()
        {
            int previous = _visemeTarget;
            EditorGUI.BeginDisabledGroup(IsPreviewing);
            _visemeTarget = GUILayout.Toolbar(_visemeTarget, VisemeTargets);
            EditorGUI.EndDisabledGroup();
            if (previous != _visemeTarget)
            {
                _scroll = Vector2.zero;
            }
            bool lipSync = _visemeTarget == 1;
            if (!lipSync)
            {
                DrawSetBar();
                if (_target.FaceTrackingMeshes == null || _target.FaceTrackingMeshes.arraySize == 0)
                {
                    EditorGUILayout.HelpBox(
                        "先に概要タブで「メッシュ一覧を反映」を押してください。", MessageType.Info);
                    return;
                }
                if (_setNames.Length == 0)
                {
                    EditorGUILayout.HelpBox("セットを追加してください。", MessageType.Info);
                    return;
                }
                EditorGUI.BeginDisabledGroup(IsPreviewing || EditorApplication.isPlayingOrWillChangePlaymode);
                if (GUILayout.Button("LipSync からコピー"))
                {
                    if (NftMappingApplier.CopyFromLipSync(_target, _selectedSet))
                    {
                        QueueRebuild();
                    }
                }
                EditorGUI.EndDisabledGroup();
            }
            else
            {
                SerializedProperty mesh = _target.SerializedObject.FindProperty(
                    NftSdkFields.VisemeSkinnedMesh);
                if (mesh == null || mesh.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox("LipSync の VisemeSkinnedMesh が未設定です。",
                        MessageType.Info);
                    return;
                }
            }
            _overwrite = EditorGUILayout.Toggle("既存の割り当てを上書き", _overwrite);
            EditorGUI.BeginDisabledGroup(IsPreviewing || EditorApplication.isPlayingOrWillChangePlaymode);
            if (GUILayout.Button("チェック項目を適用"))
            {
                if (NftMappingApplier.ApplyVisemes(_target, _selectedSet,
                    lipSync ? _visemeLipRows : _visemeSetRows, _overwrite, lipSync))
                {
                    QueueRebuild();
                }
            }
            EditorGUI.EndDisabledGroup();
            DrawRows(lipSync ? _visemeLipRows : _visemeSetRows, true);
        }

        private void DrawRows(List<NftMappingRow> rows, bool viseme)
        {
            _exitGuiAfterPresetDialog = false;
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (NftMappingRow row in rows)
            {
                if (!ShowRow(row, viseme))
                {
                    continue;
                }
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginDisabledGroup(IsPreviewing ||
                    EditorApplication.isPlayingOrWillChangePlaymode);
                row.Checked = EditorGUILayout.Toggle(row.Checked, GUILayout.Width(20f));
                EditorGUI.EndDisabledGroup();
                bool active = IsPreviewing && _preview.ActiveIndex == row.Index &&
                    _preview.ActiveViseme == viseme &&
                    (!viseme || _preview.ActiveLipSync == (_visemeTarget == 1));
                EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
                bool toggled = GUILayout.Toggle(active, "▶", EditorStyles.miniButton,
                    GUILayout.Width(30f));
                EditorGUI.EndDisabledGroup();
                if (toggled != active)
                {
                    TogglePreview(row, rows, viseme, active);
                }
                EditorGUILayout.LabelField(row.Label, EditorStyles.boldLabel);
                if (!viseme && !_useAllTrackingKeys &&
                    !NftKeyCatalog.Keys[row.Index].IsBasic)
                {
                    EditorGUILayout.LabelField("[全キー有効化が必要]");
                }
                EditorGUILayout.EndHorizontal();
                EditorGUI.BeginDisabledGroup(IsPreviewing ||
                    EditorApplication.isPlayingOrWillChangePlaymode);
                EditorGUILayout.LabelField(row.CurrentLabel);
                EditorGUILayout.LabelField(row.PendingLabel);
                if (!string.IsNullOrEmpty(row.Badge))
                {
                    EditorGUILayout.LabelField(row.Badge);
                }
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("形状検索", GUILayout.Width(60f));
                string pickerSearch = EditorGUILayout.TextField(row.PickerSearch,
                    GUILayout.Width(120f));
                if (pickerSearch != row.PickerSearch)
                {
                    row.PickerSearch = pickerSearch;
                    QueuePickerRefresh();
                }
                row.PickerIndex = EditorGUILayout.Popup(row.PickerIndex,
                    row.PickerNames, GUILayout.Width(190f));
                if (GUILayout.Button("選択", GUILayout.Width(50f)) && row.PickerIndex > 0)
                {
                    row.PendingName = row.PickerNames[row.PickerIndex];
                    row.Manual = true;
                    row.Checked = true;
                    ResetCandidateMetadata(row);
                    QueueRowLabelRefresh();
                }
                if (GUILayout.Button("×", GUILayout.Width(30f)))
                {
                    row.PendingName = string.Empty;
                    row.Manual = true;
                    row.Checked = true;
                    ResetCandidateMetadata(row);
                    QueueRowLabelRefresh();
                }
                row.CandidateIndex = EditorGUILayout.Popup(row.CandidateIndex,
                    row.CandidateNames, GUILayout.Width(170f));
                if (row.CandidateIndex > 0)
                {
                    NftMappingCandidate candidate = row.Candidates[row.CandidateIndex - 1];
                    row.PendingName = candidate.Shape.Name;
                    row.Manual = true;
                    row.Checked = true;
                    row.Score = candidate.Score;
                    row.SharedSides = candidate.SharedSides;
                    row.NearZero = candidate.NearZero && !(viseme && row.Index == 0);
                    row.Reverse = candidate.Reverse;
                    row.MeshCount = candidate.Shape.MeshCount;
                    row.NonStandardFrameWeight = !Mathf.Approximately(
                        candidate.Shape.PrimaryEntry.LastFrameWeight, 100f);
                    QueueRowLabelRefresh();
                    row.CandidateIndex = 0;
                }
                EditorGUILayout.EndHorizontal();
                EditorGUI.EndDisabledGroup();
                if (!viseme || _visemeTarget == 0)
                {
                    EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
                    float multiplier = EditorGUILayout.FloatField("倍率", row.PendingMultiplier);
                    if (!Mathf.Approximately(multiplier, row.PendingMultiplier))
                    {
                        row.PendingMultiplier = Mathf.Clamp(multiplier, 0f, 10f);
                        row.MultiplierEdited = true;
                        row.Checked = true;
                        if (IsPreviewing && _preview.ActiveIndex == row.Index &&
                            _preview.ActiveViseme == viseme)
                        {
                            UpdatePreview();
                        }
                    }
                    EditorGUI.EndDisabledGroup();
                }
                EditorGUI.BeginDisabledGroup(IsPreviewing ||
                    EditorApplication.isPlayingOrWillChangePlaymode);
                if (!viseme && row.SharedSides)
                {
                    DrawRowPairPreset(row);
                }
                if (!viseme && row.HasMultiplierSuggestion)
                {
                    EditorGUILayout.LabelField(row.MultiplierHint);
                    EditorGUI.BeginDisabledGroup(IsPreviewing ||
                        EditorApplication.isPlayingOrWillChangePlaymode ||
                        string.IsNullOrEmpty(row.CurrentName) ||
                        row.CurrentName != row.PendingName);
                    if (GUILayout.Button("提案を反映"))
                    {
                        if (NftMappingApplier.ApplyMultiplierSuggestion(_target, _selectedSet, row))
                        {
                            QueueRebuild();
                        }
                    }
                    EditorGUI.EndDisabledGroup();
                }
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
            if (_exitGuiAfterPresetDialog)
            {
                GUIUtility.ExitGUI();
            }
        }

        private void DrawPreviewStrip()
        {
            EditorGUILayout.BeginHorizontal();
            float weight = EditorGUILayout.Slider("プレビュー重み", _previewWeight, 0f, 1f);
            EditorGUILayout.LabelField("左右同時", GUILayout.Width(60f));
            bool both = EditorGUILayout.Toggle(_previewBothSides, GUILayout.Width(20f));
            EditorGUI.BeginDisabledGroup(!IsPreviewing);
            if (GUILayout.Button("停止", GUILayout.Width(50f)))
            {
                _preview.StopAndRestore();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            if (!Mathf.Approximately(weight, _previewWeight) || both != _previewBothSides)
            {
                _previewWeight = weight;
                _previewBothSides = both;
                UpdatePreview();
            }
        }

        private void TogglePreview(NftMappingRow row, List<NftMappingRow> rows,
            bool viseme, bool wasActive)
        {
            if (wasActive)
            {
                _preview.StopAndRestore();
                return;
            }
            NftMappingRow pair = GetPair(row, rows, viseme);
            _preview.Begin(_target, row, pair, viseme, viseme && _visemeTarget == 1,
                _previewWeight, _previewBothSides);
        }

        private void UpdatePreview()
        {
            if (!IsPreviewing)
            {
                return;
            }
            List<NftMappingRow> rows = _preview.ActiveViseme ?
                (_preview.ActiveLipSync ? _visemeLipRows : _visemeSetRows) : _keyRows;
            if (_preview.ActiveIndex < 0 || _preview.ActiveIndex >= rows.Count)
            {
                _preview.StopAndRestore();
                return;
            }
            NftMappingRow row = rows[_preview.ActiveIndex];
            _preview.Update(_previewWeight, _previewBothSides, row,
                GetPair(row, rows, _preview.ActiveViseme));
        }

        private static NftMappingRow GetPair(NftMappingRow row,
            List<NftMappingRow> rows, bool viseme)
        {
            if (viseme)
            {
                return null;
            }
            NftKeyInfo key = NftKeyCatalog.Keys[row.Index];
            NftKeyInfo pair = NftKeyCatalog.Find(key.PairKey);
            return pair != null && pair.Index < rows.Count ? rows[pair.Index] : null;
        }

        private bool ShowRow(NftMappingRow row, bool viseme)
        {
            if (viseme)
            {
                return true;
            }
            string currentName = row.CurrentName ?? string.Empty;
            string pendingName = !row.Manual && string.IsNullOrEmpty(row.PendingName) ?
                currentName : row.PendingName ?? string.Empty;
            if (_rowFilter == 1 && pendingName == currentName &&
                Mathf.Approximately(row.PendingMultiplier, row.CurrentMultiplier))
            {
                return false;
            }
            if (_rowFilter == 2 && !string.IsNullOrEmpty(row.CurrentName))
            {
                return false;
            }
            if (!viseme && _regionFilter > 0 &&
                (int)row.Category != _regionFilter - 1)
            {
                return false;
            }
            return string.IsNullOrEmpty(_search) ||
                row.Label.IndexOf(_search, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                pendingName.IndexOf(_search,
                    System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ResetCandidateMetadata(NftMappingRow row)
        {
            row.Score = 0f;
            row.SharedSides = false;
            row.NearZero = false;
            row.Reverse = false;
            row.MeshCount = 0;
            row.NonStandardFrameWeight = false;
            row.HasMultiplierSuggestion = false;
        }

        private void DrawBasicSettings()
        {
            SerializedObject serialized = _target.SerializedObject;
            serialized.Update();
            string previousEyelidType = NftSdkFields.GetEnumName(serialized.FindProperty(
                NftSdkFields.EyeLookEyelidType));
            EditorGUILayout.LabelField("基本設定", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            DrawProperty(serialized, NftSdkFields.EnableFaceTracking);
            DrawProperty(serialized, NftSdkFields.UseAllTrackingKeys);
            DrawProperty(serialized, NftSdkFields.EnableEyeLook);
            DrawProperty(serialized, NftSdkFields.EyeLookGazeMode);
            DrawProperty(serialized, NftSdkFields.EyeLookEyelidType);
            DrawProperty(serialized, NftSdkFields.LipSync);
            DrawProperty(serialized, NftSdkFields.VisemeDampenMode);
            DrawProperty(serialized, NftSdkFields.VisemeDampenAmount);
            if (EditorGUI.EndChangeCheck())
            {
                string eyelidType = NftSdkFields.GetEnumName(serialized.FindProperty(
                    NftSdkFields.EyeLookEyelidType));
                if (previousEyelidType == "Blendshapes" && eyelidType != "Blendshapes")
                {
                    _presets.RememberBlinkName(serialized);
                }
                serialized.ApplyModifiedProperties();
                QueueRebuild();
            }
            EditorGUILayout.LabelField(_summaryLabel);
        }

        private static void DrawProperty(SerializedObject serialized, string path)
        {
            SerializedProperty property = serialized.FindProperty(path);
            if (property != null)
            {
                EditorGUILayout.PropertyField(property);
            }
        }

        private void DrawPresets()
        {
            EditorGUILayout.LabelField("プリセット", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            bool dialogShown = false;
            if (GUILayout.Button("フェイストラッキング推奨"))
            {
                if (_presets.Apply(_target, true))
                {
                    QueueRebuild();
                }
                dialogShown = _presets.LastDialogShown;
            }
            if (GUILayout.Button("視線とまぶたのみ"))
            {
                if (_presets.Apply(_target, false))
                {
                    QueueRebuild();
                }
                dialogShown = _presets.LastDialogShown;
            }
            EditorGUILayout.EndHorizontal();
            if (dialogShown)
            {
                GUIUtility.ExitGUI();
            }
            if (_incompleteVisemes)
            {
                EditorGUILayout.HelpBox(NftSettingPresets.IncompleteLipSync, MessageType.Info);
            }
            if (_recommendedMatches || _eyeOnlyMatches)
            {
                EditorGUILayout.LabelField("すでに推奨設定と一致しています。");
            }
        }

        private void DrawVisemeDampen()
        {
            EditorGUILayout.LabelField("Viseme Dampen 補助", EditorStyles.boldLabel);
            SerializedObject serialized = _target.SerializedObject;
            serialized.Update();
            EditorGUI.BeginChangeCheck();
            DrawProperty(serialized, NftSdkFields.VisemeDampenMode);
            SerializedProperty amount = serialized.FindProperty(NftSdkFields.VisemeDampenAmount);
            if (amount != null)
            {
                amount.floatValue = EditorGUILayout.Slider("Viseme Dampen Amount",
                    amount.floatValue, 0f, 1f);
            }
            if (EditorGUI.EndChangeCheck())
            {
                serialized.ApplyModifiedProperties();
                QueueRebuild();
            }
            bool all = serialized.FindProperty(NftSdkFields.UseAllTrackingKeys).boolValue;
            bool lip = NftSdkFields.GetEnumName(serialized.FindProperty(NftSdkFields.LipSync)) ==
                "VisemeBlendShapeFaceTracking";
            EditorGUILayout.LabelField(all ? "[✓] Use All Tracking Keys が有効" :
                "[✗] Use All Tracking Keys が有効");
            EditorGUILayout.LabelField(lip ? "[✓] LipSync が Viseme BlendShape Face Tracking" :
                "[✗] LipSync が Viseme BlendShape Face Tracking");
            bool complete = NftSettingPresets.HasCompleteVisemes(serialized);
            EditorGUI.BeginDisabledGroup(!complete);
            if (GUILayout.Button("前提をそろえる"))
            {
                if (_presets.AlignVisemeDampen(_target))
                {
                    QueueRebuild();
                }
            }
            EditorGUI.EndDisabledGroup();
            if (!complete)
            {
                EditorGUILayout.HelpBox(
                    "VisemeBlendShapes の 15 スロットが未設定のため前提をそろえられません。",
                    MessageType.Info);
            }
        }

        private void DrawDiagnostics()
        {
            EditorGUILayout.LabelField("診断", EditorStyles.boldLabel);
            foreach (NftDiagnosticItem item in _diagnostics.Items)
            {
                EditorGUILayout.HelpBox(item.Content.text, item.Level);
                if (item.Id == "D6")
                {
                    EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
                    if (GUILayout.Button("推奨値に変更"))
                    {
                        FixGazeMode();
                    }
                    EditorGUI.EndDisabledGroup();
                }
                if (item.Id == "D8" && item.MeshToAdd != null)
                {
                    EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
                    if (GUILayout.Button("メッシュを追加"))
                    {
                        AddFaceMesh(item.MeshToAdd);
                    }
                    EditorGUI.EndDisabledGroup();
                }
                if (item.Id == "D11")
                {
                    if (GUILayout.Button("C03 欄へ移動"))
                    {
                        _tab = 0;
                        _overviewScroll.y = 100000f;
                        _highlightC03 = true;
                        Repaint();
                    }
                }
            }
        }

        private void FixGazeMode()
        {
            SerializedObject serialized = _target.SerializedObject;
            serialized.Update();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Fix NFT Eye Gaze Mode");
            Undo.RecordObject(_target.Descriptor, "Fix NFT Eye Gaze Mode");
            // NOTE: 目ボーンの設定状態に応じた列挙値を名前で選び、値の並びへの依存を避ける。
            NftSdkFields.SetEnumByName(serialized.FindProperty(NftSdkFields.EyeLookGazeMode),
                _target.ConfiguredLeftEye != null && _target.ConfiguredRightEye != null ?
                    "Both" : "FaceTracking");
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            QueueRebuild();
        }

        private void AddFaceMesh(SkinnedMeshRenderer renderer)
        {
            SerializedObject serialized = _target.SerializedObject;
            serialized.Update();
            SerializedProperty meshes = serialized.FindProperty(NftSdkFields.FaceTrackingMeshes);
            if (meshes == null || meshes.arraySize >= 16)
            {
                return;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add NFT Face Tracking Mesh");
            Undo.RecordObject(_target.Descriptor, "Add NFT Face Tracking Mesh");
            meshes.InsertArrayElementAtIndex(meshes.arraySize);
            meshes.GetArrayElementAtIndex(meshes.arraySize - 1).objectReferenceValue = renderer;
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            QueueRebuild();
        }

        private void DrawMeshSection()
        {
            EditorGUILayout.LabelField("対象メッシュ", EditorStyles.boldLabel);
            for (int i = 0; i < _pendingMeshes.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                SkinnedMeshRenderer changed = EditorGUILayout.ObjectField(
                    MeshLabel, _pendingMeshes[i], typeof(SkinnedMeshRenderer), true) as SkinnedMeshRenderer;
                if (changed != _pendingMeshes[i])
                {
                    _pendingMeshes[i] = changed;
                }
                if (GUILayout.Button("削除", GUILayout.Width(64f)))
                {
                    _pendingMeshes.RemoveAt(i);
                    EditorGUILayout.EndHorizontal();
                    break;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUI.BeginDisabledGroup(_pendingMeshes.Count >= 16);
            if (GUILayout.Button("追加"))
            {
                _pendingMeshes.Add(null);
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("再検出"))
            {
                EditorApplication.delayCall += DetectMeshes;
            }
            EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
            if (GUILayout.Button("メッシュ一覧を反映"))
            {
                ApplyMeshes();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            if (_analysisCanceled)
            {
                EditorGUILayout.HelpBox("解析を中断しました。", MessageType.Warning);
                if (GUILayout.Button("再解析"))
                {
                    EditorApplication.delayCall += Analyze;
                }
            }
        }

        private void RefreshBlinkLocks()
        {
            _blinkLocks = _target == null ? new PATBlinkLockForNFT[0] :
                _target.RootGameObject.GetComponentsInChildren<PATBlinkLockForNFT>(true);
            _blinkSyncName = null;
            _blinkSyncMessage = null;
            if (_target == null || _blinkLocks.Length != 1 || _blinkLocks[0] == null)
            {
                return;
            }
            string rememberedName = _presets.RememberedBlinkName;
            if (!string.IsNullOrEmpty(rememberedName) &&
                rememberedName.IndexOf("blink", StringComparison.OrdinalIgnoreCase) < 0 &&
                !_blinkLocks[0].blinkBlendShapes.Contains(rememberedName))
            {
                _blinkSyncName = rememberedName;
            }
            if (_blinkSyncName == null)
            {
                SerializedObject serialized = _target.SerializedObject;
                serialized.Update();
                SerializedProperty meshProperty = serialized.FindProperty(
                    NftSdkFields.EyeLookEyelidsSkinnedMesh);
                SerializedProperty indices = serialized.FindProperty(
                    NftSdkFields.EyeLookEyelidsBlendshapes);
                SkinnedMeshRenderer renderer = meshProperty == null ? null :
                    meshProperty.objectReferenceValue as SkinnedMeshRenderer;
                Mesh mesh = renderer == null ? null : renderer.sharedMesh;
                if (mesh != null && indices != null && indices.arraySize > 0)
                {
                    int index = indices.GetArrayElementAtIndex(0).intValue;
                    if (index >= 0 && index < mesh.blendShapeCount)
                    {
                        _blinkSyncName = mesh.GetBlendShapeName(index);
                    }
                }
            }
            if (string.IsNullOrEmpty(_blinkSyncName) ||
                _blinkSyncName.IndexOf("blink", StringComparison.OrdinalIgnoreCase) >= 0 ||
                _blinkLocks[0].blinkBlendShapes.Contains(_blinkSyncName))
            {
                _blinkSyncName = null;
                return;
            }
            _blinkSyncMessage = string.Format(
                "まばたきブレンドシェイプ名 '{0}' は自動で検出されないため、PAT Blink Lock For NFT への登録をおすすめします。",
                _blinkSyncName);
        }

        private void DrawC03()
        {
            Color previous = GUI.backgroundColor;
            if (_highlightC03)
            {
                GUI.backgroundColor = C03HighlightColor;
            }
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("C03_Blink Lock For NFT", EditorStyles.boldLabel);
            EditorGUILayout.EndVertical();
            GUI.backgroundColor = previous;
            EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
            if (_blinkLocks.Length == 0)
            {
                EditorGUILayout.LabelField("アバターに PAT Blink Lock For NFT がありません。");
                if (GUILayout.Button("追加"))
                {
                    EditorApplication.delayCall += AddBlinkLock;
                }
            }
            else
            {
                PATBlinkLockForNFT first = _blinkLocks[0];
                if (_blinkLocks.Length >= 2)
                {
                    EditorGUILayout.HelpBox(
                        "PAT Blink Lock For NFT が 2 つ以上付いています。1 つにしてください。",
                        MessageType.Error);
                }
                else if (first != null && first.gameObject == _target.RootGameObject)
                {
                    EditorGUILayout.LabelField("アバタールートに装着済みです。");
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "アバタールート以外のオブジェクトに付いています。ルートに置くことをおすすめします。",
                        MessageType.Warning);
                }
                if (GUILayout.Button("選択"))
                {
                    EditorApplication.delayCall += SelectBlinkLock;
                }
                if (_blinkSyncMessage != null)
                {
                    EditorGUILayout.HelpBox(_blinkSyncMessage, MessageType.Info);
                    if (GUILayout.Button("まばたきブレンドシェイプ名を追加"))
                    {
                        EditorApplication.delayCall += AddBlinkName;
                    }
                }
            }
            EditorGUI.EndDisabledGroup();
        }

        private void AddBlinkLock()
        {
            if (_target == null || _blinkLocks.Length != 0 || IsPreviewing ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add PAT Blink Lock For NFT");
            Undo.AddComponent<PATBlinkLockForNFT>(_target.RootGameObject);
            Undo.CollapseUndoOperations(group);
            RefreshBlinkLocks();
            QueueRebuild();
        }

        private void SelectBlinkLock()
        {
            if (_blinkLocks.Length == 0 || _blinkLocks[0] == null || IsPreviewing ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            Selection.activeObject = _blinkLocks[0];
            EditorGUIUtility.PingObject(_blinkLocks[0]);
            RefreshBlinkLocks();
        }

        private void AddBlinkName()
        {
            if (_blinkLocks.Length != 1 || _blinkLocks[0] == null ||
                string.IsNullOrEmpty(_blinkSyncName) || IsPreviewing ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            SerializedObject serialized = new SerializedObject(_blinkLocks[0]);
            serialized.Update();
            SerializedProperty names = serialized.FindProperty("blinkBlendShapes");
            if (names == null || _blinkLocks[0].blinkBlendShapes.Contains(_blinkSyncName))
            {
                return;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add Blink Blend Shape Name");
            Undo.RecordObject(_blinkLocks[0], "Add Blink Blend Shape Name");
            names.arraySize++;
            names.GetArrayElementAtIndex(names.arraySize - 1).stringValue = _blinkSyncName;
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            RefreshBlinkLocks();
            Repaint();
        }

        private void RefreshBackups()
        {
            if (this == null)
            {
                return;
            }
            // NOTE: アセット検索は描画のたびに行わず、初期化・保存・手動更新時にだけ行う。
            _backups = NftBackupComparer.FindAll();
            BuildBackupChoices();
            Repaint();
        }

        private void BuildBackupChoices()
        {
            List<string> names = new List<string>();
            List<NftSettingBackupAsset> filtered = new List<NftSettingBackupAsset>();
            string path = _target == null ? null :
                NftBackupWriter.AvatarPath(_target.RootGameObject.transform);
            foreach (NftSettingBackupAsset backup in _backups)
            {
                if (backup != null && (_showAllBackups || backup.AvatarPath == path))
                {
                    filtered.Add(backup);
                    names.Add(backup.DisplayName);
                }
            }
            _visibleBackups = filtered;
            _backupNames = names.ToArray();
            _backupSelection = Mathf.Clamp(_backupSelection, 0,
                Mathf.Max(0, _backupNames.Length - 1));
            RefreshBackupDiffs();
        }

        private List<NftSettingBackupAsset> _visibleBackups = new List<NftSettingBackupAsset>();

        private void RefreshBackupDiffs()
        {
            _backupDiffs = _target == null || _visibleBackups.Count == 0 ?
                new List<NftBackupDiff>() : NftBackupComparer.Compare(_target,
                    _visibleBackups[_backupSelection], _backupSections);
            Repaint();
        }

        private void DrawBackups()
        {
            EditorGUILayout.LabelField("バックアップを作成", EditorStyles.boldLabel);
            _backupFolder = EditorGUILayout.TextField("保存先フォルダ", _backupFolder);
            _backupSubfolder = EditorGUILayout.TextField("サブフォルダ", _backupSubfolder);
            _backupDisplayName = EditorGUILayout.TextField("表示名", _backupDisplayName);
            EditorGUI.BeginDisabledGroup(IsPreviewing || EditorApplication.isPlayingOrWillChangePlaymode);
            if (GUILayout.Button("バックアップを保存"))
            {
                EditorApplication.delayCall += SaveBackup;
            }
            EditorGUI.EndDisabledGroup();
            if (!string.IsNullOrEmpty(_backupMessage))
            {
                EditorGUILayout.LabelField(_backupMessage);
            }
            EditorGUILayout.LabelField("保存済みバックアップ", EditorStyles.boldLabel);
            bool showAll = EditorGUILayout.Toggle("すべて表示", _showAllBackups);
            if (showAll != _showAllBackups)
            {
                _showAllBackups = showAll;
                EditorApplication.delayCall += BuildBackupChoices;
            }
            if (GUILayout.Button("一覧を更新"))
            {
                EditorApplication.delayCall += RefreshBackups;
            }
            if (_visibleBackups.Count == 0)
            {
                EditorGUILayout.LabelField("このアバターのバックアップはありません。");
                return;
            }
            int selection = EditorGUILayout.Popup("バックアップ", _backupSelection, _backupNames);
            if (selection != _backupSelection)
            {
                _backupSelection = selection;
                EditorApplication.delayCall += RefreshBackupDiffs;
            }
            EditorGUILayout.LabelField("差分と復元", EditorStyles.boldLabel);
            DrawBackupSection(0, "Face Tracking");
            DrawBackupSection(1, "Eye Look");
            DrawBackupSection(2, "LipSync");
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("項目", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("バックアップ", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("現在値", EditorStyles.boldLabel);
            EditorGUILayout.EndHorizontal();
            foreach (NftBackupDiff diff in _backupDiffs)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(diff.Path);
                EditorGUILayout.LabelField(diff.Saved);
                EditorGUILayout.LabelField(diff.Current);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUI.BeginDisabledGroup(IsPreviewing || EditorApplication.isPlayingOrWillChangePlaymode);
            if (GUILayout.Button("選択セクションを復元"))
            {
                EditorApplication.delayCall += RestoreBackup;
            }
            EditorGUI.EndDisabledGroup();
            if (_restoreResult != null)
            {
                EditorGUILayout.LabelField(_restoreResult.Summary);
                foreach (string path in _restoreResult.SkippedPaths)
                {
                    EditorGUILayout.LabelField(path);
                }
            }
        }

        private void DrawBackupSection(int index, string label)
        {
            bool enabled = EditorGUILayout.Toggle(label, _backupSections[index]);
            if (enabled != _backupSections[index])
            {
                _backupSections[index] = enabled;
                EditorApplication.delayCall += RefreshBackupDiffs;
            }
        }

        private void SaveBackup()
        {
            if (IsPreviewing)
            {
                return;
            }
            _backupMessage = NftBackupWriter.Save(_target, _backupFolder,
                _backupSubfolder, _backupDisplayName);
            RefreshBackups();
        }

        private void RestoreBackup()
        {
            if (IsPreviewing || _target == null || _visibleBackups.Count == 0)
            {
                return;
            }
            _restoreResult = NftBackupRestorer.Restore(_target,
                _visibleBackups[_backupSelection], _backupSections);
            QueueRebuild();
        }
    }
}
