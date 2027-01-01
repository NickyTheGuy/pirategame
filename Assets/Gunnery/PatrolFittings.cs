using System.Collections.Generic;
using PirateGame.Shipwright;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Gunnery
{
    // The two patrols in a tier share a model. Reuse the immutable fittings
    // between them, with a separate switch for the near-only interior.
    internal sealed class PatrolFittings
    {
        readonly List<(Mesh[] parts,int[] slots,Mesh combined)> built=new();
        readonly List<int> slots=new();
        static readonly VertexAttributeDescriptor[] Layout={
            new(VertexAttribute.Position),
            new(VertexAttribute.Normal),
            new(VertexAttribute.Tangent,dimension:4),
            new(VertexAttribute.TexCoord0,dimension:2)
        };
        readonly List<VertexAttributeDescriptor> format=new();
        readonly List<MeshRenderer> deck=new(), inside=new();
        readonly List<Mesh> parts=new();
        readonly List<Material> colours=new(), paints=new();
        readonly List<int> offsets=new(), counts=new();

        // The two smaller brigs board through the starboard aisle of the
        // lower deck. Refit the few loose furnishings which spanned it before
        // batching. Keep a single source for each pair of patrols.
        readonly Dictionary<Mesh,Mesh> refits=new();
        void CabinPassage(MeshFilter part)
        {
            var source=part.sharedMesh;
            if(refits.TryGetValue(source,out var fitted)) { part.sharedMesh=fitted; return; }
            var frame=part.transform.localToWorldMatrix;
            var inverse=frame.inverse;
            bool bench=part.name.StartsWith("Interior Shipwright");
            bool chest=part.name.StartsWith("Interior Powder");
            // Only the shortest patrol has the bench adjacent to the prize
            // rack. The heavy brig carries a low chest in that position.
            float x=frame.MultiplyPoint3x4(source.bounds.center).x;
            if(bench ? x>2 : !chest && x<2) return;
            var points=source.vertices;
            fitted=Object.Instantiate(source);
            if(chest)
            {
                // The false doors are two solid blocks sitting above a pair
                // of complete copper-bound powder chests. Keep the latter.
                for(int slot=0;slot<source.subMeshCount;slot++)
                {
                    var indices=source.GetTriangles(slot);
                    int write=0;
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        if(frame.MultiplyPoint3x4(points[indices[i]]).y> -1.642f) continue;
                        for(int j=0;j<3;j++) indices[write++]=indices[i+j];
                    }
                    fitted.SetTriangles(indices,0,write,slot,false);
                }
            }
            else
            {
                for(int i=0;i<points.Length;i++)
                {
                    var p=frame.MultiplyPoint3x4(points[i]);
                    if(bench)
                    {
                        // Narrow the working top and scribe its feet to the
                        // rising planks at the turn of the bilge.
                        p.x=2.04f+(p.x-1.526f)*.68f;
                        if(p.y< -2.30f)
                            p.y=Mathf.Max(p.y,-2.373f+1.23f*(p.x-2.03f)-.10f*(p.z+4.40f));
                    }
                    else if(p.z> -3.4f) p.x=2.055f+(p.x-1.69f)*.65f;
                    else continue;
                    points[i]=inverse.MultiplyPoint3x4(p);
                }
                fitted.vertices=points;
            }
            fitted.RecalculateBounds();
            refits.Add(source,fitted);
            part.sharedMesh=fitted;
        }

        internal void Fit(Transform model,List<Renderer> details)
        {
            foreach(var part in model.GetComponentsInChildren<MeshRenderer>())
            {
                if(part.transform.parent!=model || !part.enabled || part.forceRenderingOff ||
                    part.HasPropertyBlock() || part.gameObject.layer!=0 ||
                    part.shadowCastingMode!=ShadowCastingMode.On || !part.receiveShadows)continue;
                string name=part.name;
                if(PlankDamage.Cuttable(name) || name.StartsWith("Ensign") || name.StartsWith("Pennant") || name.StartsWith("Bower anchors") ||
                    name.StartsWith("Rudder") || name.Contains("side tackles") || name.Contains("barrel pitch") ||
                    name.Contains("carriage") || name.Contains("trucks") ||
                    PatrolCanvas.Panel(name)>=0 || PatrolCanvas.Lines(name)>=0)continue;
                if(!part.TryGetComponent<MeshFilter>(out var filter))continue;
                if(name is "Interior Shipwright | bench, mallet, oakum and augers" or
                    "Interior Starboard | lockers and hammocks stowed for action" or
                    "Interior Powder room | closed, copper fastenings") CabinPassage(filter);
                if(!Compatible(filter.sharedMesh,part))continue;
                (details.Contains(part) ? inside : deck).Add(part);
            }
            Assemble(deck,null);
            Assemble(inside,details);
        }

        bool Compatible(Mesh mesh,MeshRenderer part)
        {
            if(!mesh || !mesh.isReadable || (mesh.vertexCount>65535 && !SystemInfo.supports32bitsIndexBuffer) || mesh.vertexCount==0 ||
                mesh.vertexBufferCount!=1 || mesh.GetVertexBufferStride(0)!=48)return false;
            mesh.GetVertexAttributes(format);
            if(format.Count!=Layout.Length)return false;
            for(int i=0;i<format.Count;i++)if(!format[i].Equals(Layout[i]))return false;
            part.GetSharedMaterials(paints);
            if(paints.Count!=mesh.subMeshCount)return false;
            for(int i=0;i<paints.Count;i++)
                if(!paints[i] || paints[i].renderQueue>(int)RenderQueue.GeometryLast ||
                    mesh.GetTopology(i)!=MeshTopology.Triangles)return false;
            return true;
        }

        // Keep the exact local frame. Never bake or re-normalize a position,
        // normal, UV or tangent. A large ship can share a single draw per
        // paint across several fittings, even past the 16-bit vertex limit.
        void Assemble(List<MeshRenderer> group,List<Renderer> details)
        {
            int start=0;
            while(start<group.Count)
            {
                int vertices=0,end=start;
                var source=group[start].transform;
                while(end<group.Count)
                {
                    var part=group[end];
                    var t=part.transform;
                    var mesh=t.GetComponent<MeshFilter>().sharedMesh;
                    if(!t.localPosition.Equals(source.localPosition) || !t.localRotation.Equals(source.localRotation) ||
                        !t.localScale.Equals(source.localScale) ||
                        (vertices+mesh.vertexCount>65535 && !SystemInfo.supports32bitsIndexBuffer))break;
                    parts.Add(mesh);
                    vertices+=mesh.vertexCount;
                    part.GetSharedMaterials(paints);
                    for(int i=0;i<paints.Count;i++)
                    {
                        int key=colours.IndexOf(paints[i]);
                        if(key<0)
                        {
                            key=colours.Count;
                            colours.Add(paints[i]);
                            counts.Add(0);
                        }
                        slots.Add(key);
                        counts[key]+=(int)mesh.GetIndexCount(i);
                    }
                    end++;
                }
                if(parts.Count>1 && colours.Count<slots.Count)
                {
                    var joined=Shared(vertices);
                    var child=new GameObject(joined.name).transform;
                    child.SetParent(source.parent,false);
                    child.SetLocalPositionAndRotation(source.localPosition,source.localRotation);
                    child.localScale=source.localScale;
                    child.gameObject.AddComponent<MeshFilter>().sharedMesh=joined;
                    var renderer=child.gameObject.AddComponent<MeshRenderer>();
                    renderer.SetSharedMaterials(colours);
                    details?.Add(renderer);
                    for(int i=start;i<end;i++)
                    {
                        group[i].enabled=false;
                        details?.Remove(group[i]);
                    }
                }
                start=end;
                parts.Clear();
                colours.Clear();
                counts.Clear();
                slots.Clear();
            }
            group.Clear();
        }

        Mesh Shared(int vertices)
        {
            foreach(var entry in built)
            {
                if(entry.parts.Length!=parts.Count || entry.slots.Length!=slots.Count)continue;
                int i=0;
                while(i<parts.Count && parts[i]==entry.parts[i])i++;
                if(i!=parts.Count)continue;
                i=0;
                while(i<slots.Count && slots[i]==entry.slots[i])i++;
                if(i==slots.Count)return entry.combined;
            }
            var mesh=Build(vertices);
            built.Add((parts.ToArray(),slots.ToArray(),mesh));
            return mesh;
        }


        Mesh Build(int vertices)
        {
            int total=0;
            offsets.Clear();
            foreach(int count in counts)
            {
                offsets.Add(total);
                total+=count;
            }

            using var inputs=Mesh.AcquireReadOnlyMeshData(parts);
            var write=Mesh.AllocateWritableMeshData(1);
            try
            {
                var output=write[0];
                output.SetVertexBufferParams(vertices,Layout);
                bool wide=vertices>65535;
                output.SetIndexBufferParams(total,wide ? IndexFormat.UInt32 : IndexFormat.UInt16);
                var points=output.GetVertexData<byte>();
                var small=wide ? default : output.GetIndexData<ushort>();
                var large=wide ? output.GetIndexData<int>() : default;
                int vertex=0,offset=0,slot=0;
                for(int i=0;i<inputs.Length;i++)
                {
                    var input=inputs[i];
                    var src=input.GetVertexData<byte>();
                    NativeArray<byte>.Copy(src,0,points,offset,src.Length);
                    offset+=src.Length;
                    for(int j=0;j<input.subMeshCount;j++)
                    {
                        int key=slots[slot++], count=input.GetSubMesh(j).indexCount;
                        if(wide)
                        {
                            var section=large.GetSubArray(offsets[key],count);
                            input.GetIndices(section,j);
                            for(int k=0;k<count;k++)section[k]+=vertex;
                        }
                        else
                        {
                            var section=small.GetSubArray(offsets[key],count);
                            input.GetIndices(section,j);
                            for(int k=0;k<count;k++)section[k]=(ushort)(section[k]+vertex);
                        }
                        offsets[key]+=count;
                    }
                    vertex+=input.vertexCount;
                }
                output.subMeshCount=counts.Count;
                for(int i=0;i<counts.Count;i++)
                    output.SetSubMesh(i,new SubMeshDescriptor(offsets[i]-counts[i],counts[i]));
            }
            catch
            {
                write.Dispose();
                throw;
            }
            var mesh=new Mesh { name="Fixed fittings" };
            Mesh.ApplyAndDisposeWritableMeshData(write,mesh);
            // SetSubMesh measures individual sections. The combined renderer
            // also needs a nonzero hull-local box for views inside the stern.
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal void Close()
        {
            foreach(var entry in built)Object.Destroy(entry.combined);
            built.Clear();
            foreach(var mesh in refits.Values) Object.Destroy(mesh);
            refits.Clear();
        }
    }
}
