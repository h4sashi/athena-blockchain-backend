using UnityEngine;

[DisallowMultipleComponent]
public class AutoRename : MonoBehaviour
{
    [Tooltip("If empty, the GameObject's name (without numeric suffix) will be used as the base name.")]
    public string baseName = "";

    [Tooltip("If true, the first instance keeps the base name (e.g. 'Card') and duplicates get numbered ('Card_1', 'Card_2').\nIf false, numbering includes the original (e.g. 'Card_0', 'Card_1').")]
    public bool keepFirstUntouched = false;

    [Tooltip("Starting index for numbering (commonly 0 or 1).")]
    public int startIndex = 0;

    // When component is added, initialize baseName to a sensible value.
    private void Reset()
    {
        if (string.IsNullOrEmpty(baseName))
            baseName = StripNumberSuffix(gameObject.name);
    }

    // Helper used by editor script to derive base name
    public static string StripNumberSuffix(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        int idx = name.LastIndexOf('_');
        if (idx < 0) return name;
        string part = name.Substring(idx + 1);
        return int.TryParse(part, out _) ? name.Substring(0, idx) : name;
    }
}
