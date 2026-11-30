using System;
using System.Collections.Generic;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using UnityEditor;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

[assembly: ExportsPlugin(typeof(Poyo.AvatarToolbox.BlinkLockForNFT.Editor.BlinkLockForNFTPlugin))]

namespace Poyo.AvatarToolbox.BlinkLockForNFT.Editor
{
    public sealed class BlinkLockForNFTPlugin : Plugin<BlinkLockForNFTPlugin>
    {
        public override string QualifiedName => "net.maaaaa.avatar-toolbox.blink-lock-for-nft";
        public override string DisplayName => BlinkLockForNFTNames.LayerName;

        protected override void Configure()
        {
            // NOTE: まばたき置換で Eyelids が None になる前に、Descriptor から名前を読む。
            InPhase(BuildPhase.Resolving).Run("Record blink blend shape", RecordDescriptorBlink);
            // NOTE: FX の統合後にレイヤーを検出し、まばたきの置換後に Descriptor の警告を判定する。
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("nadena.dev.modular-avatar")
                .AfterPlugin(BlinkLockForNFTNames.FaceEmoBlinkDisabler)
                .WithRequiredExtension(typeof(AnimatorServicesContext), sequence =>
                {
                    sequence.Run("Lock blink while tracking", Execute);
                });
        }

        private static void RecordDescriptorBlink(BuildContext ctx)
        {
            if (ctx.AvatarRootObject.GetComponentInChildren<PATBlinkLockForNFT>(true) == null)
            {
                return;
            }
            var descriptor = ctx.AvatarRootObject.GetComponent<VRCAvatarDescriptor>();
            ctx.GetState<BlinkLockForNFTState>().DescriptorBlinkName = BlinkLockForNFTNames.FindDescriptorBlink(descriptor);
        }

        private static void Execute(BuildContext ctx)
        {
            PATBlinkLockForNFT[] components = ctx.AvatarRootObject.GetComponentsInChildren<PATBlinkLockForNFT>(true);
            if (components.Length == 0)
            {
                return;
            }
            try
            {
                if (components.Length > 1)
                {
                    BlinkLockForNFTErrors.Report(ErrorSeverity.Error, BlinkLockForNFTErrors.Multiple);
                    return;
                }

                PATBlinkLockForNFT component = components[0];
                var issues = new List<BlinkLockForNFTIssue>();
                BlinkLockForNFTValidator.Validate(component, ctx.AvatarRootTransform, issues);
                bool hasError = false;
                foreach (BlinkLockForNFTIssue issue in issues)
                {
                    if (issue.IsError)
                    {
                        BlinkLockForNFTErrors.Report(ErrorSeverity.Error, issue.Key);
                        hasError = true;
                    }
                }
                if (hasError)
                {
                    return;
                }

                var animator = ctx.Extension<AnimatorServicesContext>();
                animator.ControllerContext.Controllers.TryGetValue(VRCAvatarDescriptor.AnimLayerType.FX, out var fx);
                var restBindings = new Dictionary<EditorCurveBinding, float>();
                var missing = new List<string>();
                var baseLayer = new List<string>();
                List<VirtualLayer> targets = BlinkLockForNFTDetector.Collect(
                    fx, GetBlinkNames(ctx, component), component, restBindings, missing, baseLayer);
                if (missing.Count > 0)
                {
                    BlinkLockForNFTErrors.Report(ErrorSeverity.NonFatal, BlinkLockForNFTErrors.MissingLayers,
                        string.Join("、", missing));
                }
                foreach (string name in baseLayer)
                {
                    BlinkLockForNFTErrors.Report(ErrorSeverity.NonFatal, BlinkLockForNFTErrors.BaseLayer, name);
                }
                if (targets.Count > 0)
                {
                    BlinkLockForNFTLayerBuilder.Build(fx, targets, restBindings);
                }

                var descriptor = ctx.AvatarRootObject.GetComponent<VRCAvatarDescriptor>();
                if (BlinkLockForNFTNames.FindDescriptorBlink(descriptor) != null)
                {
                    BlinkLockForNFTErrors.Report(ErrorSeverity.NonFatal, BlinkLockForNFTErrors.DescriptorBlink);
                }
                else if (targets.Count == 0)
                {
                    BlinkLockForNFTErrors.Report(ErrorSeverity.NonFatal, BlinkLockForNFTErrors.NoLayers);
                }
            }
            finally
            {
                foreach (PATBlinkLockForNFT component in components)
                {
                    Object.DestroyImmediate(component);
                }
            }
        }

        private static HashSet<string> GetBlinkNames(BuildContext ctx, PATBlinkLockForNFT component)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            string descriptorBlink = ctx.GetState<BlinkLockForNFTState>().DescriptorBlinkName;
            if (descriptorBlink != null)
            {
                names.Add(descriptorBlink);
            }
            foreach (string name in component.blinkBlendShapes)
            {
                if (!string.IsNullOrEmpty(name))
                {
                    names.Add(name);
                }
            }
            return names;
        }
    }
}
