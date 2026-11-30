using System.Collections.Generic;
using nadena.dev.ndmf;
using UnityEngine;

namespace Poyo.AvatarToolbox.BlinkLockForNFT
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Poyo's Avatar Toolbox/PAT Blink Lock For NFT")]
    [HelpURL("https://ghp.maaaaa.net/Avatar-Toolbox/blink-lock-for-nft/")]
    public sealed class PATBlinkLockForNFT : MonoBehaviour, INDMFEditorOnly
    {
        public int dataVersion = 1;
        public List<string> blinkBlendShapes = new List<string>();
        public bool manualLayers;
        public List<string> layerNames = new List<string>();
    }
}
