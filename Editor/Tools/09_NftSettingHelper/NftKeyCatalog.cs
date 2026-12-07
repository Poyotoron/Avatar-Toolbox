using System.Collections.Generic;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal enum NftKeyCategory { Eyes, Brows, Nose, Cheek, Jaw, Lip, Mouth, Tongue, Throat, Other }
    internal enum NftKeySide { None, Left, Right }
    internal enum NftGazeDirection { None, Left, Right, Up, Down }

    internal sealed class NftKeyInfo
    {
        internal readonly int Index;
        internal readonly string Name;
        internal readonly bool IsBasic;
        internal readonly NftKeyCategory Category;
        internal readonly NftAnalysisRegion Region;
        internal readonly NftKeySide Side;
        internal readonly string PairKey;
        internal readonly Vector3 ExpectedDirection;
        internal readonly bool SideWordIsDirection;
        internal readonly string SynonymGroup;

        internal NftKeyInfo(int index, string name, bool isBasic, NftKeyCategory category,
            NftAnalysisRegion region, NftKeySide side, string pairKey, Vector3 expectedDirection,
            bool sideWordIsDirection, string synonymGroup)
        {
            Index = index;
            Name = name;
            IsBasic = isBasic;
            Category = category;
            Region = region;
            Side = side;
            PairKey = pairKey;
            ExpectedDirection = expectedDirection;
            SideWordIsDirection = sideWordIsDirection;
            SynonymGroup = synonymGroup;
        }
    }

    internal static class NftKeyCatalog
    {
        internal static readonly NftKeyInfo[] Keys =
        {
            new NftKeyInfo(0, "EyeLookOutRight", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Right, "EyeLookOutLeft",
                new Vector3(1f, 0f, 0f), false, "EyeLookOut"),
            new NftKeyInfo(1, "EyeLookInRight", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Right, "EyeLookInLeft",
                new Vector3(-1f, 0f, 0f), false, "EyeLookIn"),
            new NftKeyInfo(2, "EyeLookUpRight", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Right, "EyeLookUpLeft",
                new Vector3(0f, 1f, 0f), false, "EyeLookUp"),
            new NftKeyInfo(3, "EyeLookDownRight", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Right, "EyeLookDownLeft",
                new Vector3(0f, -1f, 0f), false, "EyeLookDown"),
            new NftKeyInfo(4, "EyeLookOutLeft", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Left, "EyeLookOutRight",
                new Vector3(-1f, 0f, 0f), false, "EyeLookOut"),
            new NftKeyInfo(5, "EyeLookInLeft", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Left, "EyeLookInRight",
                new Vector3(1f, 0f, 0f), false, "EyeLookIn"),
            new NftKeyInfo(6, "EyeLookUpLeft", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Left, "EyeLookUpRight",
                new Vector3(0f, 1f, 0f), false, "EyeLookUp"),
            new NftKeyInfo(7, "EyeLookDownLeft", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Left, "EyeLookDownRight",
                new Vector3(0f, -1f, 0f), false, "EyeLookDown"),
            new NftKeyInfo(8, "EyeClosedRight", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Right, "EyeClosedLeft",
                new Vector3(0f, -1f, 0f), false, "EyeClosed"),
            new NftKeyInfo(9, "EyeClosedLeft", true, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Left, "EyeClosedRight",
                new Vector3(0f, -1f, 0f), false, "EyeClosed"),
            new NftKeyInfo(10, "EyeDilationRight", false, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Right, "EyeDilationLeft",
                new Vector3(0f, 0f, 0f), false, "EyeDilation"),
            new NftKeyInfo(11, "EyeDilationLeft", false, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Left, "EyeDilationRight",
                new Vector3(0f, 0f, 0f), false, "EyeDilation"),
            new NftKeyInfo(12, "EyeConstrictRight", false, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Right, "EyeConstrictLeft",
                new Vector3(0f, 0f, 0f), false, "EyeConstrict"),
            new NftKeyInfo(13, "EyeConstrictLeft", false, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Left, "EyeConstrictRight",
                new Vector3(0f, 0f, 0f), false, "EyeConstrict"),
            new NftKeyInfo(14, "EyeSquintRight", false, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Right, "EyeSquintLeft",
                new Vector3(0f, -1f, 0f), false, "EyeSquint"),
            new NftKeyInfo(15, "EyeSquintLeft", false, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Left, "EyeSquintRight",
                new Vector3(0f, -1f, 0f), false, "EyeSquint"),
            new NftKeyInfo(16, "EyeWideRight", false, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Right, "EyeWideLeft",
                new Vector3(0f, 1f, 0f), false, "EyeWide"),
            new NftKeyInfo(17, "EyeWideLeft", false, NftKeyCategory.Eyes,
                NftAnalysisRegion.Eye, NftKeySide.Left, "EyeWideRight",
                new Vector3(0f, 1f, 0f), false, "EyeWide"),
            new NftKeyInfo(18, "BrowPinchRight", false, NftKeyCategory.Brows,
                NftAnalysisRegion.Brow, NftKeySide.Right, "BrowPinchLeft",
                new Vector3(-1f, 0f, 0f), false, "BrowDown"),
            new NftKeyInfo(19, "BrowPinchLeft", false, NftKeyCategory.Brows,
                NftAnalysisRegion.Brow, NftKeySide.Left, "BrowPinchRight",
                new Vector3(1f, 0f, 0f), false, "BrowDown"),
            new NftKeyInfo(20, "BrowLowererRight", false, NftKeyCategory.Brows,
                NftAnalysisRegion.Brow, NftKeySide.Right, "BrowLowererLeft",
                new Vector3(0f, -1f, 0f), false, "BrowDown"),
            new NftKeyInfo(21, "BrowLowererLeft", false, NftKeyCategory.Brows,
                NftAnalysisRegion.Brow, NftKeySide.Left, "BrowLowererRight",
                new Vector3(0f, -1f, 0f), false, "BrowDown"),
            new NftKeyInfo(22, "BrowInnerUpRight", false, NftKeyCategory.Brows,
                NftAnalysisRegion.Brow, NftKeySide.Right, "BrowInnerUpLeft",
                new Vector3(0f, 1f, 0f), false, "BrowUp"),
            new NftKeyInfo(23, "BrowInnerUpLeft", false, NftKeyCategory.Brows,
                NftAnalysisRegion.Brow, NftKeySide.Left, "BrowInnerUpRight",
                new Vector3(0f, 1f, 0f), false, "BrowUp"),
            new NftKeyInfo(24, "BrowOuterUpRight", false, NftKeyCategory.Brows,
                NftAnalysisRegion.Brow, NftKeySide.Right, "BrowOuterUpLeft",
                new Vector3(0f, 1f, 0f), false, "BrowUp"),
            new NftKeyInfo(25, "BrowOuterUpLeft", false, NftKeyCategory.Brows,
                NftAnalysisRegion.Brow, NftKeySide.Left, "BrowOuterUpRight",
                new Vector3(0f, 1f, 0f), false, "BrowUp"),
            new NftKeyInfo(26, "NasalDilationRight", false, NftKeyCategory.Nose,
                NftAnalysisRegion.CheekNose, NftKeySide.Right, "NasalDilationLeft",
                new Vector3(1f, 0f, 0f), false, "NasalDilation"),
            new NftKeyInfo(27, "NasalDilationLeft", false, NftKeyCategory.Nose,
                NftAnalysisRegion.CheekNose, NftKeySide.Left, "NasalDilationRight",
                new Vector3(-1f, 0f, 0f), false, "NasalDilation"),
            new NftKeyInfo(28, "NasalConstrictRight", false, NftKeyCategory.Nose,
                NftAnalysisRegion.CheekNose, NftKeySide.Right, "NasalConstrictLeft",
                new Vector3(-1f, 0f, 0f), false, "NasalConstrict"),
            new NftKeyInfo(29, "NasalConstrictLeft", false, NftKeyCategory.Nose,
                NftAnalysisRegion.CheekNose, NftKeySide.Left, "NasalConstrictRight",
                new Vector3(1f, 0f, 0f), false, "NasalConstrict"),
            new NftKeyInfo(30, "CheekSquintRight", false, NftKeyCategory.Cheek,
                NftAnalysisRegion.CheekNose, NftKeySide.Right, "CheekSquintLeft",
                new Vector3(0f, 1f, 0f), false, "CheekSquint"),
            new NftKeyInfo(31, "CheekSquintLeft", false, NftKeyCategory.Cheek,
                NftAnalysisRegion.CheekNose, NftKeySide.Left, "CheekSquintRight",
                new Vector3(0f, 1f, 0f), false, "CheekSquint"),
            new NftKeyInfo(32, "CheekPuffRight", false, NftKeyCategory.Cheek,
                NftAnalysisRegion.CheekNose, NftKeySide.Right, "CheekPuffLeft",
                new Vector3(0f, 0f, 1f), false, "CheekPuff"),
            new NftKeyInfo(33, "CheekPuffLeft", false, NftKeyCategory.Cheek,
                NftAnalysisRegion.CheekNose, NftKeySide.Left, "CheekPuffRight",
                new Vector3(0f, 0f, 1f), false, "CheekPuff"),
            new NftKeyInfo(34, "CheekSuckRight", false, NftKeyCategory.Cheek,
                NftAnalysisRegion.CheekNose, NftKeySide.Right, "CheekSuckLeft",
                new Vector3(0f, 0f, -1f), false, "CheekSuck"),
            new NftKeyInfo(35, "CheekSuckLeft", false, NftKeyCategory.Cheek,
                NftAnalysisRegion.CheekNose, NftKeySide.Left, "CheekSuckRight",
                new Vector3(0f, 0f, -1f), false, "CheekSuck"),
            new NftKeyInfo(36, "JawOpen", false, NftKeyCategory.Jaw,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, -1f, 0f), false, "JawOpen"),
            new NftKeyInfo(37, "JawRight", false, NftKeyCategory.Jaw,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "JawLeft",
                new Vector3(1f, 0f, 0f), true, "Jaw"),
            new NftKeyInfo(38, "JawLeft", false, NftKeyCategory.Jaw,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "JawRight",
                new Vector3(-1f, 0f, 0f), true, "Jaw"),
            new NftKeyInfo(39, "JawForward", false, NftKeyCategory.Jaw,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 0f, 1f), false, "JawForward"),
            new NftKeyInfo(40, "JawBackward", false, NftKeyCategory.Jaw,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 0f, -1f), false, "JawBackward"),
            new NftKeyInfo(41, "JawClench", false, NftKeyCategory.Jaw,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 0f, 0f), false, "JawClench"),
            new NftKeyInfo(42, "JawMandibleRaise", false, NftKeyCategory.Jaw,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 1f, 0f), false, "JawMandibleRaise"),
            new NftKeyInfo(43, "MouthClosed", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 0f, 0f), false, "MouthClosed"),
            new NftKeyInfo(44, "LipSuckUpperRight", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "LipSuckUpperLeft",
                new Vector3(0f, 0f, -1f), false, "LipSuckUpper"),
            new NftKeyInfo(45, "LipSuckUpperLeft", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "LipSuckUpperRight",
                new Vector3(0f, 0f, -1f), false, "LipSuckUpper"),
            new NftKeyInfo(46, "LipSuckLowerRight", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "LipSuckLowerLeft",
                new Vector3(0f, 0f, -1f), false, "LipSuckLower"),
            new NftKeyInfo(47, "LipSuckLowerLeft", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "LipSuckLowerRight",
                new Vector3(0f, 0f, -1f), false, "LipSuckLower"),
            new NftKeyInfo(48, "LipSuckCornerRight", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "LipSuckCornerLeft",
                new Vector3(0f, 0f, -1f), false, "LipSuckCorner"),
            new NftKeyInfo(49, "LipSuckCornerLeft", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "LipSuckCornerRight",
                new Vector3(0f, 0f, -1f), false, "LipSuckCorner"),
            new NftKeyInfo(50, "LipFunnelUpperRight", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "LipFunnelUpperLeft",
                new Vector3(0f, 0f, 1f), false, "LipFunnel"),
            new NftKeyInfo(51, "LipFunnelUpperLeft", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "LipFunnelUpperRight",
                new Vector3(0f, 0f, 1f), false, "LipFunnel"),
            new NftKeyInfo(52, "LipFunnelLowerRight", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "LipFunnelLowerLeft",
                new Vector3(0f, 0f, 1f), false, "LipFunnel"),
            new NftKeyInfo(53, "LipFunnelLowerLeft", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "LipFunnelLowerRight",
                new Vector3(0f, 0f, 1f), false, "LipFunnel"),
            new NftKeyInfo(54, "LipPuckerUpperRight", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "LipPuckerUpperLeft",
                new Vector3(0f, 0f, 1f), false, "LipPucker"),
            new NftKeyInfo(55, "LipPuckerUpperLeft", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "LipPuckerUpperRight",
                new Vector3(0f, 0f, 1f), false, "LipPucker"),
            new NftKeyInfo(56, "LipPuckerLowerRight", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "LipPuckerLowerLeft",
                new Vector3(0f, 0f, 1f), false, "LipPucker"),
            new NftKeyInfo(57, "LipPuckerLowerLeft", false, NftKeyCategory.Lip,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "LipPuckerLowerRight",
                new Vector3(0f, 0f, 1f), false, "LipPucker"),
            new NftKeyInfo(58, "MouthUpperUpRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthUpperUpLeft",
                new Vector3(0f, 1f, 0f), false, "MouthUpperUp"),
            new NftKeyInfo(59, "MouthUpperUpLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthUpperUpRight",
                new Vector3(0f, 1f, 0f), false, "MouthUpperUp"),
            new NftKeyInfo(60, "MouthUpperDeepenRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthUpperDeepenLeft",
                new Vector3(0f, 0f, 0f), false, "MouthUpperDeepen"),
            new NftKeyInfo(61, "MouthUpperDeepenLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthUpperDeepenRight",
                new Vector3(0f, 0f, 0f), false, "MouthUpperDeepen"),
            new NftKeyInfo(62, "NoseSneerRight", false, NftKeyCategory.Nose,
                NftAnalysisRegion.CheekNose, NftKeySide.Right, "NoseSneerLeft",
                new Vector3(0f, 1f, 0f), false, "NoseSneer"),
            new NftKeyInfo(63, "NoseSneerLeft", false, NftKeyCategory.Nose,
                NftAnalysisRegion.CheekNose, NftKeySide.Left, "NoseSneerRight",
                new Vector3(0f, 1f, 0f), false, "NoseSneer"),
            new NftKeyInfo(64, "MouthLowerDownRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthLowerDownLeft",
                new Vector3(0f, -1f, 0f), false, "MouthLowerDown"),
            new NftKeyInfo(65, "MouthLowerDownLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthLowerDownRight",
                new Vector3(0f, -1f, 0f), false, "MouthLowerDown"),
            new NftKeyInfo(66, "MouthUpperRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "MouthUpperLeft",
                new Vector3(1f, 0f, 0f), true, "MouthRightLeft"),
            new NftKeyInfo(67, "MouthUpperLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "MouthUpperRight",
                new Vector3(-1f, 0f, 0f), true, "MouthRightLeft"),
            new NftKeyInfo(68, "MouthLowerRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "MouthLowerLeft",
                new Vector3(1f, 0f, 0f), true, "MouthRightLeft"),
            new NftKeyInfo(69, "MouthLowerLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "MouthLowerRight",
                new Vector3(-1f, 0f, 0f), true, "MouthRightLeft"),
            new NftKeyInfo(70, "MouthCornerPullRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthCornerPullLeft",
                new Vector3(1f, 0f, 0f), false, "MouthSmile"),
            new NftKeyInfo(71, "MouthCornerPullLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthCornerPullRight",
                new Vector3(-1f, 0f, 0f), false, "MouthSmile"),
            new NftKeyInfo(72, "MouthCornerSlantRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthCornerSlantLeft",
                new Vector3(0f, 0f, 0f), false, "MouthSmile"),
            new NftKeyInfo(73, "MouthCornerSlantLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthCornerSlantRight",
                new Vector3(0f, 0f, 0f), false, "MouthSmile"),
            new NftKeyInfo(74, "MouthFrownRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthFrownLeft",
                new Vector3(0f, -1f, 0f), false, "MouthSad"),
            new NftKeyInfo(75, "MouthFrownLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthFrownRight",
                new Vector3(0f, -1f, 0f), false, "MouthSad"),
            new NftKeyInfo(76, "MouthStretchRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthStretchLeft",
                new Vector3(1f, 0f, 0f), false, "MouthSad"),
            new NftKeyInfo(77, "MouthStretchLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthStretchRight",
                new Vector3(-1f, 0f, 0f), false, "MouthSad"),
            new NftKeyInfo(78, "MouthDimpleRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthDimpleLeft",
                new Vector3(0f, 0f, 0f), false, "MouthDimple"),
            new NftKeyInfo(79, "MouthDimpleLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthDimpleRight",
                new Vector3(0f, 0f, 0f), false, "MouthDimple"),
            new NftKeyInfo(80, "MouthRaiserUpper", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 1f, 0f), false, "MouthRaiserUpper"),
            new NftKeyInfo(81, "MouthRaiserLower", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 1f, 0f), false, "MouthRaiserLower"),
            new NftKeyInfo(82, "MouthPressRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthPressLeft",
                new Vector3(0f, 0f, -1f), false, "MouthPress"),
            new NftKeyInfo(83, "MouthPressLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthPressRight",
                new Vector3(0f, 0f, -1f), false, "MouthPress"),
            new NftKeyInfo(84, "MouthTightenerRight", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Right, "MouthTightenerLeft",
                new Vector3(0f, 0f, 0f), false, "MouthTightener"),
            new NftKeyInfo(85, "MouthTightenerLeft", false, NftKeyCategory.Mouth,
                NftAnalysisRegion.MouthJaw, NftKeySide.Left, "MouthTightenerRight",
                new Vector3(0f, 0f, 0f), false, "MouthTightener"),
            new NftKeyInfo(86, "TongueOut", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 0f, 1f), false, "TongueOut"),
            new NftKeyInfo(87, "TongueUp", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 1f, 0f), false, "TongueUp"),
            new NftKeyInfo(88, "TongueDown", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, -1f, 0f), false, "TongueDown"),
            new NftKeyInfo(89, "TongueRight", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "TongueLeft",
                new Vector3(1f, 0f, 0f), true, "Tongue"),
            new NftKeyInfo(90, "TongueLeft", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "TongueRight",
                new Vector3(-1f, 0f, 0f), true, "Tongue"),
            new NftKeyInfo(91, "TongueRoll", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 0f, 0f), false, "TongueRoll"),
            new NftKeyInfo(92, "TongueBendDown", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, -1f, 0f), false, "TongueBendDown"),
            new NftKeyInfo(93, "TongueCurlUp", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 1f, 0f), false, "TongueCurlUp"),
            new NftKeyInfo(94, "TongueSquish", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 0f, 0f), false, "TongueSquish"),
            new NftKeyInfo(95, "TongueFlat", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, null,
                new Vector3(0f, 0f, 0f), false, "TongueFlat"),
            new NftKeyInfo(96, "TongueTwistRight", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "TongueTwistLeft",
                new Vector3(1f, 0f, 0f), true, "TongueTwist"),
            new NftKeyInfo(97, "TongueTwistLeft", false, NftKeyCategory.Tongue,
                NftAnalysisRegion.MouthJaw, NftKeySide.None, "TongueTwistRight",
                new Vector3(-1f, 0f, 0f), true, "TongueTwist"),
            new NftKeyInfo(98, "SoftPalateClose", false, NftKeyCategory.Throat,
                NftAnalysisRegion.Other, NftKeySide.None, null,
                new Vector3(0f, 0f, 0f), false, "SoftPalateClose"),
            new NftKeyInfo(99, "ThroatSwallow", false, NftKeyCategory.Throat,
                NftAnalysisRegion.Other, NftKeySide.None, null,
                new Vector3(0f, 0f, 0f), false, "ThroatSwallow"),
            new NftKeyInfo(100, "NeckFlexRight", false, NftKeyCategory.Throat,
                NftAnalysisRegion.Other, NftKeySide.None, "NeckFlexLeft",
                new Vector3(1f, 0f, 0f), true, "NeckFlex"),
            new NftKeyInfo(101, "NeckFlexLeft", false, NftKeyCategory.Throat,
                NftAnalysisRegion.Other, NftKeySide.None, "NeckFlexRight",
                new Vector3(-1f, 0f, 0f), true, "NeckFlex"),
        };

        internal static readonly string[] VisemeSlots =
        {
            "sil", "PP", "FF", "TH", "DD", "kk", "CH", "SS", "nn", "RR",
            "aa", "E", "ih", "oh", "ou"
        };

        private static readonly Dictionary<string, NftKeyInfo> ByName = BuildByName();

        internal static NftKeyInfo Find(string name)
        {
            NftKeyInfo key;
            return ByName.TryGetValue(name, out key) ? key : null;
        }

        internal static NftGazeDirection GetGazeDirection(NftKeyInfo key)
        {
            if (key == null)
            {
                return NftGazeDirection.None;
            }
            switch (key.Name)
            {
                case "EyeLookOutRight":
                case "EyeLookInLeft":
                    return NftGazeDirection.Right;
                case "EyeLookOutLeft":
                case "EyeLookInRight":
                    return NftGazeDirection.Left;
                case "EyeLookUpRight":
                case "EyeLookUpLeft":
                    return NftGazeDirection.Up;
                case "EyeLookDownRight":
                case "EyeLookDownLeft":
                    return NftGazeDirection.Down;
                default:
                    return NftGazeDirection.None;
            }
        }

        internal static NftKeyInfo GetGazePartner(NftKeyInfo key)
        {
            if (key == null)
            {
                return null;
            }
            switch (key.Name)
            {
                case "EyeLookOutRight": return Find("EyeLookInLeft");
                case "EyeLookInLeft": return Find("EyeLookOutRight");
                case "EyeLookOutLeft": return Find("EyeLookInRight");
                case "EyeLookInRight": return Find("EyeLookOutLeft");
                case "EyeLookUpRight": return Find("EyeLookUpLeft");
                case "EyeLookUpLeft": return Find("EyeLookUpRight");
                case "EyeLookDownRight": return Find("EyeLookDownLeft");
                case "EyeLookDownLeft": return Find("EyeLookDownRight");
                default: return null;
            }
        }

        private static Dictionary<string, NftKeyInfo> BuildByName()
        {
            Dictionary<string, NftKeyInfo> result = new Dictionary<string, NftKeyInfo>();
            foreach (NftKeyInfo key in Keys)
            {
                result.Add(key.Name, key);
            }
            return result;
        }
    }
}
