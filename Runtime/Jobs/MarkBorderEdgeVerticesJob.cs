using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
namespace Touma.MeshSimplification
{
    [BurstCompile]
    struct MarkBorderEdgeVerticesJob : IJob
    {
        [ReadOnly]
        public Mesh.MeshData Mesh;
        /// <summary>
        /// Directed true border edges (see <see cref="CollectBorderEdgesJob"/>); seam edges are excluded.
        /// </summary>
        [ReadOnly]
        public NativeHashSet<int2> BorderEdges;
        public NativeBitArray VertexIsBorderEdgeBits;
        public void Execute()
        {
            VertexIsBorderEdgeBits.Resize(Mesh.vertexCount);
            VertexIsBorderEdgeBits.Clear();
            foreach (var pair in BorderEdges)
            {
                VertexIsBorderEdgeBits.Set(pair.x, true);
                VertexIsBorderEdgeBits.Set(pair.y, true);
            }
        }
    }
}


