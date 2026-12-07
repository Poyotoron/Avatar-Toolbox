using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed partial class NftSettingHelperWindow
    {
        private static readonly string[] BehaviorKeyNames = BuildBehaviorKeyNames();
        private static readonly GUIContent InputInvertedLabel = new GUIContent("反転");
        private static readonly string[] EmptySetOptions = { "（なし）" };
        private static readonly string[] EmptyShapeOptions = { "（選択）" };
        private readonly NftExpressionPresets _expressionPresets = new NftExpressionPresets();
        private ReorderableList _behaviorList;
        private string[] _behaviorSetOptions = EmptySetOptions;
        private string[] _behaviorShapeOptions = EmptyShapeOptions;
        private string[] _behaviorPairOptions = EmptyShapeOptions;
        private NftKeyInfo[] _behaviorPairFirst = new NftKeyInfo[0];
        private NftKeyInfo[] _behaviorPairSecond = new NftKeyInfo[0];
        private string[] _behaviorErrors = new string[0];
        private string[] _behaviorWarnings = new string[0];
        private int _behaviorPairIndex;
        private int _behaviorShapeIndex;
        private int _behaviorKeyIndex;
        private bool _exitGuiAfterPresetDialog;

        private void InitializeBehaviorChoices()
        {
            List<string> labels = new List<string>();
            List<NftKeyInfo> first = new List<NftKeyInfo>();
            List<NftKeyInfo> second = new List<NftKeyInfo>();
            foreach (NftKeyInfo key in NftKeyCatalog.Keys)
            {
                if (string.IsNullOrEmpty(key.PairKey))
                {
                    continue;
                }
                NftKeyInfo pair = NftKeyCatalog.Find(key.PairKey);
                if (pair == null || key.Index > pair.Index)
                {
                    continue;
                }
                labels.Add(key.Name + " / " + pair.Name);
                first.Add(key);
                second.Add(pair);
            }
            _behaviorPairOptions = labels.ToArray();
            _behaviorPairFirst = first.ToArray();
            _behaviorPairSecond = second.ToArray();
        }

        private static string[] BuildBehaviorKeyNames()
        {
            string[] result = new string[NftKeyCatalog.Keys.Length];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = NftKeyCatalog.Keys[i].Name;
            }
            return result;
        }

        private void BuildBehaviorList()
        {
            _behaviorList = null;
            if (_target == null || _target.ParameterBehaviors == null)
            {
                return;
            }
            _behaviorList = new ReorderableList(_target.SerializedObject,
                _target.ParameterBehaviors, true, true, true, true);
            _behaviorList.drawHeaderCallback = DrawBehaviorHeader;
            _behaviorList.drawElementCallback = DrawBehaviorElement;
            _behaviorList.elementHeightCallback = BehaviorHeight;
            _behaviorList.onAddCallback = AddBehavior;
            _behaviorList.onRemoveCallback = RemoveBehavior;
            _behaviorList.onCanAddCallback = CanAddBehavior;
            _behaviorList.onCanRemoveCallback = CanRemoveBehavior;
            _behaviorList.onReorderCallback = OnBehaviorReorder;
        }

        private void RefreshBehaviorChoices()
        {
            List<string> shapes = new List<string>();
            shapes.Add("（選択）");
            foreach (NftBlendShapePoolEntry entry in _analyzer.CandidatePool)
            {
                if (entry.PrimaryEntry.MaxDelta > 1e-6f)
                {
                    shapes.Add(entry.Name);
                }
            }
            _behaviorShapeOptions = shapes.ToArray();
            _behaviorShapeIndex = Mathf.Clamp(_behaviorShapeIndex, 0,
                _behaviorShapeOptions.Length - 1);
            _behaviorSetOptions = new string[_setNames.Length + 1];
            _behaviorSetOptions[0] = "（なし）";
            Array.Copy(_setNames, 0, _behaviorSetOptions, 1, _setNames.Length);
            SerializedProperty behaviors = _target.ParameterBehaviors;
            int count = behaviors == null ? 0 : behaviors.arraySize;
            _behaviorErrors = new string[count];
            _behaviorWarnings = new string[count];
            bool all = _target.SerializedObject.FindProperty(
                NftSdkFields.UseAllTrackingKeys).boolValue;
            string lipSync = NftSdkFields.GetEnumName(_target.SerializedObject.FindProperty(
                NftSdkFields.LipSync));
            for (int i = 0; i < count; i++)
            {
                SerializedProperty behavior = behaviors.GetArrayElementAtIndex(i);
                if (NftSdkFields.GetEnumName(behavior.FindPropertyRelative(
                    NftSdkFields.BehaviorCombineMode)) != "Custom")
                {
                    continue;
                }
                NftExpressionResult result = NftExpressionValidator.Validate(
                    behavior.FindPropertyRelative(
                        NftSdkFields.BehaviorCustomExpression).stringValue,
                    all, lipSync);
                _behaviorErrors[i] = result.Error;
                _behaviorWarnings[i] = result.Warning;
            }
        }

        private void DrawBehaviorsTab()
        {
            if (_behaviorList == null)
            {
                EditorGUILayout.HelpBox("Parameter Behaviors を読み取れません。", MessageType.Error);
                return;
            }
            _exitGuiAfterPresetDialog = false;
            _target.SerializedObject.Update();
            EditorGUI.BeginDisabledGroup(IsPreviewing ||
                EditorApplication.isPlayingOrWillChangePlaymode);
            EditorGUI.BeginChangeCheck();
            _behaviorList.DoLayoutList();
            if (EditorGUI.EndChangeCheck())
            {
                _target.SerializedObject.ApplyModifiedProperties();
                QueueRebuild();
            }
            EditorGUILayout.HelpBox(NftExpressionValidator.ValidationNotice,
                MessageType.Info);
            DrawBehaviorPresets();
            EditorGUI.EndDisabledGroup();
            if (_exitGuiAfterPresetDialog)
            {
                GUIUtility.ExitGUI();
            }
        }

        private void DrawBehaviorHeader(Rect rect)
        {
            EditorGUI.LabelField(rect, "Parameter Behaviors");
        }

        private float BehaviorHeight(int index)
        {
            if (_target == null || _target.ParameterBehaviors == null ||
                index >= _target.ParameterBehaviors.arraySize)
            {
                return EditorGUIUtility.singleLineHeight;
            }
            SerializedProperty behavior = _target.ParameterBehaviors.GetArrayElementAtIndex(index);
            SerializedProperty inputs = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorInputTrackingKeys);
            string combine = NftSdkFields.GetEnumName(behavior.FindPropertyRelative(
                NftSdkFields.BehaviorCombineMode));
            SerializedProperty names = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorInputTrackingKeyNames);
            SerializedProperty inverted = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorInputInverted);
            int inputCount = inputs == null || names == null || inverted == null ? 0 :
                Mathf.Min(inputs.arraySize, Mathf.Min(names.arraySize, inverted.arraySize));
            int lines = 5 + inputCount;
            if (combine == "Custom")
            {
                lines++;
                if (index < _behaviorErrors.Length && _behaviorErrors[index] != null)
                {
                    lines++;
                }
                if (index < _behaviorWarnings.Length && _behaviorWarnings[index] != null)
                {
                    lines++;
                }
            }
            return lines * (EditorGUIUtility.singleLineHeight + 3f) + 10f;
        }

        private void DrawBehaviorElement(Rect rect, int index, bool active, bool focused)
        {
            if (_target == null || index >= _target.ParameterBehaviors.arraySize)
            {
                return;
            }
            SerializedProperty behavior = _target.ParameterBehaviors.GetArrayElementAtIndex(index);
            rect.y += 3f;
            rect.height = EditorGUIUtility.singleLineHeight;
            SerializedProperty targetMode = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorTargetMode);
            DrawEnumPopup(rect, targetMode, "対象モード");
            NextBehaviorLine(ref rect);
            string mode = NftSdkFields.GetEnumName(targetMode);
            if (mode == "ForwardToAnimator")
            {
                EditorGUI.PropertyField(rect, behavior.FindPropertyRelative(
                    NftSdkFields.BehaviorOutputParameterName));
            }
            else if (mode == "ApplyBlendSetWeight")
            {
                DrawSetPopup(rect, behavior.FindPropertyRelative(
                    NftSdkFields.BehaviorTargetBlendSetName), false);
            }
            else
            {
                DrawShapePopup(rect, behavior.FindPropertyRelative(
                    NftSdkFields.BehaviorTargetBlendshapeName));
            }
            NextBehaviorLine(ref rect);
            DrawSetPopup(rect, behavior.FindPropertyRelative(
                NftSdkFields.BehaviorWeightBlendSetName), true);
            NextBehaviorLine(ref rect);
            SerializedProperty combine = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorCombineMode);
            DrawEnumPopup(rect, combine, "合成モード");
            NextBehaviorLine(ref rect);
            SerializedProperty keys = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorInputTrackingKeys);
            SerializedProperty names = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorInputTrackingKeyNames);
            SerializedProperty inverted = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorInputInverted);
            DrawBehaviorInputs(ref rect, index, keys, names, inverted);
            if (NftSdkFields.GetEnumName(combine) == "Custom")
            {
                EditorGUI.PropertyField(rect, behavior.FindPropertyRelative(
                    NftSdkFields.BehaviorCustomExpression));
                NextBehaviorLine(ref rect);
                if (index < _behaviorErrors.Length && _behaviorErrors[index] != null)
                {
                    EditorGUI.LabelField(rect, _behaviorErrors[index], EditorStyles.wordWrappedLabel);
                    NextBehaviorLine(ref rect);
                }
                if (index < _behaviorWarnings.Length && _behaviorWarnings[index] != null)
                {
                    EditorGUI.LabelField(rect, _behaviorWarnings[index], EditorStyles.wordWrappedLabel);
                }
            }
        }

        private void DrawBehaviorInputs(ref Rect rect, int behaviorIndex,
            SerializedProperty keys, SerializedProperty names, SerializedProperty inverted)
        {
            if (keys == null || names == null || inverted == null)
            {
                return;
            }
            int inputCount = Mathf.Min(keys.arraySize,
                Mathf.Min(names.arraySize, inverted.arraySize));
            for (int i = 0; i < inputCount; i++)
            {
                Rect keyRect = rect;
                keyRect.width = rect.width - 100f;
                int current = keys.GetArrayElementAtIndex(i).intValue;
                int clamped = Mathf.Clamp(current, 0, BehaviorKeyNames.Length - 1);
                int selected = EditorGUI.Popup(keyRect, "入力キー",
                    clamped, BehaviorKeyNames);
                if (selected != clamped)
                {
                    keys.GetArrayElementAtIndex(i).intValue =
                        NftKeyCatalog.Keys[selected].Index;
                    names.GetArrayElementAtIndex(i).stringValue =
                        NftKeyCatalog.Keys[selected].Name;
                }
                Rect invertRect = rect;
                invertRect.x += rect.width - 95f;
                invertRect.width = 55f;
                inverted.GetArrayElementAtIndex(i).boolValue = EditorGUI.ToggleLeft(
                    invertRect, InputInvertedLabel,
                    inverted.GetArrayElementAtIndex(i).boolValue);
                Rect removeRect = rect;
                removeRect.x += rect.width - 35f;
                removeRect.width = 35f;
                if (GUI.Button(removeRect, "−"))
                {
                    DeleteInput(keys, names, inverted, i);
                    GUI.changed = true;
                    break;
                }
                NextBehaviorLine(ref rect);
            }
            EditorGUI.BeginDisabledGroup(keys.arraySize >=
                NftExpressionPresets.MaxParameterBehaviorInputs);
            if (GUI.Button(rect, "入力キーを追加"))
            {
                int index = keys.arraySize;
                keys.arraySize = index + 1;
                names.arraySize = index + 1;
                inverted.arraySize = index + 1;
                NftExpressionPresets.WriteInput(keys, names, inverted, index,
                    NftKeyCatalog.Keys[0]);
                GUI.changed = true;
            }
            EditorGUI.EndDisabledGroup();
            NextBehaviorLine(ref rect);
        }

        private static void DeleteInput(SerializedProperty keys,
            SerializedProperty names, SerializedProperty inverted, int index)
        {
            keys.DeleteArrayElementAtIndex(index);
            names.DeleteArrayElementAtIndex(index);
            inverted.DeleteArrayElementAtIndex(index);
        }

        private static void NextBehaviorLine(ref Rect rect)
        {
            rect.y += EditorGUIUtility.singleLineHeight + 3f;
        }

        private static void DrawEnumPopup(Rect rect, SerializedProperty property,
            string label)
        {
            if (property == null || property.propertyType != SerializedPropertyType.Enum)
            {
                return;
            }
            string[] enumNames = NftSdkFields.GetEnumNames(property);
            int selected = Mathf.Clamp(property.enumValueIndex, 0,
                enumNames.Length - 1);
            int changed = EditorGUI.Popup(rect, label, selected, enumNames);
            if (changed != selected)
            {
                NftSdkFields.SetEnumByName(property, enumNames[changed]);
            }
        }

        private void DrawSetPopup(Rect rect, SerializedProperty property, bool allowEmpty)
        {
            if (property == null)
            {
                return;
            }
            int selected = Array.IndexOf(_behaviorSetOptions, property.stringValue);
            if (selected < 0)
            {
                selected = 0;
            }
            int changed = EditorGUI.Popup(rect, allowEmpty ? "重みのセット" :
                "対象セット", selected, _behaviorSetOptions);
            if (changed != selected)
            {
                property.stringValue = changed == 0 ? string.Empty :
                    _behaviorSetOptions[changed];
            }
        }

        private void DrawShapePopup(Rect rect, SerializedProperty property)
        {
            if (property == null)
            {
                return;
            }
            int selected = Array.IndexOf(_behaviorShapeOptions, property.stringValue);
            if (selected < 0)
            {
                selected = 0;
            }
            int changed = EditorGUI.Popup(rect, "対象シェイプ", selected,
                _behaviorShapeOptions);
            if (changed != selected)
            {
                property.stringValue = changed == 0 ? string.Empty :
                    _behaviorShapeOptions[changed];
            }
        }

        private bool CanAddBehavior(ReorderableList list)
        {
            return !IsPreviewing && !EditorApplication.isPlayingOrWillChangePlaymode &&
                _target != null && _target.ParameterBehaviors.arraySize <
                    NftExpressionPresets.MaxParameterBehaviors;
        }

        private bool CanRemoveBehavior(ReorderableList list)
        {
            return !IsPreviewing && !EditorApplication.isPlayingOrWillChangePlaymode &&
                _target != null && _target.ParameterBehaviors.arraySize > 0;
        }

        private void AddBehavior(ReorderableList list)
        {
            if (!CanAddBehavior(list))
            {
                return;
            }
            SerializedProperty behaviors = _target.ParameterBehaviors;
            int index = behaviors.arraySize;
            behaviors.InsertArrayElementAtIndex(index);
            SerializedProperty behavior = behaviors.GetArrayElementAtIndex(index);
            NftSdkFields.SetEnumByName(behavior.FindPropertyRelative(
                NftSdkFields.BehaviorTargetMode), "ForwardToAnimator");
            NftSdkFields.SetEnumByName(behavior.FindPropertyRelative(
                NftSdkFields.BehaviorCombineMode), "Max");
            behavior.FindPropertyRelative(NftSdkFields.BehaviorOutputParameterName)
                .stringValue = string.Empty;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorTargetBlendSetName)
                .stringValue = string.Empty;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorWeightBlendSetName)
                .stringValue = string.Empty;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorTargetBlendshapeName)
                .stringValue = string.Empty;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorCustomExpression)
                .stringValue = string.Empty;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorInputTrackingKeys)
                .arraySize = 0;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorInputTrackingKeyNames)
                .arraySize = 0;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorInputInverted)
                .arraySize = 0;
            _target.SerializedObject.ApplyModifiedProperties();
            QueueRebuild();
        }

        private void RemoveBehavior(ReorderableList list)
        {
            if (!CanRemoveBehavior(list))
            {
                return;
            }
            _target.ParameterBehaviors.DeleteArrayElementAtIndex(list.index);
            _target.SerializedObject.ApplyModifiedProperties();
            QueueRebuild();
        }

        private void OnBehaviorReorder(ReorderableList list)
        {
            _target.SerializedObject.ApplyModifiedProperties();
            QueueRebuild();
        }

        private void DrawBehaviorPresets()
        {
            EditorGUILayout.LabelField("定番プリセット", EditorStyles.boldLabel);
            if (_behaviorPairFirst.Length > 0)
            {
                _behaviorPairIndex = EditorGUILayout.Popup("左右のキー",
                    _behaviorPairIndex, _behaviorPairOptions);
            }
            _behaviorShapeIndex = EditorGUILayout.Popup("対象シェイプ",
                _behaviorShapeIndex, _behaviorShapeOptions);
            NftKeyInfo first = _behaviorPairFirst.Length == 0 ? null :
                _behaviorPairFirst[_behaviorPairIndex];
            NftKeyInfo second = _behaviorPairSecond.Length == 0 ? null :
                _behaviorPairSecond[_behaviorPairIndex];
            string shape = _behaviorShapeIndex == 0 ? null :
                _behaviorShapeOptions[_behaviorShapeIndex];
            DrawPresetButton("左右まとめ（P1）を作る", NftExpressionPreset.Pair,
                first, second, shape);
            NftKeyInfo closedLeft = NftKeyCatalog.Find("EyeClosedLeft");
            NftKeyInfo closedRight = NftKeyCatalog.Find("EyeClosedRight");
            string blink = ResolvePresetShape(closedLeft, closedRight, "blink");
            DrawPresetButton("まばたきの遊び（P2）", NftExpressionPreset.BlinkPlay,
                closedLeft, closedRight, blink);
            DrawPresetButton("笑うと目を閉じすぎない（P3）",
                NftExpressionPreset.SmileLimit, NftKeyCatalog.Find("MouthCornerPullLeft"),
                NftKeyCatalog.Find("MouthCornerPullRight"), blink);
            NftKeyInfo tongue = NftKeyCatalog.Find("TongueOut");
            string tongueShape = ResolvePresetShape(tongue, null, "tongue");
            DrawPresetButton("舌出しは口を開けたときだけ（P4）",
                NftExpressionPreset.TongueGate, tongue, null, tongueShape);
            _behaviorKeyIndex = EditorGUILayout.Popup("Animator へ送るキー",
                _behaviorKeyIndex, BehaviorKeyNames);
            DrawPresetButton("追加", NftExpressionPreset.Animator,
                NftKeyCatalog.Keys[_behaviorKeyIndex], null, null);
        }

        private string ResolvePresetShape(NftKeyInfo first, NftKeyInfo second,
            string hint)
        {
            if (first != null && _target.BlendshapesSetList != null &&
                _selectedSet < _target.BlendshapesSetList.arraySize)
            {
                SerializedProperty names = _target.BlendshapesSetList
                    .GetArrayElementAtIndex(_selectedSet)
                    .FindPropertyRelative(NftSdkFields.SetFaceTrackingNames);
                if (names != null && first.Index < names.arraySize)
                {
                    string mapped = names.GetArrayElementAtIndex(first.Index).stringValue;
                    if (!string.IsNullOrEmpty(mapped) &&
                        Array.IndexOf(_behaviorShapeOptions, mapped) >= 0)
                    {
                        return mapped;
                    }
                }
                if (second != null && names != null && second.Index < names.arraySize)
                {
                    string mapped = names.GetArrayElementAtIndex(second.Index).stringValue;
                    if (!string.IsNullOrEmpty(mapped) &&
                        Array.IndexOf(_behaviorShapeOptions, mapped) >= 0)
                    {
                        return mapped;
                    }
                }
            }
            if (first != null && first.Index < _keyRows.Count)
            {
                foreach (NftMappingCandidate candidate in _keyRows[first.Index].Candidates)
                {
                    if (Array.IndexOf(_behaviorShapeOptions,
                        candidate.Shape.Name) >= 0)
                    {
                        return candidate.Shape.Name;
                    }
                }
            }
            for (int i = 1; i < _behaviorShapeOptions.Length; i++)
            {
                if (_behaviorShapeOptions[i].IndexOf(hint,
                    StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return _behaviorShapeOptions[i];
                }
            }
            return null;
        }

        private void DrawPresetButton(string label, NftExpressionPreset preset,
            NftKeyInfo first, NftKeyInfo second, string shape)
        {
            bool missing = first == null ||
                (preset == NftExpressionPreset.Pair ||
                    preset == NftExpressionPreset.BlinkPlay ||
                    preset == NftExpressionPreset.SmileLimit) && second == null ||
                preset != NftExpressionPreset.Animator && string.IsNullOrEmpty(shape);
            bool requiresAll = !missing && !_useAllTrackingKeys &&
                (!first.IsBasic || second != null && !second.IsBasic ||
                    preset == NftExpressionPreset.TongueGate &&
                        !NftKeyCatalog.Find("JawOpen").IsBasic);
            bool full = _target.ParameterBehaviors.arraySize >=
                NftExpressionPresets.MaxParameterBehaviors;
            EditorGUI.BeginDisabledGroup(missing || requiresAll || full);
            if (GUILayout.Button(label))
            {
                if (_expressionPresets.Add(_target, preset, _selectedSet,
                    first, second, shape))
                {
                    QueueRebuild();
                }
                _exitGuiAfterPresetDialog = _expressionPresets.LastDialogShown;
            }
            EditorGUI.EndDisabledGroup();
            if (missing)
            {
                EditorGUILayout.HelpBox(NftExpressionPresets.MissingCandidate,
                    MessageType.Info);
            }
            else if (requiresAll)
            {
                EditorGUILayout.HelpBox(NftExpressionPresets.RequiresAllKeys,
                    MessageType.Info);
            }
        }

        private void DrawRowPairPreset(NftMappingRow row)
        {
            NftKeyInfo key = NftKeyCatalog.Keys[row.Index];
            NftKeyInfo pair = string.IsNullOrEmpty(key.PairKey) ? null :
                NftKeyCatalog.Find(key.PairKey);
            string shape = string.IsNullOrEmpty(row.PendingName) ?
                row.CurrentName : row.PendingName;
            bool missing = pair == null || string.IsNullOrEmpty(shape) ||
                Array.IndexOf(_behaviorShapeOptions, shape) < 0;
            bool requiresAll = !missing && !_useAllTrackingKeys &&
                (!key.IsBasic || !pair.IsBasic);
            bool full = _target.ParameterBehaviors == null ||
                _target.ParameterBehaviors.arraySize >=
                    NftExpressionPresets.MaxParameterBehaviors;
            EditorGUI.BeginDisabledGroup(missing || requiresAll || full);
            if (GUILayout.Button("左右まとめ（P1）を作る"))
            {
                if (_expressionPresets.Add(_target, NftExpressionPreset.Pair,
                    _selectedSet, key, pair, shape))
                {
                    QueueRebuild();
                }
                _exitGuiAfterPresetDialog = _expressionPresets.LastDialogShown;
            }
            EditorGUI.EndDisabledGroup();
            if (missing)
            {
                EditorGUILayout.HelpBox(NftExpressionPresets.MissingCandidate,
                    MessageType.Info);
            }
            else if (requiresAll)
            {
                EditorGUILayout.HelpBox(NftExpressionPresets.RequiresAllKeys,
                    MessageType.Info);
            }
        }
    }
}
