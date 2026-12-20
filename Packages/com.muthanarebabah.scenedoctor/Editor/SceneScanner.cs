using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MuthanaRebabah.SceneDoctor
{
    [Serializable]
    public class ScanSettings
    {
        // How far (in meters) an object may hover above or sink into the ground before it is reported.
        public float groundThreshold = 0.1f;

        // Objects below this world height are reported as lost.
        public float belowWorldY = -100f;
    }

    /// <summary>Finds common problems in the open scenes. It never changes the scene.</summary>
    public static class SceneScanner
    {
        // Colliders sharing at least this much of the smaller one's volume count as overlapping.
        private const float OverlapRatio = 0.5f;

        // A collider counts as visible when a renderer covers at least this much of it.
        private const float VisibleRatio = 0.25f;
        private const float RendererPadding = 0.1f;

        // Higher surfaces are treated as roofs, not as ground covering the object.
        private const float MaxBurialDepth = 2f;

        public static List<SceneIssue> ScanOpenScenes(ScanSettings settings)
        {
            // Edit Mode does not sync moved transforms to physics by itself.
            Physics.SyncTransforms();

            var objects = GetAllObjects();
            var active = objects.Where(go => go.activeInHierarchy).ToList();
            var issues = new List<SceneIssue>();

            foreach (var go in objects)
            {
                FindMissingScripts(go, issues);
                FindMissingMeshes(go, issues);
                FindMissingMaterials(go, issues);
            }

            foreach (var go in active)
            {
                FindColliderConflicts(go, issues);
                FindBelowWorld(go, settings, issues);
            }

            FindInvisibleWalls(active, issues);
            FindGroundingProblems(active, settings, issues);

            return issues.OrderBy(i => i.Severity).ThenBy(i => i.Type).ToList();
        }

        private static List<GameObject> GetAllObjects()
        {
            var result = new List<GameObject>();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;

                foreach (var root in scene.GetRootGameObjects())
                    result.AddRange(root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject));
            }
            return result;
        }

        private static void FindMissingScripts(GameObject go, List<SceneIssue> issues)
        {
            var count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (count > 0)
                issues.Add(new SceneIssue(IssueType.MissingScript, Severity.Error, go, $"{count} missing script(s)"));
        }

        private static void FindMissingMeshes(GameObject go, List<SceneIssue> issues)
        {
            if (go.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh == null)
                issues.Add(new SceneIssue(IssueType.MissingMesh, Severity.Error, go, "Mesh Filter has no mesh"));

            if (go.TryGetComponent<SkinnedMeshRenderer>(out var skinned) && skinned.sharedMesh == null)
                issues.Add(new SceneIssue(IssueType.MissingMesh, Severity.Error, go, "Skinned Mesh Renderer has no mesh"));

            if (go.GetComponents<MeshCollider>().Any(c => c.sharedMesh == null))
                issues.Add(new SceneIssue(IssueType.MissingMesh, Severity.Error, go, "Mesh Collider has no mesh"));
        }

        private static void FindMissingMaterials(GameObject go, List<SceneIssue> issues)
        {
            // Particle, trail and line renderers often leave material slots empty on purpose.
            if (!go.TryGetComponent<Renderer>(out var renderer)) return;
            if (renderer is not (MeshRenderer or SkinnedMeshRenderer or SpriteRenderer)) return;

            var materials = renderer.sharedMaterials;
            if (materials.Length == 0 || materials.Any(m => m == null))
                issues.Add(new SceneIssue(IssueType.MissingMaterial, Severity.Error, go, "Renderer has an empty material slot"));
            else if (materials.Any(m => m.shader == null || m.shader.name == "Hidden/InternalErrorShader"))
                issues.Add(new SceneIssue(IssueType.MissingMaterial, Severity.Error, go, "Material uses a missing or broken shader"));
        }

        private static void FindColliderConflicts(GameObject go, List<SceneIssue> issues)
        {
            var colliders = go.GetComponents<Collider>().Where(c => c.enabled).ToArray();
            var duplicates = new HashSet<Collider>();

            for (var a = 0; a < colliders.Length; a++)
            {
                for (var b = a + 1; b < colliders.Length; b++)
                {
                    if (duplicates.Contains(colliders[a]) || duplicates.Contains(colliders[b])) continue;

                    if (AreIdentical(colliders[a], colliders[b]))
                    {
                        duplicates.Add(colliders[b]);
                        issues.Add(new SceneIssue(IssueType.DuplicateCollider, Severity.Warning, go,
                            $"Duplicate {colliders[b].GetType().Name}") { Collider = colliders[b] });
                    }
                    // A solid collider inside a trigger is a common, intended setup.
                    else if (colliders[a].isTrigger == colliders[b].isTrigger &&
                             Overlap(colliders[a].bounds, colliders[b].bounds) >= OverlapRatio)
                    {
                        issues.Add(new SceneIssue(IssueType.OverlappingColliders, Severity.Info, go,
                            $"{colliders[a].GetType().Name} overlaps {colliders[b].GetType().Name}"));
                    }
                }
            }
        }

        private static bool AreIdentical(Collider a, Collider b)
        {
            return a.GetType() == b.GetType() && EditorJsonUtility.ToJson(a) == EditorJsonUtility.ToJson(b);
        }

        private static void FindBelowWorld(GameObject go, ScanSettings settings, List<SceneIssue> issues)
        {
            var transform = go.transform;
            if (transform is RectTransform || transform.position.y >= settings.belowWorldY) return;

            // Report the topmost lost object only, not all of its children.
            if (transform.parent != null && transform.parent.position.y < settings.belowWorldY) return;

            issues.Add(new SceneIssue(IssueType.BelowWorld, Severity.Warning, go,
                $"Far below the world (Y = {Format(transform.position.y)})"));
        }

        // Compares every unowned collider with every renderer; a spatial grid would help in very large scenes.
        private static void FindInvisibleWalls(List<GameObject> objects, List<SceneIssue> issues)
        {
            var rendererBounds = new List<Bounds>();
            foreach (var renderer in objects.SelectMany(go => go.GetComponents<Renderer>()).Where(r => r.enabled))
            {
                var bounds = renderer.bounds;
                bounds.Expand(RendererPadding * 2f);
                rendererBounds.Add(bounds);
            }

            foreach (var go in objects)
            {
                var collider = go.GetComponents<Collider>()
                    .FirstOrDefault(c => c.enabled && !c.isTrigger && c is not TerrainCollider);
                if (collider == null) continue;
                if (go.GetComponentsInChildren<Renderer>().Any(r => r.enabled)) continue;
                if (go.GetComponentsInParent<Renderer>().Any(r => r.enabled)) continue;

                var bounds = collider.bounds;
                if (rendererBounds.Any(r => CoveredPart(bounds, r) >= VisibleRatio)) continue;

                issues.Add(new SceneIssue(IssueType.InvisibleWall, Severity.Warning, go,
                    $"{collider.GetType().Name} has no visible renderer nearby"));
            }
        }

        private static void FindGroundingProblems(List<GameObject> objects, ScanSettings settings, List<SceneIssue> issues)
        {
            var props = new Dictionary<Transform, Bounds>();
            foreach (var go in objects)
            {
                if (!TryGetMeshBounds(go, out var bounds)) continue;

                var root = GetPropRoot(go.transform);
                if (props.TryGetValue(root, out var combined))
                    bounds.Encapsulate(combined);
                props[root] = bounds;
            }

            foreach (var (root, bounds) in props)
            {
                // Already reported as below the world.
                if (root.position.y < settings.belowWorldY) continue;

                if (TryGetFloatingGap(root, bounds, settings.groundThreshold, out var gap))
                {
                    issues.Add(new SceneIssue(IssueType.FloatingObject, Severity.Warning, root.gameObject,
                        $"Floating {Format(gap)} m above the ground") { GroundOffset = -gap });
                }
                else if (TryGetBurialDepth(root, bounds, out var depth) && depth > settings.groundThreshold)
                {
                    issues.Add(new SceneIssue(IssueType.BuriedObject, Severity.Warning, root.gameObject,
                        $"Buried {Format(depth)} m into the ground") { GroundOffset = depth });
                }
            }
        }

        private static bool TryGetMeshBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            if (!go.TryGetComponent<Renderer>(out var renderer) || !renderer.enabled) return false;

            bounds = renderer.bounds;
            return renderer switch
            {
                MeshRenderer => go.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null,
                SkinnedMeshRenderer skinned => skinned.sharedMesh != null,
                _ => false
            };
        }

        // Parts of one prop (a rendered parent or a prefab instance) are checked together,
        // so the hat on a character is not reported as floating.
        private static Transform GetPropRoot(Transform transform)
        {
            var root = transform;
            for (var parent = transform.parent; parent != null; parent = parent.parent)
            {
                if (parent.TryGetComponent<MeshRenderer>(out _) ||
                    PrefabUtility.IsOutermostPrefabInstanceRoot(parent.gameObject))
                    root = parent;
            }
            return root;
        }

        private static bool TryGetFloatingGap(Transform root, Bounds bounds, float threshold, out float gap)
        {
            gap = float.PositiveInfinity;

            // Anything touching the object from any side supports it, e.g. a wall behind a lamp.
            var touching = Physics.OverlapBox(bounds.center, bounds.extents + Vector3.one * threshold,
                Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (touching.Any(c => !c.transform.IsChildOf(root))) return false;

            var hits = 0;
            foreach (var point in SamplePoints(bounds, bounds.min.y))
            {
                if (!TryHitBelow(root, point, float.PositiveInfinity, null, out var hit)) continue;

                hits++;
                gap = Mathf.Min(gap, hit.distance);
            }

            // With little or nothing below most points, the object is most likely the ground itself.
            return hits >= 3 && gap > threshold;
        }

        private static bool TryGetBurialDepth(Transform root, Bounds bounds, out float depth)
        {
            // Only surfaces wider than the object count as ground, not the furniture inside a house.
            bool IsGround(Collider c) => c.bounds.size.x > bounds.size.x && c.bounds.size.z > bounds.size.z;

            // Partly buried: the ground crosses the object at every sample point (a slope only crosses some).
            depth = float.PositiveInfinity;
            var crossesEverywhere = true;
            foreach (var point in SamplePoints(bounds, bounds.max.y))
            {
                if (TryHitBelow(root, point, bounds.size.y, IsGround, out var hit))
                    depth = Mathf.Min(depth, hit.point.y - bounds.min.y);
                else
                    crossesEverywhere = false;
            }
            if (crossesEverywhere) return true;

            // Fully buried: ground right above the object and none below it.
            var top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            if (TryHitBelow(root, top, float.PositiveInfinity, IsGround, out _)) return false;
            if (!TryHitBelow(root, top + Vector3.up * MaxBurialDepth, MaxBurialDepth, IsGround, out var above)) return false;

            depth = above.point.y - bounds.min.y;
            return true;
        }

        private static bool TryHitBelow(Transform root, Vector3 origin, float distance, Func<Collider, bool> filter,
            out RaycastHit closest)
        {
            closest = default;
            var found = false;
            foreach (var hit in Physics.RaycastAll(origin, Vector3.down, distance, Physics.AllLayers,
                         QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(root)) continue;
                if (filter != null && !filter(hit.collider)) continue;
                if (found && hit.distance >= closest.distance) continue;

                closest = hit;
                found = true;
            }
            return found;
        }

        // The center and four points near the corners of the footprint.
        private static IEnumerable<Vector3> SamplePoints(Bounds bounds, float y)
        {
            var x = bounds.extents.x * 0.8f;
            var z = bounds.extents.z * 0.8f;
            var center = new Vector3(bounds.center.x, y, bounds.center.z);

            yield return center;
            yield return center + new Vector3(x, 0f, z);
            yield return center + new Vector3(x, 0f, -z);
            yield return center + new Vector3(-x, 0f, z);
            yield return center + new Vector3(-x, 0f, -z);
        }

        // How much of the smaller box lies inside the other one (0 to 1).
        private static float Overlap(Bounds a, Bounds b)
        {
            return Mathf.Max(CoveredPart(a, b), CoveredPart(b, a));
        }

        private static float CoveredPart(Bounds box, Bounds cover)
        {
            var part = 1f;
            for (var axis = 0; axis < 3; axis++)
            {
                // A minimum size keeps flat boxes, such as planes, from having no volume.
                var min = Mathf.Min(box.min[axis], box.max[axis] - 0.001f);
                var size = box.max[axis] - min;
                var shared = Mathf.Min(box.max[axis], cover.max[axis]) - Mathf.Max(min, cover.min[axis]);
                part *= Mathf.Clamp01(shared / size);
            }
            return part;
        }

        private static string Format(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
