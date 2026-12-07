using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftNormalizedName
    {
        internal readonly string Original;
        internal readonly string Joined;
        internal readonly string Content;
        internal readonly HashSet<string> Tokens;
        internal readonly HashSet<string> Groups;
        internal readonly HashSet<NftKeyCategory> Parts;
        internal readonly NftKeySide Side;

        internal NftNormalizedName(string original, string joined, string content,
            HashSet<string> tokens, HashSet<string> groups,
            HashSet<NftKeyCategory> parts, NftKeySide side)
        {
            Original = original;
            Joined = joined;
            Content = content;
            Tokens = tokens;
            Groups = groups;
            Parts = parts;
            Side = side;
        }
    }

    internal struct NftBilateralGazeMatch
    {
        internal NftGazeDirection Direction;
        internal float BaseScore;
        internal bool IsBareEye;
    }

    internal static class NftNameMatcher
    {
        private static readonly Regex CamelBoundary = new Regex(
            @"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])",
            RegexOptions.Compiled);
        private static readonly Regex Splitter = new Regex(@"[_\-./\s]+", RegexOptions.Compiled);
        private static readonly string[] FixedPrefixes =
        {
            "blendShape.", "vrc.", "v_", "ft_", "ft/", "Fcl_"
        };
        private static readonly Dictionary<string, NftKeyCategory> Parts = BuildParts();
        private static readonly Dictionary<string, string> Synonyms = BuildSynonyms();
        private static readonly Dictionary<string, NftNormalizedName> Cache =
            new Dictionary<string, NftNormalizedName>(StringComparer.Ordinal);
        private static readonly Dictionary<string, NftBilateralGazeMatch> BilateralGazeCache =
            new Dictionary<string, NftBilateralGazeMatch>(StringComparer.Ordinal);
        private static readonly string[] GazeStems =
            { "eyelook", "looking", "eyes", "gaze", "look", "eye", "視線", "目" };

        internal static NftNormalizedName Normalize(string value)
        {
            if (value == null)
            {
                value = string.Empty;
            }
            NftNormalizedName cached;
            if (Cache.TryGetValue(value, out cached))
            {
                return cached;
            }
            string trimmed = value.Trim();
            string withoutPrefix = RemovePrefix(trimmed);
            string separated = CamelBoundary.Replace(withoutPrefix, " ");
            string[] rawTokens = Splitter.Split(separated);
            List<string> tokens = new List<string>();
            foreach (string raw in rawTokens)
            {
                string token = NormalizeToken(raw);
                if (token.Length == 0)
                {
                    continue;
                }
                if (token.Length > 1 && (token[0] == '左' || token[0] == '右'))
                {
                    tokens.Add(token.Substring(0, 1));
                    token = token.Substring(1);
                }
                if (token.Length > 1 && (token[token.Length - 1] == '左' || token[token.Length - 1] == '右'))
                {
                    tokens.Add(token.Substring(0, token.Length - 1));
                    tokens.Add(token.Substring(token.Length - 1));
                }
                else
                {
                    tokens.Add(token);
                }
            }
            NftKeySide side = NftKeySide.None;
            HashSet<string> contentTokens = new HashSet<string>();
            HashSet<NftKeyCategory> parts = new HashSet<NftKeyCategory>();
            StringBuilder joined = new StringBuilder();
            StringBuilder content = new StringBuilder();
            foreach (string token in tokens)
            {
                NftKeySide tokenSide = GetSide(token);
                joined.Append(token);
                if (tokenSide != NftKeySide.None)
                {
                    side = tokenSide;
                    continue;
                }
                contentTokens.Add(token);
                content.Append(token);
                NftKeyCategory part;
                if (Parts.TryGetValue(token, out part))
                {
                    parts.Add(part);
                }
            }
            HashSet<string> groups = FindGroups(tokens, contentTokens, content.ToString());
            string directionalGroup;
            if (side != NftKeySide.None && Synonyms.TryGetValue(
                content.ToString() + side.ToString().ToLowerInvariant(), out directionalGroup))
            {
                groups.Add(directionalGroup);
            }
            NftNormalizedName result = new NftNormalizedName(
                value, joined.ToString(), content.ToString(), contentTokens, groups, parts, side);
            Cache[value] = result;
            return result;
        }

        internal static float ScoreKey(string shapeName, NftKeyInfo key)
        {
            if (key == null || string.IsNullOrEmpty(shapeName))
            {
                return 0f;
            }
            NftNormalizedName shape = Normalize(shapeName);
            NftNormalizedName expected = Normalize(key.Name);
            if (!key.SideWordIsDirection &&
                key.Side != NftKeySide.None &&
                shape.Side != NftKeySide.None && shape.Side != key.Side)
            {
                return 0f;
            }
            if (string.Equals(shapeName, key.Name, StringComparison.Ordinal))
            {
                return 1f;
            }
            if (string.Equals(shapeName, key.Name, StringComparison.OrdinalIgnoreCase))
            {
                return 0.97f;
            }
            float score = 0f;
            if (shape.Joined == expected.Joined)
            {
                score = 0.95f;
            }
            if (shape.Groups.Count == 1 && shape.Groups.Contains(key.SynonymGroup) &&
                !HasPartConflict(shape.Parts, key.Category) &&
                DirectionMatches(shape, key))
            {
                score = Math.Max(score, 0.90f);
            }
            // NOTE: 動作方向を示す左右語を除くと、逆方向のブレンドシェイプが高得点になってしまうため残す。
            if (key.SideWordIsDirection && shape.Side != expected.Side)
            {
                return score;
            }
            float jaccard = Jaccard(shape.Tokens, expected.Tokens);
            if (jaccard >= 0.5f)
            {
                score = Math.Max(score, 0.5f + 0.35f * jaccard);
            }
            if (shape.Content.Length >= 4 && expected.Content.Length >= 4)
            {
                float similarity = LevenshteinSimilarity(shape.Content, expected.Content);
                if (similarity >= 0.75f)
                {
                    score = Math.Max(score, 0.45f + 0.4f * (similarity - 0.75f) / 0.25f);
                }
            }
            return score;
        }

        internal static float ScoreBilateralGaze(string shapeName, NftKeyInfo key)
        {
            if (key == null || string.IsNullOrEmpty(shapeName))
            {
                return 0f;
            }
            NftGazeDirection expected = NftKeyCatalog.GetGazeDirection(key);
            NftBilateralGazeMatch match = MatchBilateralGaze(shapeName);
            return expected != NftGazeDirection.None && match.Direction == expected ?
                match.BaseScore : 0f;
        }

        internal static NftBilateralGazeMatch MatchBilateralGaze(string shapeName)
        {
            if (string.IsNullOrEmpty(shapeName))
            {
                return default(NftBilateralGazeMatch);
            }
            NftBilateralGazeMatch match;
            if (BilateralGazeCache.TryGetValue(shapeName, out match))
            {
                return match;
            }
            match = ParseBilateralGaze(shapeName);
            BilateralGazeCache[shapeName] = match;
            return match;
        }

        private static NftBilateralGazeMatch ParseBilateralGaze(string shapeName)
        {
            // NOTE: 両眼共通の視線ブレンドシェイプは目の左右ではなく視線方向を表す。look right は EyeLookOutRight と EyeLookInLeft の両方に対応する。
            string separated = CamelBoundary.Replace(RemovePrefix(shapeName.Trim()), " ");
            List<string> tokens = new List<string>();
            foreach (string raw in Splitter.Split(separated))
            {
                string token = NormalizeToken(raw);
                if (token.Length == 0)
                {
                    continue;
                }
                if (token.Length > 1 && (token[0] == '左' || token[0] == '右'))
                {
                    tokens.Add(token.Substring(0, 1));
                    token = token.Substring(1);
                }
                string trailingSide = null;
                if (token.Length > 1 &&
                    (token[token.Length - 1] == '左' || token[token.Length - 1] == '右'))
                {
                    trailingSide = token.Substring(token.Length - 1);
                    token = token.Substring(0, token.Length - 1);
                }
                AddGazeTokens(token, tokens);
                if (trailingSide != null)
                {
                    tokens.Add(trailingSide);
                }
            }

            int directions = 0;
            NftGazeDirection matchedDirection = NftGazeDirection.None;
            bool look = false;
            bool looking = false;
            bool eye = false;
            int stems = 0;
            foreach (string token in tokens)
            {
                NftGazeDirection direction = GetDirectionToken(token);
                if (direction != NftGazeDirection.None)
                {
                    directions++;
                    matchedDirection = direction;
                }
                else if (token == "look" || token == "gaze" || token == "視線")
                {
                    look = true;
                    stems++;
                }
                else if (token == "looking")
                {
                    looking = true;
                    stems++;
                }
                else if (token == "eye" || token == "eyes" || token == "め" ||
                    token == "目")
                {
                    eye = true;
                    stems++;
                }
                else
                {
                    return default(NftBilateralGazeMatch);
                }
            }
            if (directions != 1 || stems == 0 || look && looking ||
                looking && (eye || matchedDirection != NftGazeDirection.Up &&
                    matchedDirection != NftGazeDirection.Down))
            {
                return default(NftBilateralGazeMatch);
            }
            return new NftBilateralGazeMatch
            {
                Direction = matchedDirection,
                BaseScore = looking ? 0.80f : 0.95f,
                IsBareEye = eye && !look && !looking
            };
        }

        private static void AddGazeTokens(string token, List<string> tokens)
        {
            foreach (string stem in GazeStems)
            {
                if (!token.StartsWith(stem, StringComparison.Ordinal) || token.Length == stem.Length)
                {
                    continue;
                }
                string suffix = token.Substring(stem.Length);
                if (GetDirectionToken(suffix) == NftGazeDirection.None ||
                    stem == "looking" && suffix != "up" && suffix != "down")
                {
                    continue;
                }
                if (stem == "eyelook")
                {
                    tokens.Add("eye");
                    tokens.Add("look");
                }
                else
                {
                    tokens.Add(stem);
                }
                tokens.Add(suffix);
                return;
            }
            tokens.Add(token);
        }

        private static NftGazeDirection GetDirectionToken(string token)
        {
            switch (token)
            {
                case "right": case "r": case "rt": case "右": case "みぎ":
                    return NftGazeDirection.Right;
                case "left": case "l": case "lt": case "左": case "ひだり":
                    return NftGazeDirection.Left;
                case "up": case "上": case "うえ":
                    return NftGazeDirection.Up;
                case "down": case "下": case "した":
                    return NftGazeDirection.Down;
                default:
                    return NftGazeDirection.None;
            }
        }

        internal static float ScoreViseme(string shapeName, string slot)
        {
            if (string.IsNullOrEmpty(shapeName) || string.IsNullOrEmpty(slot))
            {
                return 0f;
            }
            string name = shapeName.Trim();
            if (string.Equals(name, "vrc.v_" + slot, StringComparison.OrdinalIgnoreCase))
            {
                return 1f;
            }
            if (string.Equals(name, "v_" + slot, StringComparison.OrdinalIgnoreCase))
            {
                return 0.95f;
            }
            if (name.EndsWith("_" + slot, StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith("." + slot, StringComparison.OrdinalIgnoreCase))
            {
                return 0.90f;
            }
            string japanese = null;
            switch (slot)
            {
                case "aa":
                    japanese = "あ";
                    break;
                case "ih":
                    japanese = "い";
                    break;
                case "ou":
                    japanese = "う";
                    break;
                case "E":
                    japanese = "え";
                    break;
                case "oh":
                    japanese = "お";
                    break;
            }
            if (japanese != null && NormalizeToken(name) == japanese)
            {
                return 0.90f;
            }
            if (slot.Length >= 2 && Normalize(name).Tokens.Contains(slot.ToLowerInvariant()))
            {
                return 0.70f;
            }
            return 0f;
        }

        private static bool DirectionMatches(NftNormalizedName shape, NftKeyInfo key)
        {
            if (!key.SideWordIsDirection)
            {
                return true;
            }
            NftNormalizedName expected = Normalize(key.Name);
            return shape.Side == expected.Side;
        }

        private static bool HasPartConflict(HashSet<NftKeyCategory> parts, NftKeyCategory category)
        {
            foreach (NftKeyCategory part in parts)
            {
                if (part != NftKeyCategory.Other && part != category)
                {
                    return true;
                }
            }
            return false;
        }

        private static string RemovePrefix(string value)
        {
            string result = value;
            bool removed = true;
            while (removed)
            {
                removed = false;
                foreach (string prefix in FixedPrefixes)
                {
                    if (result.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        result = result.Substring(prefix.Length);
                        removed = true;
                        break;
                    }
                }
            }
            int underscore = result.IndexOf('_');
            if (underscore >= 1 && underscore <= 3)
            {
                string first = result.Substring(0, underscore);
                bool letters = true;
                foreach (char c in first)
                {
                    if (!char.IsLetter(c) || c > 127)
                    {
                        letters = false;
                    }
                }
                string remainder = result.Substring(underscore + 1);
                string next = Splitter.Split(CamelBoundary.Replace(remainder, " "))[0];
                first = NormalizeToken(first);
                next = NormalizeToken(next);
                if (letters && !IsKnownToken(first) && IsKnownToken(next))
                {
                    result = remainder;
                }
            }
            return result;
        }

        private static bool IsKnownToken(string token)
        {
            return Parts.ContainsKey(token) || Synonyms.ContainsKey(token) ||
                GetSide(token) != NftKeySide.None;
        }

        private static NftKeySide GetSide(string token)
        {
            if (token == "l" || token == "left" || token == "lt" || token == "左")
            {
                return NftKeySide.Left;
            }
            if (token == "r" || token == "right" || token == "rt" || token == "右")
            {
                return NftKeySide.Right;
            }
            return NftKeySide.None;
        }

        private static string NormalizeToken(string value)
        {
            string normalized = value.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
            StringBuilder builder = new StringBuilder(normalized.Length);
            foreach (char c in normalized)
            {
                builder.Append(c >= 'ァ' && c <= 'ヶ' ? (char)(c - 0x60) : c);
            }
            return builder.ToString();
        }

        private static HashSet<string> FindGroups(List<string> rawTokens,
            HashSet<string> contentTokens, string content)
        {
            HashSet<string> groups = new HashSet<string>();
            string group;
            if (Synonyms.TryGetValue(content, out group))
            {
                groups.Add(group);
            }
            foreach (string token in contentTokens)
            {
                if (Parts.ContainsKey(token))
                {
                    continue;
                }
                if (Synonyms.TryGetValue(token, out group))
                {
                    groups.Add(group);
                }
            }
            foreach (string token in rawTokens)
            {
                if (Synonyms.TryGetValue(token, out group))
                {
                    groups.Add(group);
                }
            }
            return groups;
        }

        private static float Jaccard(HashSet<string> left, HashSet<string> right)
        {
            int intersection = 0;
            foreach (string token in left)
            {
                if (right.Contains(token))
                {
                    intersection++;
                }
            }
            int union = left.Count + right.Count - intersection;
            return union == 0 ? 0f : (float)intersection / union;
        }

        private static float LevenshteinSimilarity(string left, string right)
        {
            int[,] distance = new int[left.Length + 1, right.Length + 1];
            for (int i = 0; i <= left.Length; i++)
            {
                distance[i, 0] = i;
            }
            for (int j = 0; j <= right.Length; j++)
            {
                distance[0, j] = j;
            }
            for (int i = 1; i <= left.Length; i++)
            {
                for (int j = 1; j <= right.Length; j++)
                {
                    int cost = left[i - 1] == right[j - 1] ? 0 : 1;
                    distance[i, j] = Math.Min(Math.Min(
                        distance[i - 1, j] + 1, distance[i, j - 1] + 1),
                        distance[i - 1, j - 1] + cost);
                }
            }
            return 1f - (float)distance[left.Length, right.Length] /
                Math.Max(left.Length, right.Length);
        }

        private static Dictionary<string, NftKeyCategory> BuildParts()
        {
            Dictionary<string, NftKeyCategory> result = new Dictionary<string, NftKeyCategory>();
            AddParts(result, NftKeyCategory.Eyes, "eye eyes め 目");
            AddParts(result, NftKeyCategory.Brows, "brow まゆ 眉");
            AddParts(result, NftKeyCategory.Mouth, "mouth mth くち 口");
            AddParts(result, NftKeyCategory.Lip, "lip lips くちびる 唇");
            AddParts(result, NftKeyCategory.Jaw, "jaw あご 顎");
            AddParts(result, NftKeyCategory.Cheek, "cheek ほお 頬");
            AddParts(result, NftKeyCategory.Nose, "nose はな 鼻");
            AddParts(result, NftKeyCategory.Tongue, "tongue した 舌");
            AddParts(result, NftKeyCategory.Other, "teeth は 歯");
            return result;
        }

        private static void AddParts(Dictionary<string, NftKeyCategory> target,
            NftKeyCategory category, string words)
        {
            foreach (string word in words.Split(' '))
            {
                target[NormalizeToken(word)] = category;
            }
        }

        private static Dictionary<string, string> BuildSynonyms()
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            AddSynonyms(result, "EyeClosed", "eyeclosed blink close closed eyeclose まばたき 瞬き めとじ 目閉じ とじ 閉じ");
            AddSynonyms(result, "EyeWide", "eyewide wide みひらき 見開き びっくり");
            AddSynonyms(result, "EyeSquint", "eyesquint squint ほそめ 細め");
            AddSynonyms(result, "BrowUp", "browup browinnerup browouterup まゆうえ 眉上 まゆあげ 眉上げ");
            AddSynonyms(result, "BrowDown", "browdown browlowerer まゆした 眉下 おこりまゆ 怒り眉");
            AddSynonyms(result, "CheekPuff", "cheekpuff ほおふくらみ 頬膨らみ ぷくー");
            AddSynonyms(result, "CheekSquint", "cheeksquint ほおあげ 頬上げ");
            AddSynonyms(result, "NoseSneer", "nosesneer sneer");
            AddSynonyms(result, "JawOpen", "jawopen mouthopen くちあけ 口開け");
            AddSynonyms(result, "Jaw", "jawleft jawright jawdirections");
            AddSynonyms(result, "MouthSmile", "mouthsmile smile わらい 笑い にっこり こうかくあげ 口角上げ");
            AddSynonyms(result, "MouthSad", "mouthfrown frown こうかくさげ 口角下げ へのじ への字 stretch");
            AddSynonyms(result, "LipPucker", "mouthpucker pucker");
            AddSynonyms(result, "LipFunnel", "mouthfunnel funnel");
            AddSynonyms(result, "MouthClosed", "mouthclose");
            AddSynonyms(result, "MouthRightLeft", "mouthleft mouthright");
            AddSynonyms(result, "MouthPress", "press");
            AddSynonyms(result, "MouthDimple", "dimple");
            AddSynonyms(result, "MouthUpperUp", "upperup");
            AddSynonyms(result, "MouthLowerDown", "lowerdown");
            AddSynonyms(result, "MouthRaiserUpper", "shrug");
            AddSynonyms(result, "LipSuckUpper", "roll");
            AddSynonyms(result, "TongueOut", "tongueout しただし 舌出し べー");
            // NOTE: 個別のキー名も登録し、同義語が少ないキーを名前で探せるようにする。
            foreach (NftKeyInfo key in NftKeyCatalog.Keys)
            {
                string name = NormalizeToken(key.Name);
                if (!result.ContainsKey(name))
                {
                    result.Add(name, key.SynonymGroup);
                }
                string groupName = NormalizeToken(key.SynonymGroup);
                if (!result.ContainsKey(groupName))
                {
                    result.Add(groupName, key.SynonymGroup);
                }
            }
            return result;
        }

        private static void AddSynonyms(Dictionary<string, string> target, string group, string words)
        {
            foreach (string word in words.Split(' '))
            {
                target[NormalizeToken(word)] = group;
            }
        }
    }
}
