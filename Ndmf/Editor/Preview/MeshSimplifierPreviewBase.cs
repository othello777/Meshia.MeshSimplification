#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using nadena.dev.ndmf.preview;
using System.Collections;

namespace Touma.MeshSimplification.Ndmf.Editor.Preview
{
    internal abstract class MeshSimplifierPreviewBase<TDerived> : IRenderFilter
        where TDerived : MeshSimplifierPreviewBase<TDerived>
    {
        public static readonly Dictionary<Renderer, (int proxy, int simplified)> TriangleCountCache = new();

        public static TogglablePreviewNode PreviewControlNode { get; } = TogglablePreviewNode.Create(
                () => typeof(TDerived).Name,
                qualifiedName: typeof(TDerived).FullName
            );

        static TogglablePreviewNode[] PreviewControlNodes { get; } = { PreviewControlNode };

        public IEnumerable<TogglablePreviewNode> GetPreviewControlNodes() => PreviewControlNodes;

        public bool IsEnabled(ComputeContext context)
        {
            return context.Observe(PreviewControlNode.IsEnabled);
        }

        public static bool IsEnabled() => PreviewControlNode.IsEnabled.Value;

        public abstract ImmutableList<RenderGroup> GetTargetGroups(ComputeContext context);

        async Task<IRenderFilterNode> IRenderFilter.Instantiate(RenderGroup group, IEnumerable<(Renderer, Renderer)> proxyPairs, ComputeContext context)
        {
            var original = proxyPairs.First().Item1;
            var proxy = proxyPairs.First().Item2;
            var proxyMesh = RendererUtility.GetRequiredMesh(proxy);

            var (target, options, preserveBorderEdgesBoneIndices, constraints) = QueryTarget(context, group, original, proxy);

            // As in the build: geometry Avatar Optimizer removes later does not use up the target, and the counts
            // shown in the inspector match the built avatar.
            var remainingMesh = AaoMeshRemoval.CreateRemainingMesh(original, proxyMesh);
            var inputMesh = remainingMesh != null ? remainingMesh : proxyMesh;
            var inputTriangleCount = inputMesh.GetTriangleCount();
            Mesh simplifiedMesh = new();
            try
            {
                await global::Touma.MeshSimplification.Editor.EditorMeshSimplifier.SimplifyAsync(inputMesh, target, options, preserveBorderEdgesBoneIndices, constraints, simplifiedMesh);
            }
            catch (Exception)
            {
                UnityEngine.Object.DestroyImmediate(simplifiedMesh);
                throw;
            }
            finally
            {
                if (remainingMesh != null) UnityEngine.Object.DestroyImmediate(remainingMesh);
            }

            TriangleCountCache[original] = (inputTriangleCount, simplifiedMesh.GetTriangleCount());
         
            return new NdmfMeshSimplifierPreviewNode(simplifiedMesh);
        }

        protected abstract (MeshSimplificationTarget, MeshSimplifierOptions, BitArray?, VertexConstraints?) QueryTarget(ComputeContext context, RenderGroup group, Renderer original, Renderer proxy);
    }

    internal class NdmfMeshSimplifierPreviewNode : IRenderFilterNode
    {
        public RenderAspects WhatChanged => RenderAspects.Mesh;
        private readonly Mesh _simplifiedMesh;

        public NdmfMeshSimplifierPreviewNode(Mesh mesh)
        {
            _simplifiedMesh = mesh;
        }

        public void OnFrame(Renderer original, Renderer proxy)
        {
            RendererUtility.SetMesh(proxy, _simplifiedMesh);
        }

        void IDisposable.Dispose() => UnityEngine.Object.DestroyImmediate(_simplifiedMesh);
    }
}
