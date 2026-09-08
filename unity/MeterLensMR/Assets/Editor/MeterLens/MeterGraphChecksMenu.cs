using UnityEditor;
using UnityEngine;

namespace MeterLens.EditorTools
{
    public static class MeterGraphChecksMenu
    {
        [MenuItem("MeterLens/6. Run Graph Buffer Checks")]
        public static void Run()
        {
            Diagnostics.MeterGraphChecks.Run(Debug.Log);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/MeterLens/ExpandedGraphPanel.prefab");
            if (prefab == null || prefab.GetComponent<ExpandedGraphPanel>() == null)
                throw new System.Exception("Expanded graph prefab did not import");
            Debug.Log("Graph buffer checks and expanded prefab import passed. Run menu 3 for Play Mode interaction checks; Quest acceptance is separate.");
        }
    }
}
