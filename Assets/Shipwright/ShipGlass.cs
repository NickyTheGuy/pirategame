using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        internal readonly ShipGlass glass=new();
        void Glaze(Vector3 centre,Vector3[] rim)=>glass.Pane(centre,rim,Y*rise);
    }

    // Collect the clear openings on the packing worker. A single, two-sided
    // sheet per light shares all its muntins with the opaque hull pass.
    internal sealed class ShipGlass : System.IDisposable
    {
        List<Vector3> positions=new();
        List<int> indices=new();
        Mesh mesh;
        Material glaze;

        internal void Pane(Vector3 centre,Vector3[] rim,Vector3 offset)
        {
            int first=positions.Count;
            positions.Add(centre+offset);
            foreach(var corner in rim) positions.Add(corner+offset);
            for(int i=0;i<rim.Length;i++)
            {
                indices.Add(first);
                indices.Add(first+1+i);
                indices.Add(first+1+(i+1)%rim.Length);
            }
        }

        // The four classic ships can reuse this mesh across multiple
        // instances and store damage never needs to rebuild the glass.
        internal MeshRenderer Fit(Transform parent)
        {
            if(!mesh)
            {
                if(indices.Count==0) return null;
                mesh=new Mesh { name="Leaded lights" };
                mesh.SetVertices(positions);
                mesh.SetTriangles(indices,0);
                mesh.UploadMeshData(true);
                positions=null;
                indices=null;
                glaze=new Material(Resources.Load<Shader>("Dock/Glazing"));
            }
            var group=new GameObject(mesh.name) {layer=parent.gameObject.layer};
            group.transform.SetParent(parent,false);
            group.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=group.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=glaze;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            return renderer;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(glaze);
        }
    }
}
