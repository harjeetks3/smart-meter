using UnityEditor;
using UnityEngine;

namespace MeterLens.EditorTools
{
    public static class MeterPulseChecksMenu
    {
        [MenuItem("MeterLens/7. Run Energy Pulse Checks")]
        public static void Run()
        {
            Diagnostics.MeterPulseChecks.Run(Debug.Log);
            Debug.Log("Pulse policy passed. Run menu 3 for Play Mode wiring checks; Quest motion/comfort acceptance is separate.");
        }
    }
}
