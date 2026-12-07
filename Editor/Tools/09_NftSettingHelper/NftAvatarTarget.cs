using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftAvatarTarget
    {
        internal readonly VRCAvatarDescriptor Descriptor;
        internal readonly GameObject RootGameObject;
        internal readonly SerializedObject SerializedObject;
        internal readonly Transform Head;
        internal readonly Transform LeftEye;
        internal readonly Transform RightEye;
        internal readonly Transform Jaw;
        internal readonly Transform ConfiguredLeftEye;
        internal readonly Transform ConfiguredRightEye;
        internal readonly SerializedProperty FaceTrackingMeshes;
        internal readonly SerializedProperty BlendshapesSetList;
        internal readonly SerializedProperty ParameterBehaviors;

        internal NftAvatarTarget(VRCAvatarDescriptor descriptor)
        {
            Descriptor = descriptor;
            RootGameObject = descriptor.gameObject;
            SerializedObject = new SerializedObject(descriptor);
            FaceTrackingMeshes = SerializedObject.FindProperty(NftSdkFields.FaceTrackingMeshes);
            BlendshapesSetList = SerializedObject.FindProperty(NftSdkFields.BlendshapesSetList);
            ParameterBehaviors = SerializedObject.FindProperty(NftSdkFields.ParameterBehaviors);
            SerializedProperty leftEyeProperty = SerializedObject.FindProperty(NftSdkFields.EyeLookLeftEye);
            SerializedProperty rightEyeProperty = SerializedObject.FindProperty(NftSdkFields.EyeLookRightEye);
            if (leftEyeProperty != null)
            {
                ConfiguredLeftEye = leftEyeProperty.objectReferenceValue as Transform;
            }
            if (rightEyeProperty != null)
            {
                ConfiguredRightEye = rightEyeProperty.objectReferenceValue as Transform;
            }
            Animator animator = RootGameObject.GetComponent<Animator>();
            if (animator != null && animator.avatar != null && animator.avatar.isValid &&
                animator.isHuman && animator.isActiveAndEnabled)
            {
                Head = animator.GetBoneTransform(HumanBodyBones.Head);
                LeftEye = animator.GetBoneTransform(HumanBodyBones.LeftEye);
                RightEye = animator.GetBoneTransform(HumanBodyBones.RightEye);
                Jaw = animator.GetBoneTransform(HumanBodyBones.Jaw);
            }
        }
    }
}
