#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Touma.MeshSimplification.Ndmf.Editor
{
    /// <summary>
    /// Limits how far simplification may move each part of a mesh based on the gap to the other layers of the avatar
    /// (skin under a tight top, a top under a corset...).
    /// </summary>
    /// <remarks>
    /// Where two layers are less than a few millimeters apart, the sub-millimeter displacement of a collapse is enough
    /// for the inner layer to poke through the outer one. The quadric error knows nothing about other meshes, and weighting
    /// does not help when a whole garment is tight, so each vertex instead gets a hard deviation limit of a fraction of its
    /// gap to the nearest other surface. Loose areas simplify freely; tight areas only take collapses that keep the gap.
    /// </remarks>
    public static class LayerProximityWeights
    {
        /// <summary>World distance under which another layer limits the deviation.</summary>
        public static float SearchDistance = 0.004f;
        /// <summary>Allowed deviation as a fraction of the gap to the nearest other surface.</summary>
        public static float GapRatio = 0.25f;
        /// <summary>Smallest deviation limit (world), so already touching layers do not freeze the mesh.</summary>
        public static float MinimumDeviation = 0.0001f;

        /// <summary>
        /// Computes the constraints of <paramref name="target"/>'s mesh, or null when no other layer is close.
        /// </summary>
        public static VertexConstraints? ComputeConstraints(Renderer target, IReadOnlyList<Renderer> layers)
        {
            var targetMesh = GetWorldMesh(target);
            if (targetMesh == null || targetMesh.Value.vertices.Length == 0)
            {
                return null;
            }
            var targetPoints = targetMesh.Value.vertices;
            var localSize = RendererUtility.GetMesh(target)?.bounds.size.magnitude ?? 0f;

            var bounds = new Bounds(targetPoints[0], Vector3.zero);
            foreach (var point in targetPoints)
            {
                bounds.Encapsulate(point);
            }
            var worldSize = bounds.size.magnitude;
            if (localSize <= 0f || worldSize <= 0f)
            {
                return null;
            }
            var worldToLocal = localSize / worldSize;
            bounds.Expand(SearchDistance * 2f);

            // Triangles of the other layers, bucketed in a grid of SearchDistance cells by their bounds.
            var inverseCell = 1f / SearchDistance;
            var grid = new Dictionary<Vector3Int, List<(Vector3 a, Vector3 b, Vector3 c)>>();
            foreach (var layer in layers)
            {
                if (layer == null || layer == target || !layer.bounds.Intersects(bounds))
                {
                    continue;
                }
                var mesh = GetWorldMesh(layer);
                if (mesh == null)
                {
                    continue;
                }
                var (vertices, triangles) = mesh.Value;
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    var a = vertices[triangles[i]];
                    var b = vertices[triangles[i + 1]];
                    var c = vertices[triangles[i + 2]];
                    var min = Vector3.Min(a, Vector3.Min(b, c));
                    var max = Vector3.Max(a, Vector3.Max(b, c));
                    if (!bounds.Intersects(new Bounds((min + max) * 0.5f, max - min)))
                    {
                        continue;
                    }
                    var cellMin = Vector3Int.FloorToInt(min * inverseCell);
                    var cellMax = Vector3Int.FloorToInt(max * inverseCell);
                    if ((long)(cellMax.x - cellMin.x + 1) * (cellMax.y - cellMin.y + 1) * (cellMax.z - cellMin.z + 1) > 512)
                    {
                        continue; // huge triangles (floors, planes) are not clothing layers
                    }
                    for (int x = cellMin.x; x <= cellMax.x; x++)
                    for (int y = cellMin.y; y <= cellMax.y; y++)
                    for (int z = cellMin.z; z <= cellMax.z; z++)
                    {
                        var key = new Vector3Int(x, y, z);
                        if (!grid.TryGetValue(key, out var list))
                        {
                            grid[key] = list = new List<(Vector3, Vector3, Vector3)>();
                        }
                        list.Add((a, b, c));
                    }
                }
            }
            if (grid.Count == 0)
            {
                return null;
            }

            var maxDeviation = new float[targetPoints.Length];
            var any = false;
            var squaredSearch = SearchDistance * SearchDistance;
            for (int i = 0; i < targetPoints.Length; i++)
            {
                var point = targetPoints[i];
                var key = Vector3Int.FloorToInt(point * inverseCell);
                var best = squaredSearch;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    if (!grid.TryGetValue(key + new Vector3Int(x, y, z), out var list))
                    {
                        continue;
                    }
                    foreach (var (a, b, c) in list)
                    {
                        var d = (ClosestPointOnTriangle(point, a, b, c) - point).sqrMagnitude;
                        if (d < best)
                        {
                            best = d;
                        }
                    }
                }
                if (best < squaredSearch)
                {
                    maxDeviation[i] = Mathf.Max(Mathf.Sqrt(best) * GapRatio, MinimumDeviation) * worldToLocal;
                    any = true;
                }
                else
                {
                    maxDeviation[i] = float.MaxValue;
                }
            }
            return any ? new VertexConstraints { MaxDeviation = maxDeviation } : null;
        }

        /// <summary>
        /// Renderers that can collide with others: active, enabled skinned or static mesh renderers.
        /// </summary>
        public static List<Renderer> CollectLayers(GameObject avatarRoot)
        {
            var result = new List<Renderer>();
            foreach (var renderer in avatarRoot.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer.enabled && (renderer is SkinnedMeshRenderer || renderer is MeshRenderer))
                {
                    result.Add(renderer);
                }
            }
            return result;
        }

        static (Vector3[] vertices, int[] triangles)? GetWorldMesh(Renderer renderer)
        {
            try
            {
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    if (skinned.sharedMesh == null)
                    {
                        return null;
                    }
                    var baked = new Mesh();
                    try
                    {
                        skinned.BakeMesh(baked);
                        var vertices = baked.vertices;
                        var position = skinned.transform.position;
                        var rotation = skinned.transform.rotation;
                        for (int i = 0; i < vertices.Length; i++)
                        {
                            vertices[i] = position + rotation * vertices[i];
                        }
                        return (vertices, baked.triangles);
                    }
                    finally
                    {
                        Object.DestroyImmediate(baked);
                    }
                }
                if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null && filter.sharedMesh.isReadable)
                {
                    var vertices = filter.sharedMesh.vertices;
                    var matrix = renderer.transform.localToWorldMatrix;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
                    }
                    return (vertices, filter.sharedMesh.triangles);
                }
            }
            catch (System.Exception)
            {
                // Meshes whose data cannot be read are skipped.
            }
            return null;
        }

        // Ericson, Real-Time Collision Detection, 5.1.5.
        static Vector3 ClosestPointOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var ap = p - a;
            var d1 = Vector3.Dot(ab, ap);
            var d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            var bp = p - b;
            var d3 = Vector3.Dot(ab, bp);
            var d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            var cp = p - c;
            var d5 = Vector3.Dot(ab, cp);
            var d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            var va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            var denominator = 1f / (va + vb + vc);
            var v = vb * denominator;
            var w = vc * denominator;
            return a + ab * v + ac * w;
        }
    }
}
