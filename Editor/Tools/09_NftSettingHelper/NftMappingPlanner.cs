using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal sealed class NftMappingCandidate
    {
        internal NftBlendShapePoolEntry Shape;
        internal float Score;
        internal bool SharedSides;
        internal string SharedPartnerKey;
        internal bool NearZero;
        internal bool Reverse;
    }

    internal sealed class NftMappingRow
    {
        internal int Index;
        internal string Label;
        internal string CurrentName;
        internal string PendingName;
        internal float CurrentMultiplier = 1f;
        internal float PendingMultiplier = 1f;
        internal bool MultiplierEdited;
        internal bool Manual;
        internal bool Checked;
        internal bool SharedSides;
        internal string SharedPartnerKey;
        internal bool NearZero;
        internal bool Reverse;
        internal int MeshCount;
        internal bool NonStandardFrameWeight;
        internal float Score;
        internal float SuggestedMultiplier = 1f;
        internal bool HasMultiplierSuggestion;
        internal string Badge;
        internal string CurrentLabel;
        internal string PendingLabel;
        internal string StatusSummary;
        internal bool PickerExpanded;
        internal string MultiplierHint;
        internal string[] PickerNames;
        internal string[] AllPickerNames;
        internal string PickerSearch = string.Empty;
        internal string[] CandidateNames;
        internal int PickerIndex;
        internal int CandidateIndex;
        internal NftKeyCategory Category;
        internal readonly List<NftMappingCandidate> Candidates =
            new List<NftMappingCandidate>();

        internal void UpdateLabels()
        {
            CurrentLabel = string.Format("現在: {0}", string.IsNullOrEmpty(CurrentName) ?
                "（未設定）" : CurrentName);
            PendingLabel = string.Format("提案: {0}  ({1:0.00})",
                string.IsNullOrEmpty(PendingName) ? "（なし）" : PendingName, Score);
            if (!string.IsNullOrEmpty(CurrentName) && CurrentName == PendingName)
            {
                StatusSummary = string.Format("{0}（設定済み）", CurrentName);
            }
            else if (Manual && string.IsNullOrEmpty(PendingName))
            {
                StatusSummary = string.Format("{0} → （解除）", CurrentName);
            }
            else if (!string.IsNullOrEmpty(PendingName))
            {
                StatusSummary = string.Format("{0} → {1}{2}",
                    string.IsNullOrEmpty(CurrentName) ? "未設定" : CurrentName,
                    PendingName, Manual && Score == 0f ? "（手動選択）" :
                        string.Format("（一致度 {0:0}%）", Score * 100f));
            }
            else
            {
                StatusSummary = "未設定（候補なし）";
            }
            List<string> badges = new List<string>();
            if (SharedSides)
            {
                badges.Add("左右共通");
            }
            if (NearZero)
            {
                badges.Add("ほぼ動かない");
            }
            if (Reverse)
            {
                badges.Add("逆向きの可能性");
            }
            if (MeshCount > 1)
            {
                badges.Add(string.Format("{0} メッシュ", MeshCount));
            }
            if (NonStandardFrameWeight)
            {
                badges.Add("最大ウェイトが 100 以外");
            }
            Badge = string.Join("、", badges.ToArray());
            MultiplierHint = HasMultiplierSuggestion ?
                string.Format("おすすめ倍率: {0:0.##}", SuggestedMultiplier) : string.Empty;
        }
    }

    internal static class NftMappingPlanner
    {
        private sealed class Option
        {
            internal NftMappingRow Row;
            internal NftMappingCandidate Candidate;
        }

        internal static List<NftMappingRow> PlanKeys(NftAvatarTarget target,
            NftBlendShapeAnalyzer analyzer, int setIndex)
        {
            List<NftMappingRow> rows = new List<NftMappingRow>();
            SerializedProperty set = GetSet(target, setIndex);
            SerializedProperty names = set == null ? null :
                set.FindPropertyRelative(NftSdkFields.SetFaceTrackingNames);
            SerializedProperty multipliers = set == null ? null :
                set.FindPropertyRelative(NftSdkFields.SetFaceTrackingMultipliers);
            List<Option> options = new List<Option>();
            for (int k = 0; k < NftKeyCatalog.Keys.Length; k++)
            {
                NftKeyInfo key = NftKeyCatalog.Keys[k];
                NftMappingRow row = NewRow(k, key.Name, names, multipliers);
                row.Category = key.Category;
                rows.Add(row);
                foreach (NftBlendShapePoolEntry shape in analyzer.CandidatePool)
                {
                    NftMappingCandidate candidate = ScoreKey(shape, key);
                    if (candidate != null && candidate.Score >= 0.50f)
                    {
                        row.Candidates.Add(candidate);
                        options.Add(new Option { Row = row, Candidate = candidate });
                    }
                }
                row.Candidates.Sort(CompareCandidates);
            }
            options.Sort(CompareOptions);
            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            foreach (Option option in options)
            {
                NftMappingRow row = option.Row;
                NftMappingCandidate candidate = option.Candidate;
                if (!string.IsNullOrEmpty(row.PendingName) || used.Contains(candidate.Shape.Name))
                {
                    continue;
                }
                if (candidate.SharedSides && (HasBlockingDedicated(row, candidate, used) ||
                    PairHasBlockingDedicated(row, candidate, rows, used)))
                {
                    continue;
                }
                Assign(row, candidate);
                if (candidate.SharedSides)
                {
                    NftKeyInfo key = NftKeyCatalog.Keys[row.Index];
                    string partnerKeyName = !string.IsNullOrEmpty(candidate.SharedPartnerKey) ?
                        candidate.SharedPartnerKey : key.PairKey;
                    NftKeyInfo partner = NftKeyCatalog.Find(partnerKeyName);
                    if (partner != null && partner.Index < rows.Count &&
                        !HasBlockingDedicated(rows[partner.Index], candidate, used) &&
                        string.IsNullOrEmpty(rows[partner.Index].PendingName))
                    {
                        Assign(rows[partner.Index], candidate);
                        rows[partner.Index].SharedPartnerKey = key.Name;
                    }
                }
                used.Add(candidate.Shape.Name);
            }
            foreach (NftMappingRow row in rows)
            {
                SuggestMultiplier(row, rows, analyzer);
                row.UpdateLabels();
            }
            return rows;
        }

        internal static List<NftMappingRow> PlanVisemes(NftAvatarTarget target,
            NftBlendShapeAnalyzer analyzer, int setIndex, bool lipSync)
        {
            List<NftMappingRow> rows = new List<NftMappingRow>();
            SerializedProperty set = GetSet(target, setIndex);
            SerializedProperty names = lipSync ? target.SerializedObject.FindProperty(
                NftSdkFields.VisemeBlendShapes) : set == null ? null :
                set.FindPropertyRelative(NftSdkFields.SetVisemeNames);
            SerializedProperty multipliers = lipSync || set == null ? null :
                set.FindPropertyRelative(NftSdkFields.SetVisemeMultipliers);
            for (int i = 0; i < NftKeyCatalog.VisemeSlots.Length; i++)
            {
                string slot = NftKeyCatalog.VisemeSlots[i];
                NftMappingRow row = NewRow(i, slot, names, multipliers);
                if (lipSync)
                {
                    foreach (NftBlendShapeEntry entry in analyzer.VisemeEntries)
                    {
                        AddVisemeCandidate(row, entry.Name, slot, entry);
                    }
                }
                else
                {
                    foreach (NftBlendShapePoolEntry shape in analyzer.CandidatePool)
                    {
                        AddVisemeCandidate(row, shape.Name, slot, shape.PrimaryEntry);
                    }
                    foreach (NftBlendShapeEntry entry in analyzer.ZeroDeltaFaceEntries)
                    {
                        AddVisemeCandidate(row, entry.Name, slot, entry);
                    }
                }
                row.Candidates.Sort(CompareCandidates);
                if (row.Candidates.Count > 0)
                {
                    NftMappingCandidate best = row.Candidates[0];
                    row.PendingName = best.Shape.Name;
                    row.Score = best.Score;
                    row.NearZero = i != 0 && best.NearZero;
                    row.MeshCount = best.Shape.MeshCount;
                    row.Checked = best.Score >= 0.90f && !row.NearZero;
                }
                row.UpdateLabels();
                rows.Add(row);
            }
            return rows;
        }

        private static void AddVisemeCandidate(NftMappingRow row, string name,
            string slot, NftBlendShapeEntry entry)
        {
            if (NftBlendShapeAnalyzer.IsSeparatorName(name))
            {
                return;
            }
            float score = NftNameMatcher.ScoreViseme(name, slot);
            if (score < 0.50f || entry.MaxDelta <= 1e-6f && score < 0.90f)
            {
                return;
            }
            row.Candidates.Add(new NftMappingCandidate
            {
                Shape = new NftBlendShapePoolEntry
                {
                    Name = name,
                    PrimaryEntry = entry,
                    MeshCount = 1
                },
                Score = score,
                NearZero = entry.MaxDelta <= 1e-6f || entry.IsNearZero
            });
        }

        private static NftMappingCandidate ScoreKey(NftBlendShapePoolEntry shape,
            NftKeyInfo key)
        {
            NftBlendShapeEntry entry = shape.PrimaryEntry;
            if (entry == null || entry.IsExcluded || entry.MaxDelta <= 1e-6f)
            {
                return null;
            }
            NftGazeDirection gazeDirection = NftKeyCatalog.GetGazeDirection(key);
            if (gazeDirection != NftGazeDirection.None)
            {
                NftBilateralGazeMatch gazeMatch = NftNameMatcher.MatchBilateralGaze(shape.Name);
                if (gazeMatch.Direction != NftGazeDirection.None)
                {
                    if (gazeMatch.Direction != gazeDirection ||
                        entry.Side == NftAnalysisSide.Left || entry.Side == NftAnalysisSide.Right ||
                        gazeMatch.IsBareEye &&
                        (key.ExpectedDirection.sqrMagnitude <= 0f ||
                            Vector3.Dot(entry.MeanDirection,
                                key.ExpectedDirection.normalized) < 0.25f))
                    {
                        return null;
                    }
                    NftKeyInfo partner = NftKeyCatalog.GetGazePartner(key);
                    return CreateCandidate(shape, key, gazeMatch.BaseScore, true, partner.Name);
                }
            }
            NftNormalizedName normalized = NftNameMatcher.Normalize(shape.Name);
            bool standardAllowed = key.SideWordIsDirection ||
                (key.Side == NftKeySide.None || normalized.Side == NftKeySide.None ||
                    normalized.Side == key.Side) &&
                (key.Side != NftKeySide.Left || entry.Side != NftAnalysisSide.Right) &&
                (key.Side != NftKeySide.Right || entry.Side != NftAnalysisSide.Left);
            NftMappingCandidate standard = null;
            if (standardAllowed)
            {
                float nameScore = NftNameMatcher.ScoreKey(shape.Name, key);
                bool shared = key.Side != NftKeySide.None &&
                    normalized.Side == NftKeySide.None && entry.Side == NftAnalysisSide.Both;
                standard = CreateCandidate(shape, key, nameScore, shared,
                    shared ? key.PairKey : null);
            }

            return standard;
        }

        private static NftMappingCandidate CreateCandidate(NftBlendShapePoolEntry shape,
            NftKeyInfo key, float nameScore, bool shared, string sharedPartnerKey)
        {
            NftBlendShapeEntry entry = shape.PrimaryEntry;
            float score = nameScore;
            bool nearZero = entry.IsNearZero;
            bool reverse = key.ExpectedDirection.sqrMagnitude > 0f &&
                Vector3.Dot(entry.MeanDirection, key.ExpectedDirection.normalized) < -0.3f;
            if (shared)
            {
                score -= 0.05f;
            }
            if (nearZero)
            {
                score -= 0.30f;
            }
            if (entry.Region != NftAnalysisRegion.Unknown)
            {
                if (entry.Region == key.Region)
                {
                    score += 0.05f;
                }
                else if (nameScore < 0.90f)
                {
                    // NOTE: 名前が明確に一致するブレンドシェイプは、目ボーン基準の部位推定が外れても候補から落とさない。
                    score -= 0.20f;
                }
            }
            if (reverse)
            {
                score -= 0.10f;
            }
            return new NftMappingCandidate
            {
                Shape = shape,
                Score = Mathf.Clamp01(score),
                SharedSides = shared,
                SharedPartnerKey = sharedPartnerKey,
                NearZero = nearZero,
                Reverse = reverse
            };
        }

        private static bool HasBlockingDedicated(NftMappingRow row,
            NftMappingCandidate candidate, HashSet<string> used)
        {
            foreach (NftMappingCandidate dedicated in row.Candidates)
            {
                if (!dedicated.SharedSides && !used.Contains(dedicated.Shape.Name) &&
                    dedicated.Score >= candidate.Score - 0.05f)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool PairHasBlockingDedicated(NftMappingRow row,
            NftMappingCandidate candidate,
            List<NftMappingRow> rows, HashSet<string> used)
        {
            NftKeyInfo key = NftKeyCatalog.Keys[row.Index];
            string partnerKeyName = !string.IsNullOrEmpty(candidate.SharedPartnerKey) ?
                candidate.SharedPartnerKey : key.PairKey;
            NftKeyInfo pair = NftKeyCatalog.Find(partnerKeyName);
            return pair != null && pair.Index < rows.Count &&
                HasBlockingDedicated(rows[pair.Index], candidate, used);
        }

        private static void Assign(NftMappingRow row, NftMappingCandidate candidate)
        {
            row.PendingName = candidate.Shape.Name;
            row.Score = candidate.Score;
            row.SharedSides = candidate.SharedSides;
            row.SharedPartnerKey = candidate.SharedPartnerKey;
            row.NearZero = candidate.NearZero;
            row.Reverse = candidate.Reverse;
            row.MeshCount = candidate.Shape.MeshCount;
            row.NonStandardFrameWeight =
                !Mathf.Approximately(candidate.Shape.PrimaryEntry.LastFrameWeight, 100f);
            row.Checked = candidate.Score >= 0.90f &&
                !candidate.NearZero && !candidate.Reverse;
        }

        private static void SuggestMultiplier(NftMappingRow row,
            List<NftMappingRow> rows, NftBlendShapeAnalyzer analyzer)
        {
            if (string.IsNullOrEmpty(row.PendingName))
            {
                return;
            }
            float own = 0f;
            foreach (NftBlendShapePoolEntry shape in analyzer.CandidatePool)
            {
                if (shape.Name == row.PendingName)
                {
                    own = shape.PrimaryEntry.MaxDelta;
                    break;
                }
            }
            if (own <= 0f)
            {
                return;
            }
            List<float> deltas = new List<float>();
            foreach (NftMappingRow other in rows)
            {
                if (other == row || other.Category != row.Category ||
                    string.IsNullOrEmpty(other.CurrentName))
                {
                    continue;
                }
                foreach (NftBlendShapePoolEntry shape in analyzer.CandidatePool)
                {
                    if (shape.Name == other.CurrentName)
                    {
                        deltas.Add(shape.PrimaryEntry.MaxDelta);
                        break;
                    }
                }
            }
            if (deltas.Count == 0)
            {
                return;
            }
            deltas.Sort();
            float median = deltas[deltas.Count / 2];
            if (median <= 0f)
            {
                return;
            }
            float ratio = own / median;
            if (ratio < 0.5f || ratio > 2f)
            {
                row.SuggestedMultiplier = Mathf.Clamp(ratio < 0.5f ? 1.5f : 0.75f,
                    0f, 10f);
                row.HasMultiplierSuggestion = true;
            }
        }

        private static NftMappingRow NewRow(int index, string label,
            SerializedProperty names, SerializedProperty multipliers)
        {
            NftMappingRow row = new NftMappingRow();
            row.Index = index;
            row.Label = label;
            row.CurrentName = names != null && index < names.arraySize ?
                names.GetArrayElementAtIndex(index).stringValue : string.Empty;
            row.CurrentMultiplier = multipliers != null && index < multipliers.arraySize ?
                multipliers.GetArrayElementAtIndex(index).floatValue : 1f;
            row.PendingMultiplier = row.CurrentMultiplier;
            return row;
        }

        private static SerializedProperty GetSet(NftAvatarTarget target, int index)
        {
            target.SerializedObject.Update();
            SerializedProperty sets = target.BlendshapesSetList;
            return sets != null && index >= 0 && index < sets.arraySize ?
                sets.GetArrayElementAtIndex(index) : null;
        }

        private static int CompareCandidates(NftMappingCandidate a,
            NftMappingCandidate b)
        {
            int score = b.Score.CompareTo(a.Score);
            return score != 0 ? score :
                a.Shape.PrimaryEntry.ShapeIndex.CompareTo(b.Shape.PrimaryEntry.ShapeIndex);
        }

        private static int CompareOptions(Option a, Option b)
        {
            int score = b.Candidate.Score.CompareTo(a.Candidate.Score);
            if (score != 0)
            {
                return score;
            }
            int key = a.Row.Index.CompareTo(b.Row.Index);
            return key != 0 ? key : CompareCandidates(a.Candidate, b.Candidate);
        }
    }
}
