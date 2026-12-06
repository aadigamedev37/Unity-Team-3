using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
namespace StealMan.Enemies
{
    // Owns one navigation mesh per loaded campaign scene; excludes moving actors.
    public sealed class EncounterNavigation : MonoBehaviour
    {
        private NavMeshData data;
        private NavMeshDataInstance instance;
        private void Start()
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(null, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component != null &&
                (s.component.gameObject.scene != gameObject.scene ||
                 s.component.GetComponentInParent<SecurityGuard>() != null ||
                 s.component.GetComponentInParent<CharacterController>() != null ||
                 s.component.GetComponentInParent<IShadowController>() != null));
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.3f; settings.agentHeight = 1.8f;
            settings.agentClimb = 0.35f; settings.agentSlope = 45f;
            var guards = FindObjectsByType<SecurityGuard>(FindObjectsSortMode.None);
            if (guards.Length == 0) return;
            Bounds bounds = new Bounds(guards[0].transform.position, Vector3.one * 20f);
            foreach(var guard in guards) bounds.Encapsulate(new Bounds(guard.transform.position, Vector3.one * 30f));
            data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data != null) instance = NavMesh.AddNavMeshData(data);
        }
        private void OnDestroy() { if (instance.valid) instance.Remove(); if (data != null) Destroy(data); }
    }
}