using Poyo.AvatarToolbox.Editor;
using UnityEditor;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal static class NftSettingHelperEntry
    {
        [InitializeOnLoadMethod]
        private static void Register()
        {
            AvatarToolboxToolRegistry.Register("09", NftSettingHelperWindow.Open);
        }
    }
}
