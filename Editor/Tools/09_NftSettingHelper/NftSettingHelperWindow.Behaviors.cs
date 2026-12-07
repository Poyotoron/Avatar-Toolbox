using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed partial class NftSettingHelperWindow
    {
        private sealed class BehaviorFields
        {
            internal SerializedProperty TargetMode;
            internal SerializedProperty OutputParameter;
            internal SerializedProperty TargetSet;
            internal SerializedProperty WeightSet;
            internal SerializedProperty TargetShape;
            internal SerializedProperty Combine;
            internal SerializedProperty Expression;
            internal SerializedProperty Keys;
            internal SerializedProperty Names;
            internal SerializedProperty Inverted;
        }
        private static readonly string[] BehaviorKeyNames = BuildBehaviorKeyNames();
        private static readonly GUIContent InputInvertedLabel = new GUIContent("反転");
        private static readonly GUIContent OutputParameterLabel =
            new GUIContent("出力先パラメーター名");
        private static readonly GUIContent CustomExpressionLabel = new GUIContent("カスタム式");
        private static readonly GUIContent MissingCandidateStatus =
            new GUIContent("候補なし", NftExpressionPresets.MissingCandidate);
        private static readonly GUIContent RequiresAllKeysStatus =
            new GUIContent("全キーが必要", NftExpressionPresets.RequiresAllKeys);
        private static readonly GUIContent FullPresetStatus = new GUIContent("登録上限");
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
        private BehaviorFields[] _behaviorFields = new BehaviorFields[0];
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
            _behaviorFields = new BehaviorFields[count];
            bool all = _basicFields[1] != null && _basicFields[1].boolValue;
            string lipSync = NftSdkFields.GetEnumName(_basicFields[5]);
            for (int i = 0; i < count; i++)
            {
                SerializedProperty behavior = behaviors.GetArrayElementAtIndex(i);
                BehaviorFields fields = new BehaviorFields
                {
                    TargetMode = behavior.FindPropertyRelative(NftSdkFields.BehaviorTargetMode),
                    OutputParameter = behavior.FindPropertyRelative(
                        NftSdkFields.BehaviorOutputParameterName),
                    TargetSet = behavior.FindPropertyRelative(NftSdkFields.BehaviorTargetBlendSetName),
                    WeightSet = behavior.FindPropertyRelative(NftSdkFields.BehaviorWeightBlendSetName),
                    TargetShape = behavior.FindPropertyRelative(
                        NftSdkFields.BehaviorTargetBlendshapeName),
                    Combine = behavior.FindPropertyRelative(NftSdkFields.BehaviorCombineMode),
                    Expression = behavior.FindPropertyRelative(NftSdkFields.BehaviorCustomExpression),
                    Keys = behavior.FindPropertyRelative(NftSdkFields.BehaviorInputTrackingKeys),
                    Names = behavior.FindPropertyRelative(NftSdkFields.BehaviorInputTrackingKeyNames),
                    Inverted = behavior.FindPropertyRelative(NftSdkFields.BehaviorInputInverted)
                };
                _behaviorFields[i] = fields;
                if (NftSdkFields.GetEnumName(fields.Combine) != "Custom")
                {
                    continue;
                }
                NftExpressionResult result = NftExpressionValidator.Validate(
                    fields.Expression.stringValue,
                    all, lipSync);
                _behaviorErrors[i] = result.Error;
                _behaviorWarnings[i] = result.Warning;
            }
        }

        private void DrawBehaviorsTab()
        {
            _behaviorsScroll = EditorGUILayout.BeginScrollView(_behaviorsScroll);
            if (_behaviorList == null)
            {
                EditorGUILayout.HelpBox("動作ルールを読み取れません。", MessageType.Error);
                EditorGUILayout.EndScrollView();
                return;
            }
            _exitGuiAfterPresetDialog = false;
            _target.SerializedObject.Update();
            EditorGUI.BeginDisabledGroup(IsPreviewing ||
                EditorApplication.isPlayingOrWillChangePlaymode);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawBehaviorPresets();
            EditorGUILayout.EndVertical();
            GUILayout.Space(6f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUI.BeginChangeCheck();
            _behaviorList.DoLayoutList();
            if (EditorGUI.EndChangeCheck())
            {
                _target.SerializedObject.ApplyModifiedProperties();
                QueueRebuild();
            }
            EditorGUILayout.HelpBox(NftExpressionValidator.ValidationNotice,
                MessageType.Info);
            EditorGUILayout.EndVertical();
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndScrollView();
            if (_exitGuiAfterPresetDialog)
            {
                GUIUtility.ExitGUI();
            }
        }

        private void DrawBehaviorHeader(Rect rect)
        {
            EditorGUI.LabelField(rect, "登録済みの動作ルール（Parameter Behaviors）");
        }

        private float BehaviorHeight(int index)
        {
            if (_target == null || index >= _behaviorFields.Length)
            {
                return EditorGUIUtility.singleLineHeight;
            }
            BehaviorFields fields = _behaviorFields[index];
            SerializedProperty inputs = fields.Keys;
            string combine = NftSdkFields.GetEnumName(fields.Combine);
            SerializedProperty names = fields.Names;
            SerializedProperty inverted = fields.Inverted;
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
            if (_target == null || index >= _behaviorFields.Length)
            {
                return;
            }
            BehaviorFields fields = _behaviorFields[index];
            rect.y += 3f;
            rect.height = EditorGUIUtility.singleLineHeight;
            SerializedProperty targetMode = fields.TargetMode;
            DrawEnumPopup(rect, targetMode, "動作の種類");
            NextBehaviorLine(ref rect);
            string mode = NftSdkFields.GetEnumName(targetMode);
            if (mode == "ForwardToAnimator")
            {
                EditorGUI.PropertyField(rect, fields.OutputParameter, OutputParameterLabel);
            }
            else if (mode == "ApplyBlendSetWeight")
            {
                DrawSetPopup(rect, fields.TargetSet, false);
            }
            else
            {
                DrawShapePopup(rect, fields.TargetShape);
            }
            NextBehaviorLine(ref rect);
            DrawSetPopup(rect, fields.WeightSet, true);
            NextBehaviorLine(ref rect);
            SerializedProperty combine = fields.Combine;
            DrawEnumPopup(rect, combine, "合成方法");
            NextBehaviorLine(ref rect);
            DrawBehaviorInputs(ref rect, index, fields.Keys, fields.Names,
                fields.Inverted);
            if (NftSdkFields.GetEnumName(combine) == "Custom")
            {
                EditorGUI.PropertyField(rect, fields.Expression, CustomExpressionLabel);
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
                SerializedProperty invertedItem = inverted.GetArrayElementAtIndex(i);
                bool newInverted = EditorGUI.ToggleLeft(invertRect, InputInvertedLabel,
                    invertedItem.boolValue);
                if (newInverted != invertedItem.boolValue)
                {
                    invertedItem.boolValue = newInverted;
                }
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
            int changed = EditorGUI.Popup(rect, allowEmpty ? "重み連動セット" :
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
            int changed = EditorGUI.Popup(rect, "対象ブレンドシェイプ", selected,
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
            EditorGUILayout.LabelField("定番プリセットから追加", EditorStyles.boldLabel);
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
            NftKeyInfo closedLeft = NftKeyCatalog.Find("EyeClosedLeft");
            NftKeyInfo closedRight = NftKeyCatalog.Find("EyeClosedRight");
            string blink = ResolvePresetShape(closedLeft, closedRight, "blink");
            DrawPresetButton("まばたきの遊び（P2）",
                "目を少し細めただけでは閉じないよう遊びを付けます",
                NftExpressionPreset.BlinkPlay,
                closedLeft, closedRight, blink);
            DrawPresetButton("笑うと目を閉じすぎない（P3）",
                "笑顔のときにまばたきの上限を下げ、目の潰れを防ぎます",
                NftExpressionPreset.SmileLimit, NftKeyCatalog.Find("MouthCornerPullLeft"),
                NftKeyCatalog.Find("MouthCornerPullRight"), blink);
            NftKeyInfo tongue = NftKeyCatalog.Find("TongueOut");
            string tongueShape = ResolvePresetShape(tongue, null, "tongue");
            DrawPresetButton("舌出しは口を開けたときだけ（P4）",
                "口を閉じた状態で舌が貫通するのを防ぎます",
                NftExpressionPreset.TongueGate, tongue, null, tongueShape);
            DrawPresetButton("左右まとめ（P1）",
                "左右のキーを 1 つのブレンドシェイプにまとめ、セット側の重複を外します",
                NftExpressionPreset.Pair, first, second, shape);
            _behaviorKeyIndex = EditorGUILayout.Popup("Animator へ送るキー",
                _behaviorKeyIndex, BehaviorKeyNames);
            DrawPresetButton("Animator へ送る（P5）",
                "選んだキーの値を Animator パラメーター（PAT/NFT/<キー名>）へ送ります",
                NftExpressionPreset.Animator,
                NftKeyCatalog.Keys[_behaviorKeyIndex], null, null);
        }

        private string ResolvePresetShape(NftKeyInfo first, NftKeyInfo second,
            string hint)
        {
            if (first != null && _target.BlendshapesSetList != null &&
                _selectedSet < _target.BlendshapesSetList.arraySize)
            {
                SerializedProperty names = _selectedTrackingNames;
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

        private void DrawPresetButton(string label, string explanation,
            NftExpressionPreset preset,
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
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, GUILayout.Width(220f));
            EditorGUILayout.LabelField(explanation, EditorStyles.miniLabel);
            EditorGUILayout.LabelField(missing ? MissingCandidateStatus :
                requiresAll ? RequiresAllKeysStatus :
                full ? FullPresetStatus : GUIContent.none,
                EditorStyles.miniLabel, GUILayout.Width(76f));
            EditorGUI.BeginDisabledGroup(missing || requiresAll || full);
            if (GUILayout.Button("追加", GUILayout.Width(72f)))
            {
                if (_expressionPresets.Add(_target, preset, _selectedSet,
                    first, second, shape))
                {
                    QueueRebuild();
                }
                _exitGuiAfterPresetDialog = _expressionPresets.LastDialogShown;
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawRowPairPreset(NftMappingRow row)
        {
            NftKeyInfo key = NftKeyCatalog.Keys[row.Index];
            string partnerKeyName = !string.IsNullOrEmpty(row.SharedPartnerKey) ?
                row.SharedPartnerKey : key.PairKey;
            NftKeyInfo pair = string.IsNullOrEmpty(partnerKeyName) ? null :
                NftKeyCatalog.Find(partnerKeyName);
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
            if (GUILayout.Button("左右まとめルールを作成", GUILayout.Width(170f)))
            {
                if (_expressionPresets.Add(_target, NftExpressionPreset.Pair,
                    _selectedSet, key, pair, shape))
                {
                    QueueRebuild();
                }
                _exitGuiAfterPresetDialog = _expressionPresets.LastDialogShown;
            }
            EditorGUI.EndDisabledGroup();
        }
    }
}
