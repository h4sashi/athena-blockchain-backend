using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

[InitializeOnLoad]
public static class AutoRenameEditor
{
    static AutoRenameEditor()
    {
        EditorApplication.hierarchyChanged += OnHierarchyChanged;
    }

    private static void OnHierarchyChanged()
    {
        // only run when not playing/entering playmode
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        var all = Object.FindObjectsOfType<AutoRename>();
        if (all == null || all.Length == 0) return;

        // Group AutoRename components by resolved baseName (component.baseName or stripped name)
        var groups = new Dictionary<string, List<AutoRename>>();

        foreach (var comp in all)
        {
            // Resolve base name (use explicit baseName if set, otherwise strip suffix from current name)
            string resolvedBase = string.IsNullOrEmpty(comp.baseName)
                ? AutoRename.StripNumberSuffix(comp.gameObject.name)
                : comp.baseName;

            if (!groups.ContainsKey(resolvedBase))
                groups[resolvedBase] = new List<AutoRename>();

            groups[resolvedBase].Add(comp);
        }

        foreach (var kvp in groups)
        {
            string baseName = kvp.Key;
            var comps = kvp.Value;

            // Take numbering settings from the first component in the group.
            // (Keep these consistent across same-base objects for predictable results.)
            bool keepFirst = comps[0].keepFirstUntouched;
            int startIndex = comps[0].startIndex;
            if (startIndex < 0) startIndex = 0;

            // Collect used indices from already-numbered objects and collect those without suffix
            HashSet<int> used = new HashSet<int>();
            List<AutoRename> withoutSuffix = new List<AutoRename>();

            foreach (var c in comps)
            {
                if (TryParseSuffix(c.gameObject.name, baseName, out int idx))
                {
                    used.Add(idx);
                }
                else
                {
                    withoutSuffix.Add(c);
                }
            }

            // Decide one object to keep baseName (if requested)
            AutoRename keepOne = null;
            if (keepFirst && withoutSuffix.Count > 0)
            {
                // pick deterministic one (lowest InstanceID)
                withoutSuffix.Sort((a, b) => a.gameObject.GetInstanceID().CompareTo(b.gameObject.GetInstanceID()));
                keepOne = withoutSuffix[0];
                withoutSuffix.RemoveAt(0);
            }

            // If keepFirst is true and startIndex == 0, bump candidate to 1 to avoid collision between baseName and baseName_0
            int candidate = startIndex;
            if (keepFirst && startIndex == 0) candidate = 1;

            // Assign lowest available indices to the remaining unnamed objects
            foreach (var u in withoutSuffix)
            {
                while (used.Contains(candidate)) candidate++;
                string newName = $"{baseName}_{candidate}";
                if (u.gameObject.name != newName)
                {
                    Undo.RecordObject(u.gameObject, "Auto Rename (Duplicate)");
                    u.gameObject.name = newName;
                    EditorUtility.SetDirty(u.gameObject);
                }
                used.Add(candidate);
                candidate++;
            }
        }
    }

    private static bool TryParseSuffix(string name, string baseName, out int index)
    {
        index = -1;
        if (string.IsNullOrEmpty(name)) return false;
        if (!name.StartsWith(baseName)) return false;
        if (name.Length == baseName.Length) return false;
        if (name[baseName.Length] != '_') return false;
        string part = name.Substring(baseName.Length + 1);
        return int.TryParse(part, out index);
    }
}
