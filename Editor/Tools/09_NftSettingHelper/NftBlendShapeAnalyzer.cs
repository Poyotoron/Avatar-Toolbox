using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal enum NftAnalysisSide { None, Left, Right, Both, Mixed }
    internal enum NftAnalysisRegion { Unknown, Brow, Eye, CheekNose, MouthJaw, Other }

    internal sealed class NftBlendShapeEntry
    {
        internal SkinnedMeshRenderer Renderer;
        internal int ShapeIndex;
        internal string Name;
        internal float MaxDelta;
        internal Vector3 Centroid;
        internal Bounds BBox;
        internal Vector3 MeanDirection;
        internal NftAnalysisSide Side;
        internal NftAnalysisRegion Region;
        internal bool MultiFrame;
        internal float LastFrameWeight;
        internal bool IsExcluded;
        internal bool IsNearZero;
    }

    internal sealed class NftBlendShapePoolEntry
    {
        internal string Name;
        internal NftBlendShapeEntry PrimaryEntry;
        internal int MeshCount;
    }

    internal sealed class NftBlendShapeAnalyzer
    {
        private sealed class CachedMesh
        {
            internal readonly SkinnedMeshRenderer Renderer;
            internal readonly NftBlendShapeEntry[] Entries;
            internal readonly Matrix4x4 RendererMatrix;
            internal readonly Matrix4x4 RootMatrix;

            internal CachedMesh(SkinnedMeshRenderer renderer, Transform root,
                NftBlendShapeEntry[] entries)
            {
                Renderer = renderer;
                Entries = entries;
                RendererMatrix = renderer.transform.localToWorldMatrix;
                RootMatrix = root.worldToLocalMatrix;
            }
        }

        private static readonly char[] SeparatorChars = { '-', '=', '－', '＝', '─', '━', '―' };
        private readonly Dictionary<(int, int, int), CachedMesh> _cache =
            new Dictionary<(int, int, int), CachedMesh>();
        private readonly List<NftBlendShapePoolEntry> _candidatePool =
            new List<NftBlendShapePoolEntry>();
        private readonly List<NftBlendShapeEntry> _visemeEntries =
            new List<NftBlendShapeEntry>();
        private readonly List<NftBlendShapeEntry> _zeroDeltaFaceEntries =
            new List<NftBlendShapeEntry>();
        private readonly HashSet<string> _zeroDeltaShapeNames =
            new HashSet<string>(StringComparer.Ordinal);
        private Func<string, string, float, bool> _displayProgress =
            EditorUtility.DisplayCancelableProgressBar;
        private GameObject _lastRoot;

        internal IReadOnlyList<NftBlendShapePoolEntry> CandidatePool
        {
            get { return _candidatePool; }
        }

        internal IReadOnlyList<NftBlendShapeEntry> VisemeEntries
        {
            get { return _visemeEntries; }
        }

        internal IReadOnlyList<NftBlendShapeEntry> ZeroDeltaFaceEntries
        {
            get { return _zeroDeltaFaceEntries; }
        }

        internal HashSet<string> ZeroDeltaShapeNames
        {
            get { return _zeroDeltaShapeNames; }
        }

        internal bool Analyze(NftAvatarTarget target)
        {
            _candidatePool.Clear();
            _visemeEntries.Clear();
            _zeroDeltaFaceEntries.Clear();
            _zeroDeltaShapeNames.Clear();
            if (target == null)
            {
                return true;
            }
            if (_lastRoot != target.RootGameObject)
            {
                // NOTE: 同じメッシュでもアバターの配置が違うと変位の基準座標が変わる。
                _cache.Clear();
                _lastRoot = target.RootGameObject;
            }
            target.SerializedObject.Update();
            List<SkinnedMeshRenderer> renderers = new List<SkinnedMeshRenderer>();
            HashSet<SkinnedMeshRenderer> seen = new HashSet<SkinnedMeshRenderer>();
            if (target.FaceTrackingMeshes != null)
            {
                for (int i = 0; i < target.FaceTrackingMeshes.arraySize; i++)
                {
                    SkinnedMeshRenderer renderer = target.FaceTrackingMeshes.GetArrayElementAtIndex(i)
                        .objectReferenceValue as SkinnedMeshRenderer;
                    if (renderer != null && renderer.sharedMesh != null && seen.Add(renderer))
                    {
                        renderers.Add(renderer);
                    }
                }
            }
            SerializedProperty visemeProperty = target.SerializedObject.FindProperty(NftSdkFields.VisemeSkinnedMesh);
            SkinnedMeshRenderer viseme = visemeProperty == null ? null :
                visemeProperty.objectReferenceValue as SkinnedMeshRenderer;
            if (viseme != null && viseme.sharedMesh != null && seen.Add(viseme))
            {
                renderers.Add(viseme);
            }
            Dictionary<string, NftBlendShapePoolEntry> pool =
                new Dictionary<string, NftBlendShapePoolEntry>(StringComparer.Ordinal);
            try
            {
                for (int i = 0; i < renderers.Count; i++)
                {
                    SkinnedMeshRenderer renderer = renderers[i];
                    float progress = renderers.Count == 0 ? 1f : (float)i / renderers.Count;
                    if (_displayProgress(
                        "ブレンドシェイプを解析中", "顔メッシュのブレンドシェイプの動きを調べています...", progress))
                    {
                        _candidatePool.Clear();
                        _visemeEntries.Clear();
                        _zeroDeltaFaceEntries.Clear();
                        _zeroDeltaShapeNames.Clear();
                        return false;
                    }
                    NftBlendShapeEntry[] entries = AnalyzeMesh(target, renderer);
                    if (entries == null)
                    {
                        _candidatePool.Clear();
                        _visemeEntries.Clear();
                        _zeroDeltaFaceEntries.Clear();
                        _zeroDeltaShapeNames.Clear();
                        return false;
                    }
                    foreach (NftBlendShapeEntry entry in entries)
                    {
                        if (IsSeparatorName(entry.Name))
                        {
                            continue;
                        }
                        if (renderer == viseme)
                        {
                            _visemeEntries.Add(entry);
                        }
                        if (entry.IsExcluded)
                        {
                            if (IsInFaceMeshes(target, renderer) && entry.MaxDelta <= 1e-6f)
                            {
                                _zeroDeltaShapeNames.Add(entry.Name);
                                _zeroDeltaFaceEntries.Add(entry);
                            }
                            continue;
                        }
                        if (!IsInFaceMeshes(target, renderer))
                        {
                            continue;
                        }
                        NftBlendShapePoolEntry pooled;
                        if (!pool.TryGetValue(entry.Name, out pooled))
                        {
                            pooled = new NftBlendShapePoolEntry();
                            pooled.Name = entry.Name;
                            pooled.PrimaryEntry = entry;
                            pool.Add(entry.Name, pooled);
                        }
                        pooled.MeshCount++;
                        if (entry.MaxDelta > pooled.PrimaryEntry.MaxDelta)
                        {
                            pooled.PrimaryEntry = entry;
                        }
                    }
                }
                _candidatePool.AddRange(pool.Values);
                _candidatePool.Sort(ComparePoolEntries);
                return true;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static bool IsInFaceMeshes(NftAvatarTarget target, SkinnedMeshRenderer renderer)
        {
            SerializedProperty meshes = target.FaceTrackingMeshes;
            if (meshes == null)
            {
                return false;
            }
            for (int i = 0; i < meshes.arraySize; i++)
            {
                if (meshes.GetArrayElementAtIndex(i).objectReferenceValue == renderer)
                {
                    return true;
                }
            }
            return false;
        }

        private static int ComparePoolEntries(NftBlendShapePoolEntry left,
            NftBlendShapePoolEntry right)
        {
            return string.CompareOrdinal(left.Name, right.Name);
        }

        private NftBlendShapeEntry[] AnalyzeMesh(NftAvatarTarget target, SkinnedMeshRenderer renderer)
        {
            Mesh mesh = renderer.sharedMesh;
            (int, int, int) key = (mesh.GetInstanceID(), mesh.blendShapeCount, mesh.vertexCount);
            CachedMesh cached;
            if (_cache.TryGetValue(key, out cached) && cached.Renderer == renderer &&
                cached.RendererMatrix == renderer.transform.localToWorldMatrix &&
                cached.RootMatrix == target.RootGameObject.transform.worldToLocalMatrix)
            {
                return cached.Entries;
            }
            Vector3[] vertices = mesh.vertices;
            Vector3[] deltas = new Vector3[mesh.vertexCount];
            Vector3[] normals = new Vector3[mesh.vertexCount];
            Vector3[] tangents = new Vector3[mesh.vertexCount];
            NftBlendShapeEntry[] entries = new NftBlendShapeEntry[mesh.blendShapeCount];
            Transform root = target.RootGameObject.transform;
            Vector3 eyeMidpoint = Vector3.zero;
            float eyeDistance = 0f;
            if (target.LeftEye != null && target.RightEye != null)
            {
                Vector3 left = root.InverseTransformPoint(target.LeftEye.position);
                Vector3 right = root.InverseTransformPoint(target.RightEye.position);
                eyeMidpoint = (left + right) * 0.5f;
                eyeDistance = Vector3.Distance(left, right);
            }
            float centerX = eyeDistance > 0f ? eyeMidpoint.x :
                root.InverseTransformPoint(renderer.bounds.center).x;
            for (int shape = 0; shape < mesh.blendShapeCount; shape++)
            {
                if (_displayProgress(
                    "ブレンドシェイプを解析中", "顔メッシュのブレンドシェイプの動きを調べています...",
                    mesh.blendShapeCount == 0 ? 1f : (float)shape / mesh.blendShapeCount))
                {
                    return null;
                }
                int frameCount = mesh.GetBlendShapeFrameCount(shape);
                NftBlendShapeEntry entry = new NftBlendShapeEntry();
                entry.Renderer = renderer;
                entry.ShapeIndex = shape;
                entry.Name = mesh.GetBlendShapeName(shape);
                entry.MultiFrame = frameCount > 1;
                if (frameCount == 0)
                {
                    entry.IsExcluded = true;
                    entries[shape] = entry;
                    continue;
                }
                entry.LastFrameWeight = mesh.GetBlendShapeFrameWeight(shape, frameCount - 1);
                mesh.GetBlendShapeFrameVertices(shape, frameCount - 1, deltas, normals, tangents);
                float localMax = 0f;
                for (int vertex = 0; vertex < deltas.Length; vertex++)
                {
                    localMax = Mathf.Max(localMax, deltas[vertex].magnitude);
                }
                entry.IsExcluded = localMax <= 1e-6f || IsSeparatorName(entry.Name);
                float threshold = Mathf.Max(0.1f * localMax, 5e-5f);
                float total = 0f;
                float leftWeight = 0f;
                float rightWeight = 0f;
                float signedWeight = 0f;
                Vector3 weightedCenter = Vector3.zero;
                Vector3 directionSum = Vector3.zero;
                bool boundsSet = false;
                for (int vertex = 0; vertex < deltas.Length; vertex++)
                {
                    if (deltas[vertex].magnitude < threshold)
                    {
                        continue;
                    }
                    Vector3 point = root.InverseTransformPoint(renderer.transform.TransformPoint(vertices[vertex]));
                    Vector3 delta = root.InverseTransformVector(renderer.transform.TransformVector(deltas[vertex]));
                    float weight = delta.magnitude;
                    entry.MaxDelta = Mathf.Max(entry.MaxDelta, weight);
                    total += weight;
                    weightedCenter += point * weight;
                    directionSum += delta;
                    if (!boundsSet)
                    {
                        entry.BBox = new Bounds(point, Vector3.zero);
                        boundsSet = true;
                    }
                    else
                    {
                        entry.BBox.Encapsulate(point);
                    }
                    float sign = Mathf.Sign(point.x - centerX);
                    signedWeight += weight * sign;
                    if (sign < 0f)
                    {
                        leftWeight += weight;
                    }
                    else if (sign > 0f)
                    {
                        rightWeight += weight;
                    }
                }
                entry.IsNearZero = entry.MaxDelta < 2e-4f;
                if (total > 0f)
                {
                    entry.Centroid = weightedCenter / total;
                    entry.MeanDirection = directionSum.normalized;
                    float sideScore = signedWeight / total;
                    if (sideScore <= -0.6f)
                    {
                        entry.Side = NftAnalysisSide.Left;
                    }
                    else if (sideScore >= 0.6f)
                    {
                        entry.Side = NftAnalysisSide.Right;
                    }
                    else if (Mathf.Abs(sideScore) <= 0.2f &&
                        leftWeight >= 0.25f * total && rightWeight >= 0.25f * total)
                    {
                        entry.Side = NftAnalysisSide.Both;
                    }
                    else
                    {
                        entry.Side = NftAnalysisSide.Mixed;
                    }
                    entry.Region = ResolveRegion(entry.Centroid, eyeMidpoint, eyeDistance);
                }
                entries[shape] = entry;
            }
            _cache[key] = new CachedMesh(renderer, root, entries);
            return entries;
        }

        private static NftAnalysisRegion ResolveRegion(Vector3 centroid, Vector3 eyeMidpoint, float distance)
        {
            if (distance <= 0f)
            {
                return NftAnalysisRegion.Unknown;
            }
            float dy = (centroid.y - eyeMidpoint.y) / distance;
            if (dy > 0.3f && dy <= 1.5f)
            {
                return NftAnalysisRegion.Brow;
            }
            if (dy >= -0.4f && dy <= 0.3f)
            {
                return NftAnalysisRegion.Eye;
            }
            if (dy >= -1.2f && dy < -0.4f)
            {
                return NftAnalysisRegion.CheekNose;
            }
            if (dy >= -2.6f && dy < -1.2f)
            {
                return NftAnalysisRegion.MouthJaw;
            }
            return NftAnalysisRegion.Other;
        }

        internal static bool IsSeparatorName(string name)
        {
            string trimmed = name.Trim();
            return trimmed.Length >= 2 &&
                (IsSeparatorChar(trimmed[0]) && IsSeparatorChar(trimmed[1]) ||
                IsSeparatorChar(trimmed[trimmed.Length - 2]) &&
                IsSeparatorChar(trimmed[trimmed.Length - 1]));
        }

        private static bool IsSeparatorChar(char value)
        {
            return Array.IndexOf(SeparatorChars, value) >= 0;
        }

        internal static bool IsEmpty(Mesh mesh, int index, Vector3[] vertices,
            Vector3[] normals, Vector3[] tangents)
        {
            for (int frame = 0; frame < mesh.GetBlendShapeFrameCount(index); frame++)
            {
                mesh.GetBlendShapeFrameVertices(index, frame, vertices, normals, tangents);
                foreach (Vector3 vertex in vertices)
                {
                    if (vertex.sqrMagnitude > 1e-12f)
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }
}
