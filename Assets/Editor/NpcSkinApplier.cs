using UnityEditor;
using UnityEngine;

public static class NpcSkinApplier
{
    private static readonly string[] Keys = { "шея", "голова", "ступни", "ноги", "бедро", "тело", "руки", "ладони", "уши", "лицо" };
    private static readonly string[] Names = { "Neck", "Hair", "Feet", "Legs", "Thigh", "Body", "Arms", "Hands", "Ears", "Face" };

    private static void Apply(int n)
    {
        int count = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string cur = mats[i].name;
                    for (int k = 0; k < Keys.Length; k++)
                    {
                        if (!cur.Contains(Keys[k]) && !cur.Contains("_" + Names[k])) continue;
                        Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/NPC/Materials/NPC" + n + "_" + Names[k] + ".mat");
                        if (m == null) break;
                        mats[i] = m;
                        changed = true;
                        break;
                    }
                }
                if (!changed) continue;
                Undo.RecordObject(r, "NPC Skin");
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
                count++;
            }
        }
        Debug.Log("NPC Skin " + n + ": обновлено рендереров " + count);
    }

    [MenuItem("Tools/NPC Skin/1")] private static void S1() { Apply(1); }
    [MenuItem("Tools/NPC Skin/2")] private static void S2() { Apply(2); }
    [MenuItem("Tools/NPC Skin/3")] private static void S3() { Apply(3); }
    [MenuItem("Tools/NPC Skin/4")] private static void S4() { Apply(4); }
}
