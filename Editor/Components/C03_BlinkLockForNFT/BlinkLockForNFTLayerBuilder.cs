using System.Collections.Generic;
using System.Collections.Immutable;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;

namespace Poyo.AvatarToolbox.BlinkLockForNFT.Editor
{
    internal static class BlinkLockForNFTLayerBuilder
    {
        private static readonly string[] TrackingParameters =
        {
            BlinkLockForNFTNames.EyeTrackingParameter, BlinkLockForNFTNames.FaceTrackingParameter
        };

        internal static void Build(VirtualAnimatorController fx, List<VirtualLayer> targets,
            Dictionary<EditorCurveBinding, float> restBindings)
        {
            bool valid = true;
            foreach (string name in TrackingParameters)
            {
                if (fx.Parameters.TryGetValue(name, out var parameter) &&
                    parameter.type != AnimatorControllerParameterType.Bool)
                {
                    BlinkLockForNFTErrors.Report(ErrorSeverity.Error,
                        BlinkLockForNFTErrors.ParameterType, name);
                    valid = false;
                }
            }
            if (!valid)
            {
                return;
            }
            foreach (string name in TrackingParameters)
            {
                if (!fx.Parameters.ContainsKey(name))
                {
                    fx.Parameters = fx.Parameters.SetItem(name, new AnimatorControllerParameter
                    {
                        name = name,
                        type = AnimatorControllerParameterType.Bool,
                        defaultBool = false
                    });
                }
            }

            // NOTE: 元の Controller やクリップを保つため、仮想 Controller に追加した設定はビルド結果にだけ含める。
            VirtualLayer layer = fx.AddLayer(new LayerPriority(int.MaxValue), BlinkLockForNFTNames.LayerName);
            layer.DefaultWeight = 1f;
            layer.BlendingMode = AnimatorLayerBlendingMode.Override;
            VirtualStateMachine machine = layer.StateMachine;
            // NOTE: WD OFF でもモーションが None だと既定値が書き戻されるため、空クリップを使う。
            VirtualClip empty = VirtualClip.Create(BlinkLockForNFTNames.EmptyClipName);
            VirtualState unlocked = machine.AddState(BlinkLockForNFTNames.UnlockedState, empty);
            unlocked.WriteDefaultValues = false;
            unlocked.Behaviours = CreateControls(targets, false);
            machine.DefaultState = unlocked;

            VirtualState resetting = null;
            if (restBindings.Count > 0)
            {
                // NOTE: WD OFF でまばたきの途中にウェイトを 0 にすると半目の値が残る。
                // 1 フレームだけ開始時の値に戻し、その後は表情やトラッキングが設定する値をそのまま使う。
                VirtualClip reset = VirtualClip.Create(BlinkLockForNFTNames.ResetClipName);
                foreach (var binding in restBindings)
                {
                    reset.SetFloatCurve(binding.Key,
                        AnimationCurve.Constant(0f, BlinkLockForNFTNames.ResetClipDuration, binding.Value));
                }
                resetting = machine.AddState(BlinkLockForNFTNames.ResettingState, reset);
                resetting.WriteDefaultValues = false;
                resetting.Behaviours = CreateControls(targets, true);
            }

            VirtualState locked = machine.AddState(BlinkLockForNFTNames.LockedState, empty);
            locked.WriteDefaultValues = false;
            locked.Behaviours = CreateControls(targets, true);

            var trackingOff = ImmutableList.Create(
                Condition(TrackingParameters[0], AnimatorConditionMode.IfNot),
                Condition(TrackingParameters[1], AnimatorConditionMode.IfNot));
            foreach (string name in TrackingParameters)
            {
                AddTransition(unlocked, resetting ?? locked, null,
                    ImmutableList.Create(Condition(name, AnimatorConditionMode.If)));
            }
            if (resetting != null)
            {
                AddTransition(resetting, unlocked, null, trackingOff);
                AddTransition(resetting, locked, 1f, ImmutableList<AnimatorCondition>.Empty);
            }
            AddTransition(locked, unlocked, null, trackingOff);
        }

        private static ImmutableList<StateMachineBehaviour> CreateControls(List<VirtualLayer> targets, bool locked)
        {
            var behaviours = ImmutableList.CreateBuilder<StateMachineBehaviour>();
            foreach (VirtualLayer target in targets)
            {
                // NOTE: NDMF が確定時にインデックスを付け直すため、統合や並べ替えの後も同じレイヤーを指せる。
                // ウェイトが 0 の間も、対象レイヤーの StateMachineBehaviour はトラッキングを切り替えられる。
                // 既存のステートや遷移を保ち、手前のレイヤーが動かす目の表情を残すためにウェイトを変える。
                var control = ScriptableObject.CreateInstance<VRCAnimatorLayerControl>();
                control.playable = VRC_AnimatorLayerControl.BlendableLayer.FX;
                control.layer = target.VirtualLayerIndex;
                control.goalWeight = locked ? 0f : target.DefaultWeight;
                control.blendDuration = 0f;
                control.debugString = string.Empty;
                behaviours.Add(control);
            }
            return behaviours.ToImmutable();
        }

        private static AnimatorCondition Condition(string parameter, AnimatorConditionMode mode)
        {
            return new AnimatorCondition { parameter = parameter, mode = mode };
        }

        private static void AddTransition(VirtualState source, VirtualState destination, float? exitTime,
            ImmutableList<AnimatorCondition> conditions)
        {
            VirtualStateTransition transition = VirtualStateTransition.Create();
            transition.SetDestination(destination);
            transition.ExitTime = exitTime;
            transition.Duration = 0f;
            transition.HasFixedDuration = true;
            transition.CanTransitionToSelf = false;
            transition.Conditions = conditions;
            source.Transitions = source.Transitions.Add(transition);
        }
    }
}
