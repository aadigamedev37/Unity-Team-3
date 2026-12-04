#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace StealMan.EditorScripts
{
    public static class PlayerWeaponPrefabBuilder
    {
        [MenuItem("StealMan/Build PlayerCarbine Prefab")]
        public static void BuildPrefab()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prefabs/Integration/L04Security.mat");
            if (mat == null) mat = Resources.Load<Material>("L04Security");

            var root = new GameObject("PlayerCarbine");

            CreateBox(root, "Receiver", new Vector3(0, 0, 0), new Vector3(0.065f, 0.09f, 0.32f), Vector3.zero, mat);
            CreateBox(root, "Stock", new Vector3(0, -0.02f, -0.24f), new Vector3(0.05f, 0.10f, 0.22f), Vector3.zero, mat);
            CreateBox(root, "Grip", new Vector3(0, -0.08f, -0.06f), new Vector3(0.045f, 0.12f, 0.06f), new Vector3(18f, 0, 0), mat);
            CreateBox(root, "Magazine", new Vector3(0, -0.10f, 0.08f), new Vector3(0.04f, 0.15f, 0.08f), new Vector3(12f, 0, 0), mat);
            CreateBox(root, "Handguard", new Vector3(0, 0.01f, 0.28f), new Vector3(0.055f, 0.07f, 0.28f), Vector3.zero, mat);
            CreateBox(root, "Barrel", new Vector3(0, 0.015f, 0.48f), new Vector3(0.025f, 0.025f, 0.30f), Vector3.zero, mat);
            CreateBox(root, "MuzzleBrake", new Vector3(0, 0.015f, 0.65f), new Vector3(0.035f, 0.035f, 0.06f), Vector3.zero, mat);
            CreateBox(root, "Sight", new Vector3(0, 0.065f, 0.04f), new Vector3(0.03f, 0.04f, 0.10f), Vector3.zero, mat);

            var muz = new GameObject("Muzzle");
            muz.transform.SetParent(root.transform, false);
            muz.transform.localPosition = new Vector3(0, 0.015f, 0.68f);

            var rhGrip = new GameObject("RightHandGrip");
            rhGrip.transform.SetParent(root.transform, false);
            rhGrip.transform.localPosition = new Vector3(0.01f, -0.07f, -0.06f);

            var lhGrip = new GameObject("LeftHandGrip");
            lhGrip.transform.SetParent(root.transform, false);
            lhGrip.transform.localPosition = new Vector3(-0.06f, -0.02f, 0.20f);

            string path = "Assets/Resources/PlayerCarbine.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PlayerWeaponPrefabBuilder] Successfully created " + path);
        }

        private static GameObject CreateBox(GameObject parent, string name, Vector3 pos, Vector3 scale, Vector3 rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = rot;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
#endif
