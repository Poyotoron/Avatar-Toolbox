using System;
using UnityEditor;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal enum NftExpressionPreset { Pair, BlinkPlay, SmileLimit, TongueGate, Animator }

    internal sealed class NftExpressionPresets
    {
        internal const string MissingCandidate = "対象となるブレンドシェイプまたはキーが候補に見つかりません。";
        internal const string RequiresAllKeys = "このプリセットを使うには、「すべてのトラッキングキーを使う」を有効にしてください。";
        internal const int MaxParameterBehaviors = 128;
        internal const int MaxParameterBehaviorInputs = 32;
        private const string UndoName = "Add NFT Parameter Behavior";

        internal bool LastDialogShown { get; private set; }

        internal bool Add(NftAvatarTarget target, NftExpressionPreset preset, int setIndex,
            NftKeyInfo first, NftKeyInfo second, string shape)
        {
            LastDialogShown = false;
            if (target == null || target.Descriptor == null ||
                target.ParameterBehaviors == null ||
                target.ParameterBehaviors.arraySize >= MaxParameterBehaviors ||
                first == null ||
                (preset != NftExpressionPreset.Animator && string.IsNullOrEmpty(shape)) ||
                ((preset == NftExpressionPreset.Pair ||
                    preset == NftExpressionPreset.BlinkPlay ||
                    preset == NftExpressionPreset.SmileLimit) && second == null))
            {
                return false;
            }
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            SerializedProperty all = serialized.FindProperty(NftSdkFields.UseAllTrackingKeys);
            if (all != null && !all.boolValue &&
                (!first.IsBasic || second != null && !second.IsBasic))
            {
                return false;
            }
            LastDialogShown = true;
            string description = Description(preset);
            if (!EditorUtility.DisplayDialog("プリセットの追加", description,
                "追加", "キャンセル"))
            {
                return false;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            Undo.RecordObject(target.Descriptor, UndoName);
            SerializedProperty behaviors = target.ParameterBehaviors;
            int index = behaviors.arraySize;
            behaviors.InsertArrayElementAtIndex(index);
            SerializedProperty behavior = behaviors.GetArrayElementAtIndex(index);
            WriteBehavior(behavior, preset, first, second, shape);
            ClearMappings(target.BlendshapesSetList, setIndex, preset, first,
                second, shape);
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            return true;
        }

        private static void WriteBehavior(SerializedProperty behavior,
            NftExpressionPreset preset, NftKeyInfo first, NftKeyInfo second,
            string shape)
        {
            string targetMode = preset == NftExpressionPreset.Animator ?
                "ForwardToAnimator" : preset == NftExpressionPreset.SmileLimit ?
                    "LimitBlendshapeMax" : "ApplyToBlendshape";
            string combine = preset == NftExpressionPreset.Pair ||
                preset == NftExpressionPreset.Animator ? "Max" : "Custom";
            // NOTE: 列挙値の順序が変わっても同じ設定を選べるよう、名前で書き込む。
            NftSdkFields.SetEnumByName(behavior.FindPropertyRelative(
                NftSdkFields.BehaviorTargetMode), targetMode);
            NftSdkFields.SetEnumByName(behavior.FindPropertyRelative(
                NftSdkFields.BehaviorCombineMode), combine);
            behavior.FindPropertyRelative(NftSdkFields.BehaviorOutputParameterName)
                .stringValue = preset == NftExpressionPreset.Animator ?
                    "PAT/NFT/" + first.Name : string.Empty;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorTargetBlendSetName)
                .stringValue = string.Empty;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorWeightBlendSetName)
                .stringValue = string.Empty;
            behavior.FindPropertyRelative(NftSdkFields.BehaviorTargetBlendshapeName)
                .stringValue = preset == NftExpressionPreset.Animator ? string.Empty : shape;
            string expression = string.Empty;
            if (preset == NftExpressionPreset.BlinkPlay)
            {
                expression = "clamp((max(EyeClosedLeft, EyeClosedRight) - 0.1) / 0.8, 0, 1)";
            }
            else if (preset == NftExpressionPreset.SmileLimit)
            {
                expression = "1 - 0.5 * max(MouthCornerPullLeft, MouthCornerPullRight)";
            }
            else if (preset == NftExpressionPreset.TongueGate)
            {
                expression = "min(TongueOut, clamp(JawOpen * 4, 0, 1))";
            }
            behavior.FindPropertyRelative(NftSdkFields.BehaviorCustomExpression)
                .stringValue = expression;
            SerializedProperty keys = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorInputTrackingKeys);
            SerializedProperty names = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorInputTrackingKeyNames);
            SerializedProperty inverted = behavior.FindPropertyRelative(
                NftSdkFields.BehaviorInputInverted);
            int count = second == null ? 1 : 2;
            keys.arraySize = count;
            names.arraySize = count;
            inverted.arraySize = count;
            WriteInput(keys, names, inverted, 0, first);
            if (second != null)
            {
                WriteInput(keys, names, inverted, 1, second);
            }
        }

        internal static void WriteInput(SerializedProperty keys, SerializedProperty names,
            SerializedProperty inverted, int index, NftKeyInfo key)
        {
            keys.GetArrayElementAtIndex(index).intValue = key.Index;
            names.GetArrayElementAtIndex(index).stringValue = key.Name;
            inverted.GetArrayElementAtIndex(index).boolValue = false;
        }

        private static void ClearMappings(SerializedProperty sets, int setIndex,
            NftExpressionPreset preset, NftKeyInfo first, NftKeyInfo second,
            string shape)
        {
            if (sets == null || setIndex < 0 || setIndex >= sets.arraySize ||
                preset == NftExpressionPreset.SmileLimit ||
                preset == NftExpressionPreset.Animator)
            {
                return;
            }
            SerializedProperty names = sets.GetArrayElementAtIndex(setIndex)
                .FindPropertyRelative(NftSdkFields.SetFaceTrackingNames);
            if (names == null)
            {
                return;
            }
            ClearSlot(names, first.Index, shape,
                preset == NftExpressionPreset.BlinkPlay);
            if (second != null)
            {
                ClearSlot(names, second.Index, shape,
                    preset == NftExpressionPreset.BlinkPlay);
            }
        }

        private static void ClearSlot(SerializedProperty names, int index,
            string shape, bool matchingOnly)
        {
            if (index < 0 || index >= names.arraySize)
            {
                return;
            }
            SerializedProperty slot = names.GetArrayElementAtIndex(index);
            if (!matchingOnly || slot.stringValue == shape)
            {
                slot.stringValue = string.Empty;
            }
        }

        private static string Description(NftExpressionPreset preset)
        {
            if (preset == NftExpressionPreset.Pair)
            {
                return "左右のキーを 1 つにまとめる動作ルールを追加し、対象セット内の左右割り当てを外します。";
            }
            if (preset == NftExpressionPreset.BlinkPlay)
            {
                return "まばたきに遊びを付ける動作ルールを追加し、対象セット内の同じブレンドシェイプ割り当てを外します。";
            }
            if (preset == NftExpressionPreset.SmileLimit)
            {
                return "笑顔に合わせてまばたきの上限を下げる動作ルールを追加します。";
            }
            if (preset == NftExpressionPreset.TongueGate)
            {
                return "口の開きに合わせて舌出しを制限する動作ルールを追加し、対象セット内の TongueOut 割り当てを外します。";
            }
            return "選んだキーの値を Animator パラメーターへ送る動作ルールを追加します。";
        }
    }
}
