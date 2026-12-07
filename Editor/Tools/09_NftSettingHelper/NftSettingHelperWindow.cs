using System.Collections.Generic;
using System;
using System.Text;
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
            "かんたん設定", "表情キー", "口パク (Viseme)", "動作ルール", "バックアップ"
        };
        private static readonly GUIContent AvatarLabel = new GUIContent("対象アバター");
        private static readonly GUIContent MeshLabel = new GUIContent("メッシュ");
        private static readonly string[] RowFilters =
            { "候補・設定済み", "変更あり", "未設定", "すべて" };
        private static readonly string[] Regions =
        {
            "全部位", "目", "眉", "鼻", "頬", "顎", "唇", "口", "舌", "喉", "その他"
        };
        private static readonly string[] VisemeTargets =
        {
            "セットの口パク", "LipSync 本体の口パク"
        };
        private static readonly GUIContent[] BasicLabels =
        {
            new GUIContent("Face Tracking を有効にする", "顔の動きを追跡します。"),
            new GUIContent("すべてのトラッキングキーを使う", "詳細な表情キーも使います。"),
            new GUIContent("Eye Look（視線・まぶた）を有効にする", "視線とまぶたを設定します。"),
            new GUIContent("視線の追従方法 (Eye Gaze Mode)", "視線の追従方法を選びます。"),
            new GUIContent("まぶたの制御方法 (Eyelids)", "まばたきの制御方法を選びます。"),
            new GUIContent("口パクの方式 (LipSync)", "発話時の口形状を選びます。")
        };
        private static readonly GUIContent VisemeDampenModeLabel =
            new GUIContent("抑制モード (Viseme Dampen Mode)");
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
        private readonly SerializedProperty[] _basicFields = new SerializedProperty[6];
        private SerializedProperty _dampenModeField;
        private SerializedProperty _dampenAmountField;
        private SerializedProperty _lipSyncMeshField;
        private readonly List<string> _presetDifferences = new List<string>();
        private List<NftMappingRow> _keyRows = new List<NftMappingRow>();
        private List<NftMappingRow> _visemeSetRows = new List<NftMappingRow>();
        private List<NftMappingRow> _visemeLipRows = new List<NftMappingRow>();
        private string[] _setNames = new string[0];
        private SerializedProperty _selectedTrackingNames;
        private int _selectedSet;
        private int _rowFilter;
        private int _regionFilter;
        private int _visemeTarget;
        private string _search = string.Empty;
        private bool _overwrite;
        private Vector2 _scroll;
        private string _summaryLabel = string.Empty;
        private string _autoSetupPreview = string.Empty;
        private string _autoSetupSummary = string.Empty;
        private string _autoSetupBackupMessage = string.Empty;
        private string _diagnosticsTitle = "診断・確認事項";
        private string _applyKeysLabel = "選択した 0 件を適用";
        private string _applyVisemesLabel = "選択した 0 件を適用";
        private string _backupDiffTitle = "選択した範囲に差分はありません。";
        private bool _pendingMeshesAutoDetected;
        private bool _autoSetupUseAllKeys = true;
        private bool _autoSetupAddC03 = true;
        private bool _showAdvancedOverview;
        private int _checkedKeys;
        private int _checkedVisemes;
        private bool _recommendedMatches;
        private bool _eyeOnlyMatches;
        private bool _useAllTrackingKeys;
        private bool _incompleteVisemes;
        private bool _rowLabelsQueued;
        private bool _pickerRefreshQueued;
        private bool _overviewRefreshQueued;
        private int _tab;
        private bool IsPreviewing { get { return _preview.IsActive; } }
        private float _previewWeight = 1f;
        private bool _previewBothSides;
        private bool _analysisCanceled;
        private bool _rebuildQueued;
        private Vector2 _overviewScroll;
        private Vector2 _behaviorsScroll;
        private Vector2 _backupsScroll;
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
            EditorApplication.delayCall -= SaveAutoSetupBackup;
            EditorApplication.delayCall -= AutoDetectAndApplyMeshes;
            EditorApplication.delayCall -= RunAutoSetup;
            EditorApplication.delayCall -= RefreshOverviewCache;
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
            CacheOverviewProperties();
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
            _pendingMeshesAutoDetected = false;
            if (_target != null)
            {
                ReadPendingMeshes();
                Analyze();
            }
            RefreshBlinkLocks();
            UpdateOverviewCache();
            BuildBackupChoices();
            Repaint();
        }

        private void CacheOverviewProperties()
        {
            if (_target == null)
            {
                for (int i = 0; i < _basicFields.Length; i++)
                {
                    _basicFields[i] = null;
                }
                _dampenModeField = null;
                _dampenAmountField = null;
                _lipSyncMeshField = null;
                return;
            }
            SerializedObject serialized = _target.SerializedObject;
            _basicFields[0] = serialized.FindProperty(NftSdkFields.EnableFaceTracking);
            _basicFields[1] = serialized.FindProperty(NftSdkFields.UseAllTrackingKeys);
            _basicFields[2] = serialized.FindProperty(NftSdkFields.EnableEyeLook);
            _basicFields[3] = serialized.FindProperty(NftSdkFields.EyeLookGazeMode);
            _basicFields[4] = serialized.FindProperty(NftSdkFields.EyeLookEyelidType);
            _basicFields[5] = serialized.FindProperty(NftSdkFields.LipSync);
            _dampenModeField = serialized.FindProperty(NftSdkFields.VisemeDampenMode);
            _dampenAmountField = serialized.FindProperty(NftSdkFields.VisemeDampenAmount);
            _lipSyncMeshField = serialized.FindProperty(NftSdkFields.VisemeSkinnedMesh);
        }

        private void ReadPendingMeshes()
        {
            SerializedProperty meshes = _target.FaceTrackingMeshes;
            if (meshes == null)
            {
                return;
            }
            _target.SerializedObject.Update();
            if (meshes.arraySize == 0)
            {
                _pendingMeshes.AddRange(NftFaceMeshDetector.Detect(_target));
                _pendingMeshesAutoDetected = true;
                return;
            }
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
            _pendingMeshesAutoDetected = true;
            UpdateOverviewCache();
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
            _pendingMeshesAutoDetected = false;
            QueueRebuild();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField(
                "VRChat の Native Face Tracking・視線・口パクの設定を、1 つのウィンドウでまとめて行えます。",
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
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
                _autoSetupSummary = string.Empty;
                _autoSetupBackupMessage = string.Empty;
                QueueRebuild();
            }
            EditorGUI.EndDisabledGroup();
            if (_target != null)
            {
                EditorGUILayout.LabelField(_summaryLabel, EditorStyles.miniLabel);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "VRCAvatarDescriptor の付いたアバターをここにドラッグ＆ドロップするか、選択してください。",
                    MessageType.Info);
            }
            EditorGUILayout.EndVertical();

            int nextTab = GUILayout.Toolbar(_tab, Tabs, GUILayout.Height(24f));
            if (nextTab != _tab)
            {
                _highlightC03 = false;
                _tab = nextTab;
            }
            if (_tab == 1 || _tab == 2 || IsPreviewing)
            {
                DrawPreviewStrip();
            }
            if (IsPreviewing)
            {
                Color previous = GUI.backgroundColor;
                GUI.backgroundColor = PreviewColor;
                EditorGUILayout.HelpBox(
                    "プレビュー中です。設定の適用や保存を行うには「プレビューを終了」を押してください。",
                    MessageType.Error);
                GUI.backgroundColor = previous;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox(
                    "再生中は設定の変更とプレビューを行えません。再生を止めてから操作してください。",
                    MessageType.Info);
            }
            if (_target == null)
            {
                return;
            }
            if (_tab == 0)
            {
                _overviewScroll = EditorGUILayout.BeginScrollView(_overviewScroll);
                EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
                DrawAutoSetup();
                EditorGUI.EndDisabledGroup();
                GUILayout.Space(6f);
                DrawDiagnostics();
                GUILayout.Space(6f);
                EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
                DrawMeshSection();
                EditorGUI.EndDisabledGroup();
                GUILayout.Space(6f);
                DrawC03();
                GUILayout.Space(6f);
                DrawAdvancedOverview();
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
            _selectedTrackingNames = count > 0 ? sets.GetArrayElementAtIndex(_selectedSet)
                .FindPropertyRelative(NftSdkFields.SetFaceTrackingNames) : null;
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
            int assigned = 0;
            if (_target.BlendshapesSetList != null)
            {
                for (int i = 0; i < _target.BlendshapesSetList.arraySize; i++)
                {
                    SerializedProperty names = _target.BlendshapesSetList.GetArrayElementAtIndex(i)
                        .FindPropertyRelative(NftSdkFields.SetFaceTrackingNames);
                    if (names == null)
                    {
                        continue;
                    }
                    for (int j = 0; j < names.arraySize; j++)
                    {
                        if (!string.IsNullOrEmpty(names.GetArrayElementAtIndex(j).stringValue))
                        {
                            assigned++;
                        }
                    }
                }
            }
            _summaryLabel = string.Format(
                "顔メッシュ: {0} 件 / セット: {1} 件 / 表情キー割当: {2} 件 / 動作ルール: {3} 件",
                meshes, sets, assigned, behaviors);
            _incompleteVisemes = !NftSettingPresets.HasCompleteVisemes(_target.SerializedObject);
            SerializedProperty allKeys = _target.SerializedObject.FindProperty(
                NftSdkFields.UseAllTrackingKeys);
            _useAllTrackingKeys = allKeys != null && allKeys.boolValue;
            _recommendedMatches = _presets.CountDifferences(_target, true,
                _presetDifferences) == 0;
            _eyeOnlyMatches = _presets.CountDifferences(_target, false,
                _presetDifferences) == 0;
            _presets.CountDifferences(_target, true, _presetDifferences);
            StringBuilder preview = new StringBuilder();
            preview.Append(meshes == 0 ? "顔メッシュ候補: " : "登録済みの顔メッシュ: ");
            if (_pendingMeshes.Count == 0)
            {
                preview.Append("なし");
            }
            for (int i = 0; i < _pendingMeshes.Count; i++)
            {
                if (i > 0)
                {
                    preview.Append("、");
                }
                preview.Append(_pendingMeshes[i] == null ? "未指定" : _pendingMeshes[i].name);
            }
            preview.Append('\n');
            preview.Append(_presetDifferences.Count == 0 ?
                "基本設定: 推奨値と一致" :
                string.Format("基本設定: {0} 項目を推奨値へ変更", _presetDifferences.Count));
            preview.Append('\n');
            preview.Append(sets == 0 ? "セット「PAT NFT」を作成" : "既存のセットを使用");
            preview.Append('\n');
            preview.Append(_blinkLocks.Length == 0 ?
                "自動まばたき防止: 追加可能" : "自動まばたき防止: 導入済み");
            _autoSetupPreview = preview.ToString();
            _diagnosticsTitle = _diagnostics.Items.Count == 0 ? "診断・確認事項" :
                string.Format("診断・確認事項（{0} 件）", _diagnostics.Items.Count);
            UpdateCheckedCounts();
        }

        private void QueueOverviewRefresh()
        {
            if (_overviewRefreshQueued)
            {
                return;
            }
            _overviewRefreshQueued = true;
            EditorApplication.delayCall += RefreshOverviewCache;
        }

        private void RefreshOverviewCache()
        {
            _overviewRefreshQueued = false;
            if (_target != null)
            {
                UpdateOverviewCache();
                Repaint();
            }
        }

        private void UpdateCheckedCounts()
        {
            _checkedKeys = 0;
            foreach (NftMappingRow row in _keyRows)
            {
                if (row.Checked)
                {
                    _checkedKeys++;
                }
            }
            _checkedVisemes = 0;
            List<NftMappingRow> visemes = _visemeTarget == 1 ?
                _visemeLipRows : _visemeSetRows;
            foreach (NftMappingRow row in visemes)
            {
                if (row.Checked)
                {
                    _checkedVisemes++;
                }
            }
            _applyKeysLabel = string.Format("選択した {0} 件を適用", _checkedKeys);
            _applyVisemesLabel = string.Format("選択した {0} 件を適用", _checkedVisemes);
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
                candidates.Add("他の候補");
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

        private void DrawAutoSetup()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("ワンクリック自動設定", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "顔メッシュの検出から、基本設定・表情キー・口パクの割り当てまでをまとめて実行します。変更は Ctrl+Z で 1 回で元に戻せます。",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(_autoSetupPreview, EditorStyles.wordWrappedLabel);
            _autoSetupUseAllKeys = EditorGUILayout.ToggleLeft(
                "すべてのトラッキングキーを使う（詳細な表情キーも割り当てる）",
                _autoSetupUseAllKeys);
            if (_blinkLocks.Length == 0)
            {
                _autoSetupAddC03 = EditorGUILayout.ToggleLeft(
                    "自動まばたき防止（PAT Blink Lock For NFT）も一緒に追加する",
                    _autoSetupAddC03);
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("まとめて自動設定する", GUILayout.Height(32f)))
            {
                EditorApplication.delayCall += RunAutoSetup;
            }
            if (GUILayout.Button("今の設定をバックアップ", GUILayout.Width(170f),
                GUILayout.Height(32f)))
            {
                EditorApplication.delayCall += SaveAutoSetupBackup;
            }
            EditorGUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(_autoSetupSummary))
            {
                EditorGUILayout.HelpBox(_autoSetupSummary, MessageType.Info);
                if (GUILayout.Button("表情キーをプレビューで確認 →"))
                {
                    _tab = 1;
                }
            }
            if (!string.IsNullOrEmpty(_autoSetupBackupMessage))
            {
                EditorGUILayout.HelpBox(_autoSetupBackupMessage, MessageType.Info);
            }
            EditorGUILayout.EndVertical();
        }

        private void RunAutoSetup()
        {
            if (_target == null || IsPreviewing ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            NftAutoSetupResult result = NftAutoSetup.Run(_target, _analyzer,
                _presets, _pendingMeshes, _autoSetupUseAllKeys, _autoSetupAddC03,
                _selectedSet);
            if (result.TargetSetIndex >= 0)
            {
                _selectedSet = result.TargetSetIndex;
            }
            _autoSetupSummary = result.Summary;
            QueueRebuild();
        }

        private void SaveAutoSetupBackup()
        {
            SaveBackup();
            _autoSetupBackupMessage = _backupMessage;
            Repaint();
        }

        private void DrawAdvancedOverview()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            _showAdvancedOverview = EditorGUILayout.Foldout(_showAdvancedOverview,
                "詳細設定（基本設定・個別プリセット・Viseme Dampen）", true);
            if (_showAdvancedOverview)
            {
                EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode ||
                    IsPreviewing);
                DrawBasicSettings();
                DrawPresets();
                DrawVisemeDampen();
                EditorGUI.EndDisabledGroup();
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawTrackingKeys()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawSetBar();
            if (_target.FaceTrackingMeshes == null || _target.FaceTrackingMeshes.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "顔メッシュがまだ登録されていません。下のボタンから自動検出して登録できます。",
                    MessageType.Info);
                EditorGUI.BeginDisabledGroup(IsPreviewing ||
                    EditorApplication.isPlayingOrWillChangePlaymode);
                if (GUILayout.Button("顔メッシュを自動検出して登録"))
                {
                    EditorApplication.delayCall += AutoDetectAndApplyMeshes;
                }
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndVertical();
                return;
            }
            if (_setNames.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "割り当て先のセットがまだありません。下のボタンで新しいセットを作成できます。",
                    MessageType.Info);
                EditorGUI.BeginDisabledGroup(IsPreviewing ||
                    EditorApplication.isPlayingOrWillChangePlaymode);
                if (GUILayout.Button("新しいセット「PAT NFT」を作成"))
                {
                    if (NftMappingApplier.AddSet(_target))
                    {
                        _selectedSet = 0;
                        QueueRebuild();
                    }
                }
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndVertical();
                return;
            }
            int filter = GUILayout.Toolbar(_rowFilter, RowFilters);
            if (filter != _rowFilter)
            {
                _rowFilter = filter;
                UpdateCheckedCounts();
            }
            DrawRowSearch();
            DrawBulkSelection(_keyRows, false);
            EditorGUI.BeginDisabledGroup(IsPreviewing ||
                EditorApplication.isPlayingOrWillChangePlaymode || _checkedKeys == 0);
            if (GUILayout.Button(_applyKeysLabel, GUILayout.Height(26f)))
            {
                if (NftMappingApplier.ApplyKeys(_target, _selectedSet, _keyRows, _overwrite))
                {
                    QueueRebuild();
                }
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndVertical();
            DrawRows(_keyRows, false);
        }

        private void DrawVisemes()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            int previous = _visemeTarget;
            EditorGUI.BeginDisabledGroup(IsPreviewing);
            _visemeTarget = GUILayout.Toolbar(_visemeTarget, VisemeTargets);
            EditorGUI.EndDisabledGroup();
            if (previous != _visemeTarget)
            {
                _scroll = Vector2.zero;
                UpdateCheckedCounts();
            }
            bool lipSync = _visemeTarget == 1;
            if (!lipSync)
            {
                DrawSetBar();
                if (_target.FaceTrackingMeshes == null || _target.FaceTrackingMeshes.arraySize == 0)
                {
                    EditorGUILayout.HelpBox(
                        "顔メッシュがまだ登録されていません。下のボタンから自動検出して登録できます。",
                        MessageType.Info);
                    EditorGUI.BeginDisabledGroup(IsPreviewing ||
                        EditorApplication.isPlayingOrWillChangePlaymode);
                    if (GUILayout.Button("顔メッシュを自動検出して登録"))
                    {
                        EditorApplication.delayCall += AutoDetectAndApplyMeshes;
                    }
                    EditorGUI.EndDisabledGroup();
                    EditorGUILayout.EndVertical();
                    return;
                }
                if (_setNames.Length == 0)
                {
                    EditorGUILayout.HelpBox(
                        "割り当て先のセットがまだありません。下のボタンで新しいセットを作成できます。",
                        MessageType.Info);
                    EditorGUI.BeginDisabledGroup(IsPreviewing ||
                        EditorApplication.isPlayingOrWillChangePlaymode);
                    if (GUILayout.Button("新しいセット「PAT NFT」を作成"))
                    {
                        if (NftMappingApplier.AddSet(_target))
                        {
                            _selectedSet = 0;
                            QueueRebuild();
                        }
                    }
                    EditorGUI.EndDisabledGroup();
                    EditorGUILayout.EndVertical();
                    return;
                }
                EditorGUI.BeginDisabledGroup(IsPreviewing || EditorApplication.isPlayingOrWillChangePlaymode);
                if (GUILayout.Button("LipSync から空欄へコピー"))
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
                SerializedProperty mesh = _lipSyncMeshField;
                if (mesh == null || mesh.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox(
                        "LipSync の Viseme メッシュが未設定です。VRC Avatar Descriptor の LipSync 欄でメッシュを指定してください。",
                        MessageType.Info);
                    EditorGUILayout.EndVertical();
                    return;
                }
            }
            DrawBulkSelection(lipSync ? _visemeLipRows : _visemeSetRows, true);
            EditorGUI.BeginDisabledGroup(IsPreviewing ||
                EditorApplication.isPlayingOrWillChangePlaymode || _checkedVisemes == 0);
            if (GUILayout.Button(_applyVisemesLabel, GUILayout.Height(26f)))
            {
                if (NftMappingApplier.ApplyVisemes(_target, _selectedSet,
                    lipSync ? _visemeLipRows : _visemeSetRows, _overwrite, lipSync))
                {
                    QueueRebuild();
                }
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndVertical();
            DrawRows(lipSync ? _visemeLipRows : _visemeSetRows, true);
        }

        private void DrawRowSearch()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("部位", GUILayout.Width(30f));
            int region = EditorGUILayout.Popup(_regionFilter, Regions, GUILayout.Width(110f));
            EditorGUILayout.LabelField("検索", GUILayout.Width(30f));
            string search = EditorGUILayout.TextField(_search);
            EditorGUILayout.EndHorizontal();
            if (region != _regionFilter || search != _search)
            {
                _regionFilter = region;
                _search = search;
                UpdateCheckedCounts();
            }
        }

        private void AutoDetectAndApplyMeshes()
        {
            DetectMeshes();
            ApplyMeshes();
        }

        private void DrawBulkSelection(List<NftMappingRow> rows, bool viseme)
        {
            EditorGUI.BeginDisabledGroup(IsPreviewing || EditorApplication.isPlayingOrWillChangePlaymode);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("おすすめを選択"))
            {
                foreach (NftMappingRow row in rows)
                {
                    row.Checked = row.Score >= 0.90f && !row.NearZero && !row.Reverse;
                }
                UpdateCheckedCounts();
            }
            if (GUILayout.Button("表示中を全選択"))
            {
                foreach (NftMappingRow row in rows)
                {
                    if (ShowRow(row, viseme))
                    {
                        row.Checked = true;
                    }
                }
                UpdateCheckedCounts();
            }
            if (GUILayout.Button("すべて解除"))
            {
                foreach (NftMappingRow row in rows)
                {
                    row.Checked = false;
                }
                UpdateCheckedCounts();
            }
            EditorGUILayout.EndHorizontal();
            _overwrite = EditorGUILayout.ToggleLeft("既存の割り当てを上書き", _overwrite);
            EditorGUI.EndDisabledGroup();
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
                bool check = EditorGUILayout.Toggle(row.Checked, GUILayout.Width(20f));
                if (check != row.Checked)
                {
                    row.Checked = check;
                    UpdateCheckedCounts();
                }
                EditorGUI.EndDisabledGroup();
                bool active = IsPreviewing && _preview.ActiveIndex == row.Index &&
                    _preview.ActiveViseme == viseme &&
                    (!viseme || _preview.ActiveLipSync == (_visemeTarget == 1));
                EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
                bool toggled = GUILayout.Toggle(active, "▶", EditorStyles.miniButton,
                    GUILayout.Width(26f));
                EditorGUI.EndDisabledGroup();
                if (toggled != active)
                {
                    TogglePreview(row, rows, viseme, active);
                }
                EditorGUILayout.LabelField(row.Label, EditorStyles.boldLabel,
                    GUILayout.Width(175f));
                EditorGUILayout.LabelField(row.StatusSummary, EditorStyles.miniLabel);
                EditorGUI.BeginDisabledGroup(IsPreviewing ||
                    EditorApplication.isPlayingOrWillChangePlaymode);
                if (!viseme || _visemeTarget == 0)
                {
                    EditorGUILayout.LabelField("倍率", GUILayout.Width(30f));
                    float multiplier = EditorGUILayout.FloatField(row.PendingMultiplier,
                        GUILayout.Width(48f));
                    if (!Mathf.Approximately(multiplier, row.PendingMultiplier))
                    {
                        row.PendingMultiplier = Mathf.Clamp(multiplier, 0f, 10f);
                        row.MultiplierEdited = true;
                        row.Checked = true;
                        UpdateCheckedCounts();
                        if (active)
                        {
                            UpdatePreview();
                        }
                    }
                }
                if (row.Candidates.Count > 1)
                {
                    int candidateIndex = EditorGUILayout.Popup(row.CandidateIndex,
                        row.CandidateNames, GUILayout.Width(100f));
                    if (candidateIndex > 0)
                    {
                        NftMappingCandidate candidate = row.Candidates[candidateIndex - 1];
                        row.PendingName = candidate.Shape.Name;
                        row.Manual = true;
                        row.Checked = true;
                        row.Score = candidate.Score;
                        row.SharedSides = candidate.SharedSides;
                        row.SharedPartnerKey = candidate.SharedPartnerKey;
                        row.NearZero = candidate.NearZero && !(viseme && row.Index == 0);
                        row.Reverse = candidate.Reverse;
                        row.MeshCount = candidate.Shape.MeshCount;
                        row.NonStandardFrameWeight = !Mathf.Approximately(
                            candidate.Shape.PrimaryEntry.LastFrameWeight, 100f);
                        row.CandidateIndex = 0;
                        QueueRowLabelRefresh();
                        UpdateCheckedCounts();
                    }
                }
                if (GUILayout.Button("変更", GUILayout.Width(42f)))
                {
                    row.PickerExpanded = !row.PickerExpanded;
                }
                if (GUILayout.Button("×", GUILayout.Width(24f)))
                {
                    row.PendingName = string.Empty;
                    row.Manual = true;
                    row.Checked = true;
                    ResetCandidateMetadata(row);
                    QueueRowLabelRefresh();
                    UpdateCheckedCounts();
                }
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndHorizontal();
                bool advancedBadge = !viseme && !_useAllTrackingKeys &&
                    !NftKeyCatalog.Keys[row.Index].IsBasic;
                if (advancedBadge || !string.IsNullOrEmpty(row.Badge) ||
                    !viseme && (row.SharedSides || row.HasMultiplierSuggestion))
                {
                    EditorGUILayout.BeginHorizontal();
                    if (advancedBadge)
                    {
                        EditorGUILayout.LabelField("[全キー有効化で動作]", EditorStyles.miniLabel,
                            GUILayout.Width(140f));
                    }
                    if (!string.IsNullOrEmpty(row.Badge))
                    {
                        EditorGUILayout.LabelField(row.Badge, EditorStyles.miniLabel);
                    }
                    EditorGUI.BeginDisabledGroup(IsPreviewing ||
                        EditorApplication.isPlayingOrWillChangePlaymode);
                    if (!viseme && row.SharedSides)
                    {
                        DrawRowPairPreset(row);
                    }
                    if (!viseme && row.HasMultiplierSuggestion)
                    {
                        EditorGUILayout.LabelField(row.MultiplierHint, EditorStyles.miniLabel);
                        EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(row.CurrentName) ||
                            row.CurrentName != row.PendingName);
                        if (GUILayout.Button("倍率を反映", GUILayout.Width(90f)))
                        {
                            if (NftMappingApplier.ApplyMultiplierSuggestion(
                                _target, _selectedSet, row))
                            {
                                QueueRebuild();
                            }
                        }
                        EditorGUI.EndDisabledGroup();
                    }
                    EditorGUI.EndDisabledGroup();
                    EditorGUILayout.EndHorizontal();
                }
                if (row.PickerExpanded)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField("ブレンドシェイプ検索", GUILayout.Width(130f));
                    string search = EditorGUILayout.TextField(row.PickerSearch,
                        GUILayout.Width(140f));
                    if (search != row.PickerSearch)
                    {
                        row.PickerSearch = search;
                        QueuePickerRefresh();
                    }
                    row.PickerIndex = EditorGUILayout.Popup(row.PickerIndex, row.PickerNames);
                    if (GUILayout.Button("決定", GUILayout.Width(52f)) && row.PickerIndex > 0)
                    {
                        row.PendingName = row.PickerNames[row.PickerIndex];
                        row.Manual = true;
                        row.Checked = true;
                        row.PickerExpanded = false;
                        ResetCandidateMetadata(row);
                        QueueRowLabelRefresh();
                        UpdateCheckedCounts();
                    }
                    EditorGUILayout.EndHorizontal();
                }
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
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            float weight = EditorGUILayout.Slider("プレビューの強さ", _previewWeight, 0f, 1f);
            EditorGUILayout.LabelField("左右を同時に動かす", GUILayout.Width(130f));
            bool both = EditorGUILayout.Toggle(_previewBothSides, GUILayout.Width(20f));
            EditorGUI.BeginDisabledGroup(!IsPreviewing);
            if (GUILayout.Button("プレビューを終了", GUILayout.Width(120f)))
            {
                _preview.StopAndRestore();
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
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
            NftKeyInfo pair = NftKeyCatalog.Find(!string.IsNullOrEmpty(row.SharedPartnerKey) ?
                row.SharedPartnerKey : key.PairKey);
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
            if (_rowFilter == 0 && string.IsNullOrEmpty(row.CurrentName) &&
                string.IsNullOrEmpty(row.PendingName) && row.Candidates.Count == 0 &&
                !row.Manual && !row.MultiplierEdited)
            {
                return false;
            }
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
            row.SharedPartnerKey = null;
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
            string previousEyelidType = NftSdkFields.GetEnumName(_basicFields[4]);
            EditorGUILayout.LabelField("基本設定", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            for (int i = 0; i < _basicFields.Length; i++)
            {
                DrawProperty(_basicFields[i], BasicLabels[i]);
            }
            if (EditorGUI.EndChangeCheck())
            {
                string eyelidType = NftSdkFields.GetEnumName(_basicFields[4]);
                if (previousEyelidType == "Blendshapes" && eyelidType != "Blendshapes")
                {
                    _presets.RememberBlinkName(serialized);
                }
                serialized.ApplyModifiedProperties();
                QueueRebuild();
            }
        }

        private static void DrawProperty(SerializedProperty property, GUIContent label)
        {
            if (property != null)
            {
                EditorGUILayout.PropertyField(property, label);
            }
        }

        private void DrawPresets()
        {
            EditorGUILayout.LabelField("個別プリセット", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            bool dialogShown = false;
            if (GUILayout.Button("フェイストラッキング推奨を適用"))
            {
                if (_presets.Apply(_target, true))
                {
                    QueueRebuild();
                }
                dialogShown = _presets.LastDialogShown;
            }
            if (GUILayout.Button("視線とまぶたのみ適用"))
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
                EditorGUILayout.LabelField("現在の設定は推奨プリセットと一致しています。");
            }
        }

        private void DrawVisemeDampen()
        {
            EditorGUILayout.LabelField("Viseme Dampen（発話時の口形状抑制）", EditorStyles.boldLabel);
            SerializedObject serialized = _target.SerializedObject;
            serialized.Update();
            EditorGUI.BeginChangeCheck();
            DrawProperty(_dampenModeField, VisemeDampenModeLabel);
            SerializedProperty amount = _dampenAmountField;
            if (amount != null)
            {
                amount.floatValue = EditorGUILayout.Slider("抑制の強さ",
                    amount.floatValue, 0f, 1f);
            }
            if (EditorGUI.EndChangeCheck())
            {
                serialized.ApplyModifiedProperties();
                QueueRebuild();
            }
            bool all = _basicFields[1] != null && _basicFields[1].boolValue;
            bool lip = NftSdkFields.GetEnumName(_basicFields[5]) ==
                "VisemeBlendShapeFaceTracking";
            EditorGUILayout.LabelField(all ? "✓ すべてのトラッキングキーを使う が有効" :
                "✗ すべてのトラッキングキーを使う がオフ");
            EditorGUILayout.LabelField(lip ? "✓ LipSync が Face Tracking 連動" :
                "✗ LipSync が Face Tracking 連動ではない");
            bool complete = !_incompleteVisemes;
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
                    "口パク（VisemeBlendShapes）の 15 項目が揃っていないため、前提をそろえられません。",
                    MessageType.Info);
            }
        }

        private void DrawDiagnostics()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(_diagnosticsTitle, EditorStyles.boldLabel);
            if (_diagnostics.Items.Count == 0)
            {
                EditorGUILayout.LabelField("✓ 設定に問題は見つかりませんでした。");
            }
            foreach (NftDiagnosticItem item in _diagnostics.Items)
            {
                EditorGUILayout.HelpBox(item.Content.text, item.Level);
                if (item.Id == "D1" && GUILayout.Button("表情キーを設定する"))
                {
                    _tab = 1;
                }
                if (item.Id == "D3")
                {
                    EditorGUI.BeginDisabledGroup(_incompleteVisemes || IsPreviewing ||
                        EditorApplication.isPlayingOrWillChangePlaymode);
                    if (GUILayout.Button("前提をそろえる") && _presets.AlignVisemeDampen(_target))
                    {
                        QueueRebuild();
                    }
                    EditorGUI.EndDisabledGroup();
                }
                if (item.Id == "D5")
                {
                    EditorGUI.BeginDisabledGroup(IsPreviewing ||
                        EditorApplication.isPlayingOrWillChangePlaymode);
                    if (GUILayout.Button("まぶたを Face Tracking に変更"))
                    {
                        FixEyelidType();
                    }
                    EditorGUI.EndDisabledGroup();
                }
                if (item.Id == "D6")
                {
                    EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
                    if (GUILayout.Button("視線の設定を推奨値に変更"))
                    {
                        FixGazeMode();
                    }
                    EditorGUI.EndDisabledGroup();
                }
                if (item.Id == "D7" && GUILayout.Button("口パク設定を開く"))
                {
                    _tab = 2;
                    _visemeTarget = 1;
                    UpdateCheckedCounts();
                }
                if (item.Id == "D8" && item.MeshToAdd != null)
                {
                    EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
                    if (GUILayout.Button("このメッシュを追加"))
                    {
                        AddFaceMesh(item.MeshToAdd);
                    }
                    EditorGUI.EndDisabledGroup();
                }
                if (item.Id == "D11")
                {
                    EditorGUI.BeginDisabledGroup(IsPreviewing ||
                        EditorApplication.isPlayingOrWillChangePlaymode);
                    if (GUILayout.Button("PAT Blink Lock For NFT を追加"))
                    {
                        EditorApplication.delayCall += AddBlinkLock;
                    }
                    EditorGUI.EndDisabledGroup();
                    if (GUILayout.Button("C03 欄を見る"))
                    {
                        _tab = 0;
                        _overviewScroll.y = 100000f;
                        _highlightC03 = true;
                        Repaint();
                    }
                }
            }
            EditorGUILayout.EndVertical();
        }

        private void FixEyelidType()
        {
            SerializedObject serialized = _target.SerializedObject;
            serialized.Update();
            if (NftSdkFields.GetEnumName(serialized.FindProperty(
                NftSdkFields.EyeLookEyelidType)) == "Blendshapes")
            {
                _presets.RememberBlinkName(serialized);
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Fix NFT Eyelid Type");
            Undo.RecordObject(_target.Descriptor, "Fix NFT Eyelid Type");
            NftSdkFields.SetEnumByName(serialized.FindProperty(
                NftSdkFields.EyeLookEyelidType), "FaceTracking");
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            QueueRebuild();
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
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("顔メッシュ（対象メッシュ）", EditorStyles.boldLabel);
            if (_pendingMeshesAutoDetected)
            {
                EditorGUILayout.LabelField("自動検出した候補（未反映）", EditorStyles.miniLabel);
            }
            for (int i = 0; i < _pendingMeshes.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                SkinnedMeshRenderer changed = EditorGUILayout.ObjectField(
                    MeshLabel, _pendingMeshes[i], typeof(SkinnedMeshRenderer), true) as SkinnedMeshRenderer;
                if (changed != _pendingMeshes[i])
                {
                    _pendingMeshes[i] = changed;
                    _pendingMeshesAutoDetected = false;
                    QueueOverviewRefresh();
                }
                if (GUILayout.Button("削除", GUILayout.Width(64f)))
                {
                    _pendingMeshes.RemoveAt(i);
                    _pendingMeshesAutoDetected = false;
                    QueueOverviewRefresh();
                    EditorGUILayout.EndHorizontal();
                    break;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUI.BeginDisabledGroup(_pendingMeshes.Count >= 16);
            if (GUILayout.Button("枠を追加"))
            {
                _pendingMeshes.Add(null);
                _pendingMeshesAutoDetected = false;
                QueueOverviewRefresh();
            }
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("再検出"))
            {
                EditorApplication.delayCall += DetectMeshes;
            }
            EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
            if (GUILayout.Button(_pendingMeshesAutoDetected ?
                "検出したメッシュを反映" : "メッシュ一覧を反映"))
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
            EditorGUILayout.EndVertical();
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
                "まばたき用のブレンドシェイプ「{0}」は自動検出されないため、PAT Blink Lock For NFT へ登録することをおすすめします。",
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
            EditorGUILayout.LabelField("自動まばたき防止（C03_Blink Lock For NFT）",
                EditorStyles.boldLabel);
            GUI.backgroundColor = previous;
            EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode || IsPreviewing);
            if (_blinkLocks.Length == 0)
            {
                EditorGUILayout.LabelField("アバターに PAT Blink Lock For NFT が追加されていません。");
                if (GUILayout.Button("アバタールートへ追加"))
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
                        "PAT Blink Lock For NFT が 2 つ以上付いています。アバター全体で 1 つにしてください。",
                        MessageType.Error);
                }
                else if (first != null && first.gameObject == _target.RootGameObject)
                {
                    EditorGUILayout.LabelField("アバタールートに導入済みです。");
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "アバタールート以外のオブジェクトに付いています。ルートへ移動することをおすすめします。",
                        MessageType.Warning);
                }
                if (GUILayout.Button("コンポーネントを選択"))
                {
                    EditorApplication.delayCall += SelectBlinkLock;
                }
                if (_blinkSyncMessage != null)
                {
                    EditorGUILayout.HelpBox(_blinkSyncMessage, MessageType.Info);
                    if (GUILayout.Button("まばたき名を登録"))
                    {
                        EditorApplication.delayCall += AddBlinkName;
                    }
                }
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndVertical();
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
            _backupDiffTitle = _backupDiffs.Count == 0 ?
                "選択した範囲に差分はありません。" :
                string.Format("現在の設定との差分（{0} 件）", _backupDiffs.Count);
            Repaint();
        }

        private void DrawBackups()
        {
            _backupsScroll = EditorGUILayout.BeginScrollView(_backupsScroll);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("現在の設定をバックアップ", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            _backupFolder = EditorGUILayout.TextField("保存先フォルダ", _backupFolder);
            if (GUILayout.Button("フォルダ選択", GUILayout.Width(90f)))
            {
                PickBackupFolder();
            }
            EditorGUILayout.EndHorizontal();
            _backupSubfolder = EditorGUILayout.TextField("サブフォルダ（任意）", _backupSubfolder);
            _backupDisplayName = EditorGUILayout.TextField("表示名", _backupDisplayName);
            EditorGUI.BeginDisabledGroup(IsPreviewing || EditorApplication.isPlayingOrWillChangePlaymode);
            if (GUILayout.Button("バックアップを保存", GUILayout.Height(28f)))
            {
                EditorApplication.delayCall += SaveBackup;
            }
            EditorGUI.EndDisabledGroup();
            if (!string.IsNullOrEmpty(_backupMessage))
            {
                EditorGUILayout.LabelField(_backupMessage);
            }
            EditorGUILayout.EndVertical();
            GUILayout.Space(6f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("保存済みバックアップから復元", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("バックアップ", GUILayout.Width(80f));
            int selection = _visibleBackups.Count == 0 ? 0 :
                EditorGUILayout.Popup(_backupSelection, _backupNames);
            if (GUILayout.Button("一覧を更新", GUILayout.Width(84f)))
            {
                EditorApplication.delayCall += RefreshBackups;
            }
            bool showAll = EditorGUILayout.ToggleLeft("他のアバターも表示", _showAllBackups);
            EditorGUILayout.EndHorizontal();
            if (showAll != _showAllBackups)
            {
                _showAllBackups = showAll;
                EditorApplication.delayCall += BuildBackupChoices;
            }
            if (_visibleBackups.Count == 0)
            {
                EditorGUILayout.LabelField("このアバターのバックアップはまだありません。");
                EditorGUILayout.EndVertical();
                EditorGUILayout.EndScrollView();
                return;
            }
            if (selection != _backupSelection)
            {
                _backupSelection = selection;
                EditorApplication.delayCall += RefreshBackupDiffs;
            }
            EditorGUILayout.BeginHorizontal();
            DrawBackupSection(0, "Face Tracking");
            DrawBackupSection(1, "Eye Look");
            DrawBackupSection(2, "LipSync");
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField(_backupDiffTitle, EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("項目", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("バックアップ", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("現在値", EditorStyles.boldLabel);
            EditorGUILayout.EndHorizontal();
            foreach (NftBackupDiff diff in _backupDiffs)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(diff.DisplayPath);
                EditorGUILayout.LabelField(diff.Saved);
                EditorGUILayout.LabelField(diff.Current);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUI.BeginDisabledGroup(IsPreviewing || EditorApplication.isPlayingOrWillChangePlaymode);
            if (GUILayout.Button("選択した範囲を復元", GUILayout.Height(28f)))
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
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
        }

        private void PickBackupFolder()
        {
            string selected = EditorUtility.OpenFolderPanel("保存先フォルダ", Application.dataPath, "");
            if (string.IsNullOrEmpty(selected))
            {
                GUIUtility.ExitGUI();
                return;
            }
            string assets = Application.dataPath.Replace('\\', '/');
            string normalized = selected.Replace('\\', '/');
            if (normalized == assets || normalized.StartsWith(assets + "/",
                StringComparison.Ordinal))
            {
                GUI.FocusControl(null);
                _backupFolder = "Assets" + normalized.Substring(assets.Length);
                _backupMessage = string.Empty;
            }
            else
            {
                _backupMessage = "保存先フォルダは Assets 配下を指定してください。";
            }
            GUIUtility.ExitGUI();
        }

        private void DrawBackupSection(int index, string label)
        {
            bool enabled = EditorGUILayout.ToggleLeft(label, _backupSections[index]);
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
