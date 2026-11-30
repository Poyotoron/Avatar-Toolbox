using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Poyo.AvatarToolbox.BlinkLockForNFT.Editor
{
    internal sealed class BlinkLockForNFTIssue
    {
        internal bool IsError;
        internal string Key;
        internal string Message;
    }

    internal static class BlinkLockForNFTValidator
    {
        private const string DescriptorBlinkWarning = BlinkLockForNFTErrors.DescriptorBlinkText +
            "FaceEmo でまばたきを置き換えている場合はアップロード時に解消されます。";

        internal static void Validate(PATBlinkLockForNFT component, Transform avatarRoot,
            List<BlinkLockForNFTIssue> issues)
        {
            if (avatarRoot == null)
            {
                issues.Add(new BlinkLockForNFTIssue { Message = "アバターの中に置いてください。" });
            }
            else if (avatarRoot.GetComponentsInChildren<PATBlinkLockForNFT>(true).Length > 1)
            {
                issues.Add(new BlinkLockForNFTIssue
                {
                    IsError = true,
                    Key = BlinkLockForNFTErrors.Multiple,
                    Message = BlinkLockForNFTErrors.MultipleText
                });
            }
            if (component.manualLayers && !HasLayerNames(component))
            {
                issues.Add(new BlinkLockForNFTIssue
                {
                    IsError = true,
                    Key = BlinkLockForNFTErrors.NoLayerNames,
                    Message = BlinkLockForNFTErrors.NoLayerNamesText
                });
            }
            if (avatarRoot == null)
            {
                return;
            }
            if (component.transform != avatarRoot)
            {
                issues.Add(new BlinkLockForNFTIssue
                {
                    Message = "アバタールート（VRC Avatar Descriptor のある GameObject）に付けることをおすすめします。"
                });
            }
            if (BlinkLockForNFTNames.FindDescriptorBlink(avatarRoot.GetComponent<VRCAvatarDescriptor>()) != null)
            {
                issues.Add(new BlinkLockForNFTIssue { Message = DescriptorBlinkWarning });
            }
        }

        internal static bool HasLayerNames(PATBlinkLockForNFT component)
        {
            foreach (string name in component.layerNames)
            {
                if (!string.IsNullOrEmpty(name))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
