using VRC.SDK3.Avatars.Components;

namespace Poyo.AvatarToolbox.BlinkLockForNFT.Editor
{
    internal static class BlinkLockForNFTNames
    {
        internal const string LayerName = "PAT Blink Lock For NFT";
        internal const string LockedState = "Locked";
        internal const string UnlockedState = "Unlocked";
        internal const string ResettingState = "Resetting";
        internal const string EmptyClipName = "PAT Blink Lock For NFT (Empty)";
        internal const string ResetClipName = "PAT Blink Lock For NFT (Reset)";
        internal const string EyeTrackingParameter = "UserEyeTracking";
        internal const string FaceTrackingParameter = "UserFaceTracking";
        internal const string BlinkKeyword = "blink";
        internal const float MinimumRange = 50f;
        internal const float MinimumLength = 1f;
        internal const float ResetClipDuration = 1f / 60f;
        internal const string FaceEmoBlinkDisabler = "jp.suzuryg.face-emo.blink-disabler";

        internal static string FindDescriptorBlink(VRCAvatarDescriptor descriptor)
        {
            // NOTE: Unity の参照が破棄されているときも検出できるよう、== null で確かめる。
            if (descriptor == null || !descriptor.enableEyeLook)
            {
                return null;
            }
            var eyeLook = descriptor.customEyeLookSettings;
            if (eyeLook.eyelidType != VRCAvatarDescriptor.EyelidType.Blendshapes ||
                eyeLook.eyelidsSkinnedMesh == null || eyeLook.eyelidsBlendshapes == null ||
                eyeLook.eyelidsBlendshapes.Length == 0)
            {
                return null;
            }
            var mesh = eyeLook.eyelidsSkinnedMesh.sharedMesh;
            int index = eyeLook.eyelidsBlendshapes[0];
            if (mesh == null || index < 0 || index >= mesh.blendShapeCount)
            {
                return null;
            }
            return mesh.GetBlendShapeName(index);
        }
    }
}
