using System;
using System.Collections.Generic;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEngine;

namespace Poyo.AvatarToolbox.BlinkLockForNFT.Editor
{
    internal static class BlinkLockForNFTDetector
    {
        private const string BlendShapePrefix = "blendShape.";

        internal static List<VirtualLayer> Collect(VirtualAnimatorController fx, ICollection<string> blinkNames,
            PATBlinkLockForNFT component, Dictionary<EditorCurveBinding, float> restBindings, List<string> missing,
            List<string> baseLayer)
        {
            var targets = new List<VirtualLayer>();
            var found = new HashSet<string>(StringComparer.Ordinal);
            if (fx != null)
            {
                int index = 0;
                foreach (VirtualLayer layer in fx.Layers)
                {
                    bool isBase = index == 0;
                    index++;
                    if (layer.Name == BlinkLockForNFTNames.LayerName)
                    {
                        continue;
                    }
                    if (component.manualLayers)
                    {
                        if (string.IsNullOrEmpty(layer.Name) || !component.layerNames.Contains(layer.Name))
                        {
                            continue;
                        }
                        found.Add(layer.Name);
                    }
                    // NOTE: 先頭のレイヤーはウェイトが常に 1 なので停止できない。
                    if (isBase)
                    {
                        if (component.manualLayers)
                        {
                            baseLayer.Add(layer.Name);
                        }
                        continue;
                    }

                    var clips = new List<VirtualClip>();
                    CollectMachine(layer.StateMachine, clips, new HashSet<VirtualStateMachine>(),
                        new HashSet<VirtualMotion>());
                    bool hasBlink = CollectRestBindings(clips, blinkNames, restBindings);
                    if (component.manualLayers || hasBlink)
                    {
                        targets.Add(layer);
                    }
                }
            }

            if (component.manualLayers)
            {
                foreach (string name in component.layerNames)
                {
                    if (!string.IsNullOrEmpty(name) && found.Add(name))
                    {
                        missing.Add(name);
                    }
                }
            }
            return targets;
        }

        private static void CollectMachine(VirtualStateMachine machine, List<VirtualClip> clips,
            HashSet<VirtualStateMachine> visitedMachines, HashSet<VirtualMotion> visitedMotions)
        {
            if (machine == null || !visitedMachines.Add(machine))
            {
                return;
            }
            foreach (var child in machine.States)
            {
                CollectMotion(child.State.Motion, clips, visitedMotions);
            }
            foreach (var child in machine.StateMachines)
            {
                CollectMachine(child.StateMachine, clips, visitedMachines, visitedMotions);
            }
        }

        private static void CollectMotion(VirtualMotion motion, List<VirtualClip> clips,
            HashSet<VirtualMotion> visited)
        {
            if (motion == null || !visited.Add(motion))
            {
                return;
            }
            if (motion is VirtualClip clip)
            {
                clips.Add(clip);
            }
            else if (motion is VirtualBlendTree tree)
            {
                foreach (var child in tree.Children)
                {
                    CollectMotion(child.Motion, clips, visited);
                }
            }
        }

        private static bool CollectRestBindings(List<VirtualClip> clips, ICollection<string> blinkNames,
            Dictionary<EditorCurveBinding, float> restBindings)
        {
            bool hasBlink = false;
            foreach (VirtualClip clip in clips)
            {
                if (!clip.Settings.loopTime)
                {
                    continue;
                }
                foreach (EditorCurveBinding binding in clip.GetFloatCurveBindings())
                {
                    if (binding.type != typeof(SkinnedMeshRenderer) ||
                        !binding.propertyName.StartsWith(BlendShapePrefix, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    string name = binding.propertyName.Substring(BlendShapePrefix.Length);
                    if (!blinkNames.Contains(name) &&
                        name.IndexOf(BlinkLockForNFTNames.BlinkKeyword, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    AnimationCurve curve = clip.GetFloatCurve(binding);
                    if (!IsBlinkCurve(curve))
                    {
                        continue;
                    }
                    hasBlink = true;
                    restBindings[binding] = curve.Evaluate(0f);
                }
            }
            return hasBlink;
        }

        private static bool IsBlinkCurve(AnimationCurve curve)
        {
            if (curve == null || curve.length < 2 || curve[curve.length - 1].time < BlinkLockForNFTNames.MinimumLength)
            {
                return false;
            }
            float min = curve[0].value;
            float max = min;
            for (int i = 1; i < curve.length; i++)
            {
                float value = curve[i].value;
                min = Mathf.Min(min, value);
                max = Mathf.Max(max, value);
            }
            return max - min >= BlinkLockForNFTNames.MinimumRange;
        }
    }
}
