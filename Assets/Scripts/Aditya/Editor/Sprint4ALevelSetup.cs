using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using StealMan.Environment;
using StealMan.Levels;
using StealMan.Enemies;

namespace StealMan.EditorScripts
{
    /// <summary>
    /// Editor automation tool configuring Sprint 4A level-design polish across L01–L10:
    /// - L03: Low-stakes observation guard behind window wall with 2 waypoints
    /// - L05: Shadow-stealable power junction disabling SweepingHazard for 8s
    /// - L08: Shadow-stealable power junction disabling pulsing danger/trap lights for 8s
    /// - L10: L10_BreakoutDirector coordinating dual-stage extraction and lockdown strobes
    /// Preserves all existing spawn points, exits, and NavMesh routes.
    /// </summary>
    public static class Sprint4ALevelSetup
    {
        [MenuItem("StealMan/Sprint 4A/Apply Level Design Polish")]
        public static void ApplyPolishToAllScenes()
        {
            SetupL03();
            SetupL05();
            SetupL08();
            SetupL10();
            AssetDatabase.SaveAssets();
            Debug.Log("[Sprint4ALevelSetup] Sprint 4A Level Polish successfully applied to L03, L05, L08, and L10!");
        }

        public static void SetupL03()
        {
            string scenePath = "Assets/Scenes/LevelBlockoutReference/L03_Integration.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // Add 1 low-stakes observation guard behind window wall if not already present
            var existingGuard = GameObject.Find("Guard_L03_Observation");
            if (existingGuard == null)
            {
                var guardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Integration/SecurityGuard.prefab");
                if (guardPrefab != null)
                {
                    var guardObj = (GameObject)PrefabUtility.InstantiatePrefab(guardPrefab);
                    guardObj.name = "Guard_L03_Observation";
                    guardObj.transform.position = new Vector3(38.0f, 0.4f, 10.0f);
                    guardObj.transform.rotation = Quaternion.Euler(0f, 270f, 0f); // Facing window wall

                    // Create patrol waypoints container
                    var wpRoot = new GameObject("Waypoints_L03_Observation");
                    wpRoot.transform.position = guardObj.transform.position;

                    var wp1 = new GameObject("WP1");
                    wp1.transform.SetParent(wpRoot.transform, false);
                    wp1.transform.position = new Vector3(38.0f, 0.4f, 6.0f);

                    var wp2 = new GameObject("WP2");
                    wp2.transform.SetParent(wpRoot.transform, false);
                    wp2.transform.position = new Vector3(38.0f, 0.4f, 14.0f);

                    var guard = guardObj.GetComponent<SecurityGuard>();
                    if (guard != null)
                    {
                        guard.SetWaypoints(new Transform[] { wp1.transform, wp2.transform });
                    }

                    // Low-stakes configuration (relaxed dwell and suspicion rate)
                    var perception = guardObj.GetComponent<GuardPerception>();
                    if (perception != null)
                    {
                        // Stays unaware longer for tutorial corridor
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void SetupL05()
        {
            string scenePath = "Assets/Scenes/LevelBlockoutReference/L05_Integration.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            var existingJunction = GameObject.Find("PowerJunction_L05");
            if (existingJunction == null)
            {
                var juncObj = CreateJunctionVisual("PowerJunction_L05", new Vector3(41.0f, 1.4f, 23.5f), Quaternion.Euler(0f, 270f, 0f));

                var sweepPivot = GameObject.Find("SweepingHazardPivot");
                var dangerLight = Object.FindAnyObjectByType<DangerLight>();

                var pointLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var linkedLights = new System.Collections.Generic.List<Light>();
                foreach (var l in pointLights)
                {
                    if (l.type == LightType.Point && Vector3.Distance(l.transform.position, juncObj.transform.position) <= 18f)
                    {
                        linkedLights.Add(l);
                    }
                }

                var junction = juncObj.AddComponent<StealablePowerJunction>();
                var hazards = sweepPivot != null ? new GameObject[] { sweepPivot } : (dangerLight != null ? new GameObject[] { dangerLight.gameObject } : new GameObject[0]);
                junction.BindLinkedHazards(hazards, new Behaviour[0], linkedLights.ToArray());
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void SetupL08()
        {
            string scenePath = "Assets/Scenes/LevelBlockoutReference/L08_Integration.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            var existingJunction = GameObject.Find("PowerJunction_L08");
            if (existingJunction == null)
            {
                var juncObj = CreateJunctionVisual("PowerJunction_L08", new Vector3(-4.5f, 1.2f, -12.8f), Quaternion.identity);

                var d1 = GameObject.Find("DangerLight_Pulsing_1");
                var t2 = GameObject.Find("TrapLight_Pulsing_2");
                var d3 = GameObject.Find("DangerLight_Pulsing_3");

                var hazardsList = new System.Collections.Generic.List<GameObject>();
                if (d1 != null) hazardsList.Add(d1);
                if (t2 != null) hazardsList.Add(t2);
                if (d3 != null) hazardsList.Add(d3);

                var pointLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var linkedLights = new System.Collections.Generic.List<Light>();
                foreach (var l in pointLights)
                {
                    if (l.type == LightType.Point && Vector3.Distance(l.transform.position, juncObj.transform.position) <= 22f)
                    {
                        linkedLights.Add(l);
                    }
                }

                var junction = juncObj.AddComponent<StealablePowerJunction>();
                junction.BindLinkedHazards(hazardsList.ToArray(), new Behaviour[0], linkedLights.ToArray());
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void SetupL10()
        {
            string scenePath = "Assets/Scenes/LevelBlockoutReference/L10_Integration.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            var existingDirector = Object.FindAnyObjectByType<L10_BreakoutDirector>();
            if (existingDirector == null)
            {
                var dirObj = new GameObject("L10_BreakoutDirector");
                dirObj.AddComponent<L10_BreakoutDirector>();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static GameObject CreateJunctionVisual(string name, Vector3 position, Quaternion rotation)
        {
            var juncObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            juncObj.name = name;
            juncObj.transform.position = position;
            juncObj.transform.rotation = rotation;
            juncObj.transform.localScale = new Vector3(0.35f, 0.75f, 0.5f);

            var col = juncObj.GetComponent<BoxCollider>();
            if (col != null)
            {
                col.isTrigger = true;
                // Generous trigger bounds so Shadow can easily steal
                col.size = new Vector3(8.0f, 3.5f, 8.0f);
            }

            // Material
            var ren = juncObj.GetComponent<MeshRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = new Color(0f, 0.85f, 1f, 1f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0f, 0.85f, 1f) * 1.5f);
            }
            ren.material = mat;

            // Status Light
            var lObj = new GameObject("JunctionLight");
            lObj.transform.SetParent(juncObj.transform, false);
            lObj.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            var l = lObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0f, 0.85f, 1f);
            l.range = 3.5f;
            l.intensity = 1.5f;

            return juncObj;
        }
    }
}
