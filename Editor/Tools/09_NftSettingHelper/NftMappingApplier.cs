using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Poyo.AvatarToolbox.NftSettingHelper.Editor
{
    internal static class NftMappingApplier
    {
        internal static bool AddDefaultSet(SerializedProperty sets)
        {
            if (sets == null || sets.arraySize >= 128)
            {
                return false;
            }
            sets.InsertArrayElementAtIndex(sets.arraySize);
            SerializedProperty set = sets.GetArrayElementAtIndex(sets.arraySize - 1);
            set.FindPropertyRelative(NftSdkFields.SetName).stringValue = "PAT NFT";
            set.FindPropertyRelative(NftSdkFields.SetWeight).floatValue = 1f;
            Resize(set.FindPropertyRelative(NftSdkFields.SetFaceTrackingNames),
                NftKeyCatalog.Keys.Length, true);
            Resize(set.FindPropertyRelative(NftSdkFields.SetFaceTrackingMultipliers),
                NftKeyCatalog.Keys.Length, true);
            Resize(set.FindPropertyRelative(NftSdkFields.SetVisemeNames),
                NftKeyCatalog.VisemeSlots.Length, true);
            Resize(set.FindPropertyRelative(NftSdkFields.SetVisemeMultipliers),
                NftKeyCatalog.VisemeSlots.Length, true);
            return true;
        }

        internal static int ApplyCheckedEmptyRows(SerializedProperty sets, int setIndex,
            List<NftMappingRow> rows, bool viseme)
        {
            if (sets == null || setIndex < 0 || setIndex >= sets.arraySize)
            {
                return 0;
            }
            SerializedProperty set = sets.GetArrayElementAtIndex(setIndex);
            SerializedProperty names = set.FindPropertyRelative(viseme ?
                NftSdkFields.SetVisemeNames : NftSdkFields.SetFaceTrackingNames);
            SerializedProperty multipliers = set.FindPropertyRelative(viseme ?
                NftSdkFields.SetVisemeMultipliers : NftSdkFields.SetFaceTrackingMultipliers);
            int capacity = viseme ? NftKeyCatalog.VisemeSlots.Length : NftKeyCatalog.Keys.Length;
            if (names == null || multipliers == null)
            {
                return 0;
            }
            Resize(names, capacity, false);
            Resize(multipliers, capacity, false);
            int applied = 0;
            foreach (NftMappingRow row in rows)
            {
                if (!row.Checked || row.Index < 0 || row.Index >= capacity ||
                    string.IsNullOrEmpty(row.PendingName))
                {
                    continue;
                }
                SerializedProperty name = names.GetArrayElementAtIndex(row.Index);
                if (!string.IsNullOrEmpty(name.stringValue))
                {
                    continue;
                }
                name.stringValue = row.PendingName;
                multipliers.GetArrayElementAtIndex(row.Index).floatValue = 1f;
                applied++;
            }
            return applied;
        }

        internal static int CopyLipSyncToEmpty(SerializedObject serialized,
            SerializedProperty sets, int setIndex)
        {
            if (sets == null || setIndex < 0 || setIndex >= sets.arraySize)
            {
                return 0;
            }
            SerializedProperty source = serialized.FindProperty(NftSdkFields.VisemeBlendShapes);
            SerializedProperty set = sets.GetArrayElementAtIndex(setIndex);
            SerializedProperty names = set.FindPropertyRelative(NftSdkFields.SetVisemeNames);
            SerializedProperty multipliers = set.FindPropertyRelative(NftSdkFields.SetVisemeMultipliers);
            if (source == null || names == null || multipliers == null)
            {
                return 0;
            }
            Resize(names, NftKeyCatalog.VisemeSlots.Length, false);
            Resize(multipliers, NftKeyCatalog.VisemeSlots.Length, false);
            int copied = 0;
            for (int i = 0; i < NftKeyCatalog.VisemeSlots.Length && i < source.arraySize; i++)
            {
                SerializedProperty name = names.GetArrayElementAtIndex(i);
                string value = source.GetArrayElementAtIndex(i).stringValue;
                if (string.IsNullOrEmpty(name.stringValue) && !string.IsNullOrEmpty(value))
                {
                    name.stringValue = value;
                    multipliers.GetArrayElementAtIndex(i).floatValue = 1f;
                    copied++;
                }
            }
            return copied;
        }
        internal static bool AddSet(NftAvatarTarget target)
        {
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            SerializedProperty sets = target.BlendshapesSetList;
            if (sets == null || sets.arraySize >= 128)
            {
                return false;
            }
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < sets.arraySize; i++)
            {
                names.Add(sets.GetArrayElementAtIndex(i)
                    .FindPropertyRelative(NftSdkFields.SetName).stringValue);
            }
            string proposed = "PAT NFT";
            int suffix = 2;
            while (names.Contains(proposed))
            {
                proposed = string.Format("PAT NFT {0}", suffix++);
            }
            Begin(target, "Add NFT Blendshapes Set", out int group);
            sets.InsertArrayElementAtIndex(sets.arraySize);
            SerializedProperty set = sets.GetArrayElementAtIndex(sets.arraySize - 1);
            set.FindPropertyRelative(NftSdkFields.SetName).stringValue = proposed;
            set.FindPropertyRelative(NftSdkFields.SetWeight).floatValue = 1f;
            Resize(set.FindPropertyRelative(NftSdkFields.SetFaceTrackingNames),
                NftKeyCatalog.Keys.Length, true);
            Resize(set.FindPropertyRelative(NftSdkFields.SetFaceTrackingMultipliers),
                NftKeyCatalog.Keys.Length, true);
            Resize(set.FindPropertyRelative(NftSdkFields.SetVisemeNames),
                NftKeyCatalog.VisemeSlots.Length, true);
            Resize(set.FindPropertyRelative(NftSdkFields.SetVisemeMultipliers),
                NftKeyCatalog.VisemeSlots.Length, true);
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            return true;
        }

        internal static bool ApplyKeys(NftAvatarTarget target, int setIndex,
            List<NftMappingRow> rows, bool overwrite)
        {
            return ApplySetRows(target, setIndex, rows, overwrite, false,
                "Apply NFT Tracking Keys");
        }

        internal static bool ApplyVisemes(NftAvatarTarget target, int setIndex,
            List<NftMappingRow> rows, bool overwrite, bool lipSync)
        {
            if (lipSync)
            {
                return ApplyLipSyncRows(target, rows, overwrite);
            }
            return ApplySetRows(target, setIndex, rows, overwrite, true,
                "Apply NFT Visemes");
        }

        internal static bool CopyFromLipSync(NftAvatarTarget target, int setIndex)
        {
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            SerializedProperty sets = target.BlendshapesSetList;
            SerializedProperty source = serialized.FindProperty(NftSdkFields.VisemeBlendShapes);
            if (sets == null || source == null || setIndex < 0 ||
                setIndex >= sets.arraySize)
            {
                return false;
            }
            Begin(target, "Copy Visemes From LipSync", out int group);
            SerializedProperty set = sets.GetArrayElementAtIndex(setIndex);
            SerializedProperty names = set.FindPropertyRelative(NftSdkFields.SetVisemeNames);
            SerializedProperty multipliers = set.FindPropertyRelative(NftSdkFields.SetVisemeMultipliers);
            Resize(names, NftKeyCatalog.VisemeSlots.Length, false);
            Resize(multipliers, NftKeyCatalog.VisemeSlots.Length, false);
            for (int i = 0; i < NftKeyCatalog.VisemeSlots.Length && i < source.arraySize; i++)
            {
                SerializedProperty destination = names.GetArrayElementAtIndex(i);
                string value = source.GetArrayElementAtIndex(i).stringValue;
                if (string.IsNullOrEmpty(destination.stringValue) &&
                    !string.IsNullOrEmpty(value))
                {
                    destination.stringValue = value;
                    multipliers.GetArrayElementAtIndex(i).floatValue = 1f;
                }
            }
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            return true;
        }

        internal static bool ApplyMultiplierSuggestion(NftAvatarTarget target,
            int setIndex, NftMappingRow row)
        {
            if (!row.HasMultiplierSuggestion || string.IsNullOrEmpty(row.CurrentName) ||
                row.CurrentName != row.PendingName || row.Index < 0 ||
                row.Index >= NftKeyCatalog.Keys.Length)
            {
                return false;
            }
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            SerializedProperty sets = target.BlendshapesSetList;
            if (sets == null || setIndex < 0 || setIndex >= sets.arraySize)
            {
                return false;
            }
            SerializedProperty set = sets.GetArrayElementAtIndex(setIndex);
            SerializedProperty names = set.FindPropertyRelative(NftSdkFields.SetFaceTrackingNames);
            SerializedProperty multipliers = set.FindPropertyRelative(
                NftSdkFields.SetFaceTrackingMultipliers);
            if (names == null || row.Index >= names.arraySize ||
                names.GetArrayElementAtIndex(row.Index).stringValue != row.PendingName ||
                multipliers == null)
            {
                return false;
            }
            float suggested = Mathf.Clamp(row.SuggestedMultiplier, 0f, 10f);
            if (row.Index < multipliers.arraySize &&
                Mathf.Approximately(multipliers.GetArrayElementAtIndex(row.Index).floatValue,
                    suggested))
            {
                return false;
            }
            Begin(target, "Apply NFT Multiplier Suggestion", out int group);
            Resize(multipliers, NftKeyCatalog.Keys.Length, false);
            multipliers.GetArrayElementAtIndex(row.Index).floatValue = suggested;
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            row.PendingMultiplier = row.SuggestedMultiplier;
            row.CurrentMultiplier = row.SuggestedMultiplier;
            row.MultiplierEdited = false;
            return true;
        }

        private static bool ApplySetRows(NftAvatarTarget target, int setIndex,
            List<NftMappingRow> rows, bool overwrite, bool viseme, string undoName)
        {
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            SerializedProperty sets = target.BlendshapesSetList;
            if (sets == null || setIndex < 0 || setIndex >= sets.arraySize)
            {
                return false;
            }
            SerializedProperty set = sets.GetArrayElementAtIndex(setIndex);
            SerializedProperty names = set.FindPropertyRelative(viseme ?
                NftSdkFields.SetVisemeNames : NftSdkFields.SetFaceTrackingNames);
            SerializedProperty multipliers = set.FindPropertyRelative(viseme ?
                NftSdkFields.SetVisemeMultipliers : NftSdkFields.SetFaceTrackingMultipliers);
            int count = viseme ? NftKeyCatalog.VisemeSlots.Length : NftKeyCatalog.Keys.Length;
            if (names == null || multipliers == null)
            {
                return false;
            }
            bool changed = names.arraySize < count || multipliers.arraySize < count;
            foreach (NftMappingRow row in rows)
            {
                if (!row.Checked || row.Index < 0 || row.Index >= count)
                {
                    continue;
                }
                string currentName = row.Index < names.arraySize ?
                    names.GetArrayElementAtIndex(row.Index).stringValue : string.Empty;
                bool writeName = (row.Manual || overwrite || string.IsNullOrEmpty(currentName)) &&
                    (row.Manual || !string.IsNullOrEmpty(row.PendingName));
                string pendingName = row.PendingName ?? string.Empty;
                if (writeName && currentName != pendingName)
                {
                    changed = true;
                }
                if (row.MultiplierEdited)
                {
                    float currentMultiplier = row.Index < multipliers.arraySize ?
                        multipliers.GetArrayElementAtIndex(row.Index).floatValue : 1f;
                    changed |= !Mathf.Approximately(currentMultiplier,
                        Mathf.Clamp(row.PendingMultiplier, 0f, 10f));
                }
                else if (writeName && string.IsNullOrEmpty(currentName) &&
                    !string.IsNullOrEmpty(pendingName))
                {
                    float currentMultiplier = row.Index < multipliers.arraySize ?
                        multipliers.GetArrayElementAtIndex(row.Index).floatValue : 1f;
                    changed |= !Mathf.Approximately(currentMultiplier, 1f);
                }
            }
            if (!changed)
            {
                return false;
            }
            Begin(target, undoName, out int group);
            // NOTE: 古いセットの短い配列でも既存要素を残し、SDK が読む全スロットを確保する。
            Resize(names, count, false);
            Resize(multipliers, count, false);
            foreach (NftMappingRow row in rows)
            {
                if (!row.Checked || row.Index < 0 || row.Index >= count)
                {
                    continue;
                }
                SerializedProperty name = names.GetArrayElementAtIndex(row.Index);
                bool existing = !string.IsNullOrEmpty(name.stringValue);
                bool writeName = (row.Manual || overwrite || !existing) &&
                    (row.Manual || !string.IsNullOrEmpty(row.PendingName));
                if (writeName)
                {
                    name.stringValue = row.PendingName ?? string.Empty;
                }
                if (row.MultiplierEdited)
                {
                    multipliers.GetArrayElementAtIndex(row.Index).floatValue =
                        Mathf.Clamp(row.PendingMultiplier, 0f, 10f);
                }
                else if (writeName && !existing && !string.IsNullOrEmpty(row.PendingName))
                {
                    multipliers.GetArrayElementAtIndex(row.Index).floatValue = 1f;
                }
            }
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            return true;
        }

        private static bool ApplyLipSyncRows(NftAvatarTarget target,
            List<NftMappingRow> rows, bool overwrite)
        {
            SerializedObject serialized = target.SerializedObject;
            serialized.Update();
            SerializedProperty names = serialized.FindProperty(NftSdkFields.VisemeBlendShapes);
            if (names == null)
            {
                return false;
            }
            bool changed = names.arraySize < NftKeyCatalog.VisemeSlots.Length;
            foreach (NftMappingRow row in rows)
            {
                if (!row.Checked || row.Index < 0 ||
                    row.Index >= NftKeyCatalog.VisemeSlots.Length)
                {
                    continue;
                }
                string currentName = row.Index < names.arraySize ?
                    names.GetArrayElementAtIndex(row.Index).stringValue : string.Empty;
                if ((row.Manual || overwrite || string.IsNullOrEmpty(currentName)) &&
                    (row.Manual || !string.IsNullOrEmpty(row.PendingName)) &&
                    currentName != (row.PendingName ?? string.Empty))
                {
                    changed = true;
                }
            }
            if (!changed)
            {
                return false;
            }
            Begin(target, "Apply NFT Visemes", out int group);
            Resize(names, NftKeyCatalog.VisemeSlots.Length, false);
            foreach (NftMappingRow row in rows)
            {
                if (!row.Checked || row.Index < 0 ||
                    row.Index >= NftKeyCatalog.VisemeSlots.Length)
                {
                    continue;
                }
                SerializedProperty name = names.GetArrayElementAtIndex(row.Index);
                if (!row.Manual && !overwrite && !string.IsNullOrEmpty(name.stringValue))
                {
                    continue;
                }
                if (!row.Manual && string.IsNullOrEmpty(row.PendingName))
                {
                    continue;
                }
                name.stringValue = row.PendingName ?? string.Empty;
            }
            serialized.ApplyModifiedProperties();
            Undo.CollapseUndoOperations(group);
            return true;
        }

        private static void Resize(SerializedProperty property, int count, bool clear)
        {
            if (property == null)
            {
                return;
            }
            int oldCount = clear ? 0 : property.arraySize;
            property.arraySize = Mathf.Max(property.arraySize, count);
            for (int i = oldCount; i < count; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                if (element.propertyType == SerializedPropertyType.String)
                {
                    element.stringValue = string.Empty;
                }
                else if (element.propertyType == SerializedPropertyType.Float)
                {
                    element.floatValue = 1f;
                }
            }
        }

        private static void Begin(NftAvatarTarget target, string undoName,
            out int group)
        {
            Undo.IncrementCurrentGroup();
            group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(undoName);
            Undo.RecordObject(target.Descriptor, undoName);
        }
    }
}
