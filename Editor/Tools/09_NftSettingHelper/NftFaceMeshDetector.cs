using System;
using System.Collections.Generic;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal static class NftFaceMeshDetector
    {
        private sealed class Candidate
        {
            internal SkinnedMeshRenderer Renderer;
            internal int Score;
            internal int MatchCount;
            internal int Depth;
            internal string Path;
            internal bool IsDetail;
        }

        internal static List<SkinnedMeshRenderer> Detect(NftAvatarTarget target)
        {
            List<SkinnedMeshRenderer> result = new List<SkinnedMeshRenderer>();
            if (target == null)
            {
                return result;
            }
            target.SerializedObject.Update();
            SkinnedMeshRenderer viseme = GetRenderer(target, NftSdkFields.VisemeSkinnedMesh);
            SkinnedMeshRenderer eyelids = GetRenderer(target, NftSdkFields.EyeLookEyelidsSkinnedMesh);
            List<Candidate> candidates = new List<Candidate>();
            foreach (SkinnedMeshRenderer renderer in
                target.RootGameObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMesh == null || renderer.sharedMesh.blendShapeCount == 0)
                {
                    continue;
                }
                candidates.Add(Score(target, renderer, viseme, eyelids));
            }
            candidates.Sort(Compare);
            if (candidates.Count == 0)
            {
                return result;
            }
            result.Add(candidates[0].Renderer);
            for (int i = 1; i < candidates.Count && result.Count < 16; i++)
            {
                Candidate candidate = candidates[i];
                if ((candidate.Score >= 40 && candidate.MatchCount >= 3) ||
                    (candidate.IsDetail && candidate.MatchCount >= 1))
                {
                    result.Add(candidate.Renderer);
                }
            }
            return result;
        }

        private static SkinnedMeshRenderer GetRenderer(NftAvatarTarget target, string path)
        {
            UnityEditor.SerializedProperty property = target.SerializedObject.FindProperty(path);
            return property == null ? null : property.objectReferenceValue as SkinnedMeshRenderer;
        }

        private static Candidate Score(NftAvatarTarget target, SkinnedMeshRenderer renderer,
            SkinnedMeshRenderer viseme, SkinnedMeshRenderer eyelids)
        {
            Candidate candidate = new Candidate();
            candidate.Renderer = renderer;
            candidate.Path = GetPath(target.RootGameObject.transform, renderer.transform);
            candidate.Depth = candidate.Path.Split('/').Length;
            string name = renderer.name;
            string lower = name.ToLowerInvariant();
            if (IsInFaceMeshes(target, renderer))
            {
                candidate.Score += 100;
            }
            if (renderer == viseme)
            {
                candidate.Score += 100;
            }
            if (renderer == eyelids)
            {
                candidate.Score += 80;
            }
            if (string.Equals(name, "Body", StringComparison.OrdinalIgnoreCase))
            {
                candidate.Score += 50;
            }
            if (ContainsAny(lower, "face", "head", "顔", "頭"))
            {
                candidate.Score += 40;
            }
            if (lower.Contains("body"))
            {
                candidate.Score += 30;
            }
            if (ContainsAny(lower, "hair", "髪", "cloth", "wear", "shoe", "靴", "acc"))
            {
                candidate.Score -= 30;
            }
            candidate.IsDetail = ContainsAny(lower,
                "eyelash", "まつ毛", "teeth", "歯", "tongue", "舌", "brow", "眉");
            Mesh mesh = renderer.sharedMesh;
            if (mesh.blendShapeCount >= 100)
            {
                candidate.Score += 20;
            }
            else if (mesh.blendShapeCount >= 30)
            {
                candidate.Score += 10;
            }
            int visemeCount = 0;
            int japaneseVowels = 0;
            bool blink = false;
            int nameMatches = 0;
            Vector3[] deltas = null;
            Vector3[] normals = null;
            Vector3[] tangents = null;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string shapeName = mesh.GetBlendShapeName(i);
                if (shapeName.StartsWith("vrc.v_", StringComparison.OrdinalIgnoreCase))
                {
                    visemeCount++;
                }
                if (shapeName == "あ" || shapeName == "い" || shapeName == "う" ||
                    shapeName == "え" || shapeName == "お")
                {
                    japaneseVowels++;
                }
                if (NftBlendShapeAnalyzer.IsSeparatorName(shapeName))
                {
                    continue;
                }
                bool matched = false;
                bool matchedBlink = false;
                foreach (NftKeyInfo key in NftKeyCatalog.Keys)
                {
                    if (NftNameMatcher.ScoreKey(shapeName, key) >= 0.9f)
                    {
                        matched = true;
                        if (key.SynonymGroup == "EyeClosed")
                        {
                            matchedBlink = true;
                        }
                    }
                }
                if (!matched)
                {
                    foreach (string slot in NftKeyCatalog.VisemeSlots)
                    {
                        if (NftNameMatcher.ScoreViseme(shapeName, slot) >= 0.9f)
                        {
                            matched = true;
                            break;
                        }
                    }
                }
                if (!matched)
                {
                    continue;
                }
                if (deltas == null)
                {
                    deltas = new Vector3[mesh.vertexCount];
                    normals = new Vector3[mesh.vertexCount];
                    tangents = new Vector3[mesh.vertexCount];
                }
                // NOTE: 候補の全ブレンドシェイプを読むと検出が遅くなるため、名前が一致した項目だけ変位を調べる。
                if (!NftBlendShapeAnalyzer.IsEmpty(mesh, i, deltas, normals, tangents))
                {
                    candidate.MatchCount++;
                    nameMatches++;
                    blink |= matchedBlink;
                }
            }
            if (visemeCount >= 5 || japaneseVowels >= 3)
            {
                candidate.Score += 40;
            }
            if (blink)
            {
                candidate.Score += 20;
            }
            if (nameMatches >= 10)
            {
                candidate.Score += 30;
            }
            return candidate;
        }

        private static bool IsInFaceMeshes(NftAvatarTarget target, SkinnedMeshRenderer renderer)
        {
            if (target.FaceTrackingMeshes == null)
            {
                return false;
            }
            for (int i = 0; i < target.FaceTrackingMeshes.arraySize; i++)
            {
                if (target.FaceTrackingMeshes.GetArrayElementAtIndex(i).objectReferenceValue == renderer)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ContainsAny(string text, params string[] terms)
        {
            foreach (string term in terms)
            {
                if (text.Contains(term))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetPath(Transform root, Transform child)
        {
            List<string> names = new List<string>();
            Transform current = child;
            while (current != null && current != root)
            {
                names.Add(current.name);
                current = current.parent;
            }
            names.Reverse();
            return string.Join("/", names);
        }

        private static int Compare(Candidate left, Candidate right)
        {
            int byScore = right.Score.CompareTo(left.Score);
            if (byScore != 0)
            {
                return byScore;
            }
            int byDepth = left.Depth.CompareTo(right.Depth);
            return byDepth != 0 ? byDepth : string.CompareOrdinal(left.Path, right.Path);
        }
    }
}
