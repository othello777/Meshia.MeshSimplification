#nullable enable

namespace Touma.MeshSimplification
{
    /// <summary>
    /// Optional per vertex constraints for one mesh, indexed like the mesh's vertices.
    /// </summary>
    public sealed class VertexConstraints
    {
        /// <summary>
        /// Multiplies the error of each vertex (1 = normal, larger = kept longer). May be null.
        /// </summary>
        public float[]? Weights;

        /// <summary>
        /// Largest allowed deviation from the original surface around each vertex, in mesh units
        /// (<see cref="float.MaxValue"/> = unlimited). A merge whose estimated deviation exceeds the limit of either vertex
        /// is never applied, so the mesh may keep more triangles than requested. May be null.
        /// </summary>
        public float[]? MaxDeviation;
    }
}
