using System;
using System.Collections.Generic;
using UnityEditor;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal static class NftSdkFields
    {
        private static readonly Dictionary<string, string[]> EnumNamesByProperty =
            new Dictionary<string, string[]>();
        internal const string EnableFaceTracking = "enableFaceTracking";
        internal const string UseAllTrackingKeys = "useAllTrackingKeys";
        internal const string FaceTrackingMeshes = "faceTrackingMeshes";
        internal const string VisemeDampenMode = "visemeDampenMode";
        internal const string VisemeDampenAmount = "visemeDampenAmount";
        internal const string BlendshapesSetList = "faceTrackingBlendshapesSetList";
        internal const string ParameterBehaviors = "faceTrackingParameterBehaviors";
        internal const string SetName = "setName";
        internal const string SetWeight = "setWeight";
        internal const string SetFaceTrackingNames = "faceTrackingBlendshapeNames";
        internal const string SetFaceTrackingMultipliers = "faceTrackingBlendshapeMultipliers";
        internal const string SetVisemeNames = "visemeBlendshapeNames";
        internal const string SetVisemeMultipliers = "visemeBlendshapeMultipliers";
        internal const string BehaviorTargetMode = "targetMode";
        internal const string BehaviorOutputParameterName = "outputParameterName";
        internal const string BehaviorTargetBlendSetName = "targetBlendSetName";
        internal const string BehaviorWeightBlendSetName = "weightBlendSetName";
        internal const string BehaviorTargetBlendshapeName = "targetBlendshapeName";
        internal const string BehaviorCombineMode = "combineMode";
        internal const string BehaviorCustomExpression = "customExpression";
        internal const string BehaviorInputTrackingKeys = "inputTrackingKeys";
        internal const string BehaviorInputTrackingKeyNames = "inputTrackingKeyNames";
        internal const string BehaviorInputInverted = "inputInverted";
        internal const string EnableEyeLook = "enableEyeLook";
        internal const string EyeLookSettings = "customEyeLookSettings";
        internal const string EyeLookLeftEye = "customEyeLookSettings.leftEye";
        internal const string EyeLookRightEye = "customEyeLookSettings.rightEye";
        internal const string EyeLookGazeMode = "customEyeLookSettings.eyeGazeMode";
        internal const string EyeLookEyelidType = "customEyeLookSettings.eyelidType";
        internal const string EyeLookEyelidsSkinnedMesh = "customEyeLookSettings.eyelidsSkinnedMesh";
        internal const string EyeLookEyelidsBlendshapes = "customEyeLookSettings.eyelidsBlendshapes";
        internal const string LipSync = "lipSync";
        internal const string LipSyncJawBone = "lipSyncJawBone";
        internal const string LipSyncJawClosed = "lipSyncJawClosed";
        internal const string LipSyncJawOpen = "lipSyncJawOpen";
        internal const string MouthOpenBlendShapeName = "MouthOpenBlendShapeName";
        internal const string VisemeSkinnedMesh = "VisemeSkinnedMesh";
        internal const string VisemeBlendShapes = "VisemeBlendShapes";

        internal static string GetEnumName(SerializedProperty prop)
        {
            if (prop == null || prop.propertyType != SerializedPropertyType.Enum)
            {
                return null;
            }
            int index = prop.enumValueIndex;
            string[] names = GetEnumNames(prop);
            return index >= 0 && index < names.Length ? names[index] : null;
        }

        internal static string[] GetEnumNames(SerializedProperty prop)
        {
            string[] names;
            if (!EnumNamesByProperty.TryGetValue(prop.name, out names))
            {
                names = prop.enumNames;
                EnumNamesByProperty.Add(prop.name, names);
            }
            return names;
        }

        internal static int FindEnumIndexByName(SerializedProperty prop, string enumName)
        {
            if (prop == null || prop.propertyType != SerializedPropertyType.Enum)
            {
                return -1;
            }
            return Array.IndexOf(GetEnumNames(prop), enumName);
        }

        internal static bool SetEnumByName(SerializedProperty prop, string enumName)
        {
            int index = FindEnumIndexByName(prop, enumName);
            if (index < 0)
            {
                return false;
            }
            // NOTE: 列挙値の並びが変わっても同じ名前の設定を選べるようにする。
            prop.enumValueIndex = index;
            return true;
        }
    }
}
