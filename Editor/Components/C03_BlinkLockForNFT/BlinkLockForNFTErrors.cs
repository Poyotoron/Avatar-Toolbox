using System;
using System.Collections.Generic;
using nadena.dev.ndmf;
using nadena.dev.ndmf.localization;

namespace Poyo.AvatarToolbox.BlinkLockForNFT.Editor
{
    internal static class BlinkLockForNFTErrors
    {
        private const string Prefix = "pat.blink-lock-for-nft.";
        internal const string Multiple = Prefix + "error.multiple";
        internal const string NoLayerNames = Prefix + "error.no-layer-names";
        internal const string ParameterType = Prefix + "error.parameter-type";
        internal const string NoLayers = Prefix + "warn.no-layers";
        internal const string DescriptorBlink = Prefix + "warn.descriptor-blink";
        internal const string MissingLayers = Prefix + "warn.missing-layers";
        internal const string BaseLayer = Prefix + "warn.base-layer";

        internal const string MultipleText = "PAT Blink Lock For NFT がアバターに 2 つ以上あります。1 つにしてください。";
        internal const string NoLayerNamesText = "止めるレイヤー名を 1 つ以上入力してください。";
        internal const string DescriptorBlinkText =
            "このアバターは VRChat 標準のまばたき（Eyelids = Blendshapes）を使っています。このコンポーネントでは止められません。" +
            "FaceEmo のまばたき置換を有効にするか、Descriptor の Eyelids を Face Tracking に設定してください。";

        private static readonly Dictionary<string, string> Messages = new Dictionary<string, string>
        {
            { Multiple, "PAT Blink Lock For NFT: 2 つ以上あります" },
            { Multiple + ":description", MultipleText },
            { NoLayerNames, "PAT Blink Lock For NFT: レイヤー名が未入力です" },
            { NoLayerNames + ":description", NoLayerNamesText },
            { ParameterType, "PAT Blink Lock For NFT: パラメーターの型が違います" },
            { ParameterType + ":description", "FX のパラメーター {0} が Bool ではありません。Bool に変更してください。" },
            { NoLayers, "PAT Blink Lock For NFT: まばたきレイヤーが見つかりません" },
            { NoLayers + ":description",
                "FX にまばたきアニメーションを繰り返すレイヤーが見つかりませんでした。まばたきブレンドシェイプ名を確認するか、止めるレイヤーを自分で指定してください。" },
            { DescriptorBlink, "PAT Blink Lock For NFT: VRChat 標準のまばたきが使われています" },
            { DescriptorBlink + ":description", DescriptorBlinkText },
            { MissingLayers, "PAT Blink Lock For NFT: レイヤーが見つかりません" },
            { MissingLayers + ":description", "次のレイヤーは FX に見つかりませんでした: {0}" },
            { BaseLayer, "PAT Blink Lock For NFT: ベースレイヤーは止められません" },
            { BaseLayer + ":description", "{0} は FX の先頭レイヤーのため、ウェイトを変更できません。" }
        };

        private static readonly Localizer Localizer = new Localizer(
            "ja-JP", () => new List<(string, Func<string, string>)> { ("ja-JP", Lookup) });

        internal static void Report(ErrorSeverity severity, string key, params object[] args)
        {
            ErrorReport.ReportError(Localizer, severity, key, args);
        }

        private static string Lookup(string key)
        {
            if (key.EndsWith(":hint", StringComparison.Ordinal))
            {
                return string.Empty;
            }
            return Messages.TryGetValue(key, out string message) ? message : null;
        }
    }
}
