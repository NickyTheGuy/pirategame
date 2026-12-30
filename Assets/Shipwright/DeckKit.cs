using System;
using System.Collections.Generic;
using PG.CrewBases1710;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // A hired sailor's shoes, belt, pouches and accessories use the same
    // atlas. Build each combination once. The body, outer layers, weapons
    // and anything with its own material or pose stay independent.
    internal sealed class DeckKit
    {
        readonly List<(Mesh[] pieces,Mesh joined)> sets=new();
        readonly List<Mesh> pieces=new();

        // When an entire crew arrives together, let the original pieces
        // draw until their shared mesh is ready. Never build every outfit
        // in the same frame.
        int builtAt=-1;
        internal bool Available => builtAt!=Time.frameCount;

        internal Mesh Select(List<SkinnedMeshRenderer> worn,out bool waiting)
        {
            waiting=false;
            pieces.Clear();
            foreach(var r in worn)pieces.Add(r.sharedMesh);
            foreach(var set in sets)
            {
                if(set.pieces.Length!=pieces.Count)continue;
                int i=0;
                while(i<pieces.Count && pieces[i]==set.pieces[i])i++;
                if(i==pieces.Count)return set.joined;
            }
            if(!Available)
            {
                waiting=true;
                return null;
            }
            builtAt=Time.frameCount;
            var mesh=Build();
            sets.Add((pieces.ToArray(),mesh));
            return mesh;
        }

        Mesh Build()
        {
            int points=0,bones=0;
            var channels=new List<string>();
            foreach(var m in pieces)
            {
                if(!m || !m.isReadable || m.subMeshCount!=1 || m.GetTopology(0)!=MeshTopology.Triangles ||
                    m.vertexAttributeCount!=6 || !m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent) ||
                    !m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0) ||
                    !m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal) || m.bindposeCount==0)return null;
                var sizes=m.GetBonesPerVertex();
                if(sizes.Length!=m.vertexCount)return null;
                foreach(byte size in sizes)if(size>4)return null;
                points+=m.vertexCount;
                bones+=m.bindposeCount;
                for(int j=0;j<m.blendShapeCount;j++)
                {
                    string name=m.GetBlendShapeName(j);
                    if((name!="FemaleFit" && !name.StartsWith("FlexL") && !name.StartsWith("FlexR")) ||
                        m.GetBlendShapeFrameCount(j)!=1 || m.GetBlendShapeFrameWeight(j,0)!=100)return null;
                    if(!channels.Contains(name))channels.Add(name);
                }
            }
            if(points>65535 || bones>255 || !channels.Contains("FemaleFit"))return null;

            var vertices=new Vector3[points];
            var normals=new Vector3[points];
            var tangents=new Vector4[points];
            var uv=new Vector2[points];
            var bind=new Matrix4x4[bones];
            var skin=new BoneWeight[points];
            var indices=new List<int>();
            int offset=0,first=0;
            foreach(var m in pieces)
            {
                m.vertices.CopyTo(vertices,offset);
                m.normals.CopyTo(normals,offset);
                m.tangents.CopyTo(tangents,offset);
                m.uv.CopyTo(uv,offset);
                m.bindposes.CopyTo(bind,first);
                m.boneWeights.CopyTo(skin,offset);
                foreach(int index in m.triangles)indices.Add(index+offset);
                for(int k=offset;k<offset+m.vertexCount;k++)
                {
                    ref var w=ref skin[k];
                    w.boneIndex0+=first;
                    w.boneIndex1+=first;
                    w.boneIndex2+=first;
                    w.boneIndex3+=first;
                }
                offset+=m.vertexCount;
                first+=m.bindposeCount;
            }
            var kit=new Mesh {name="Watch kit",vertices=vertices,normals=normals,tangents=tangents,
                uv=uv,bindposes=bind,boneWeights=skin};
            kit.SetTriangles(indices,0);
            // All bend channels come from GarmentFlex. Keep a zero delta on
            // each piece without that stop, including one-sided equipment.
            var turns=new Vector3[points];
            var scratch=new (Vector3[] p,Vector3[] n,Vector3[] t)[pieces.Count];
            for(int i=0;i<pieces.Count;i++)
            {
                int n=pieces[i].vertexCount;
                scratch[i]=(new Vector3[n],new Vector3[n],new Vector3[n]);
            }
            foreach(string name in channels)
            {
                Array.Clear(vertices,0,points);
                Array.Clear(normals,0,points);
                Array.Clear(turns,0,points);
                offset=0;
                for(int i=0;i<pieces.Count;i++)
                {
                    var m=pieces[i];
                    int channel=m.GetBlendShapeIndex(name);
                    if(channel>=0)
                    {
                        var (p,n,t)=scratch[i];
                        m.GetBlendShapeFrameVertices(channel,0,p,n,t);
                        p.CopyTo(vertices,offset);
                        n.CopyTo(normals,offset);
                        t.CopyTo(turns,offset);
                    }
                    offset+=m.vertexCount;
                }
                kit.AddBlendShapeFrame(name,100,vertices,normals,turns);
            }
            return kit;
        }

        internal void Close()
        {
            foreach(var set in sets)if(set.joined)UnityEngine.Object.Destroy(set.joined);
        }
    }

    internal sealed partial class JackalRig
    {
        DeckKit kits;
        List<SkinnedMeshRenderer> kitParts;
        SkinnedMeshRenderer kit;
        bool waitingKit;

        void FitDeckWear()
        {
            if(hairStyles==null)return;
            if(dressed!=clothes.Revision)
            {
                dressed=clothes.Revision;
                FitKit();
                FitHair();
            }
            else if(waitingKit && kits.Available)FitKit();
        }

        void FitKit()
        {
            waitingKit=false;
            if(kits==null || !TryGetComponent<GarmentFlex>(out var flex))return;
            kitParts??=new();
            if(kit)
            {
                kit.enabled=false;
                foreach(var piece in kitParts)piece.forceRenderingOff=outside;
            }
            kitParts.Clear();
            Material atlas=null;
            var frame=clothes.Surface.transform;
            foreach(var part in Parts.Values)
            {
                if(!part.enabled || part.HasPropertyBlock())continue;
                var paint=part.sharedMaterial;
                if(!paint || paint.name!="Crew_Kit_1710" || (atlas && paint!=atlas))continue;
                var t=part.transform;
                if(t.parent!=frame.parent || !t.localPosition.Equals(frame.localPosition) ||
                    !t.localRotation.Equals(frame.localRotation) || !t.localScale.Equals(frame.localScale) ||
                    part.rootBone!=clothes.Surface.rootBone)continue;
                if(kitParts.Count>0)
                {
                    var first=kitParts[0];
                    if(part.quality!=first.quality || part.gameObject.layer!=first.gameObject.layer ||
                        part.renderingLayerMask!=first.renderingLayerMask || part.shadowCastingMode!=first.shadowCastingMode ||
                        part.receiveShadows!=first.receiveShadows)continue;
                }
                atlas=paint;
                kitParts.Add(part);
            }
            if(kitParts.Count<2)return;
            var mesh=kits.Select(kitParts,out waitingKit);
            if(!mesh)return;

            if(!kit)
            {
                var node=new GameObject("Watch kit").transform;
                node.SetParent(frame.parent,false);
                node.SetLocalPositionAndRotation(frame.localPosition,frame.localRotation);
                node.localScale=frame.localScale;
                kit=node.gameObject.AddComponent<SkinnedMeshRenderer>();
            }
            var source=kitParts[0];
            kit.gameObject.layer=source.gameObject.layer;
            kit.sharedMaterial=atlas;
            kit.renderingLayerMask=source.renderingLayerMask;
            kit.shadowCastingMode=source.shadowCastingMode;
            kit.receiveShadows=source.receiveShadows;
            kit.quality=source.quality;
            kit.rootBone=source.rootBone;
            kit.sharedMesh=mesh;
            var bones=new Transform[mesh.bindposeCount];
            int at=0;
            foreach(var piece in kitParts)
            {
                var targets=piece.bones;
                targets.CopyTo(bones,at);
                at+=targets.Length;
                piece.forceRenderingOff=true;
            }
            kit.bones=bones;
            // The first two skinning frames temporarily use computed bounds.
            // Use the same stable envelope that every wardrobe piece returns to.
            kit.localBounds=CrewWardrobe.CrewBounds;
            kit.SetBlendShapeWeight(mesh.GetBlendShapeIndex("FemaleFit"),100*clothes.Fit);
            kit.enabled=true;
            kit.forceRenderingOff=outside;
            flex.SetKit(kit);
        }
    }
}
