namespace PG.CrewBases1710 {
using UnityEngine;
using UnityEngine.Rendering;

// A watch may wear the same few cuts a hundred times. Keep every exposed
// triangle in the original order, but only skin the points those faces use.
// Always cut from the intact pattern so changing coats can uncover limbs.
internal static class BodyCut {
    static bool Supported(Mesh m){
        if(!m.isReadable || m.vertexAttributeCount!=8 || m.subMeshCount!=1 ||
           m.GetVertexAttributeDimension(VertexAttribute.Position)!=3 ||
           m.GetVertexAttributeDimension(VertexAttribute.Normal)!=3 ||
           m.GetVertexAttributeDimension(VertexAttribute.Tangent)!=4 ||
           m.GetVertexAttributeDimension(VertexAttribute.TexCoord0)!=2 ||
           m.GetVertexAttributeDimension(VertexAttribute.TexCoord1)!=2 ||
           m.GetVertexAttributeDimension(VertexAttribute.TexCoord2)!=2 ||
           m.GetVertexAttributeDimension(VertexAttribute.BlendWeight)!=4 ||
           m.GetVertexAttributeDimension(VertexAttribute.BlendIndices)!=4) return false;
        var sizes=m.GetBonesPerVertex();
        for(int i=0;i<sizes.Length;i++) if(sizes[i]>4)return false;
        return sizes.Length==m.vertexCount;
    }

    internal static Mesh Make(Mesh source,int[] faces){
        if(faces.Length==0 || !Supported(source)){
            var full=Object.Instantiate(source);
            full.SetTriangles(faces,0,false);
            return full;
        }

        int size=source.vertexCount;
        var map=new int[size];
        foreach(int index in faces)map[index]=1;
        int count=0;
        for(int i=0;i<size;i++)if(map[i]!=0)map[i]=++count;
        var elements=new int[faces.Length];
        for(int i=0;i<faces.Length;i++)elements[i]=map[faces[i]]-1;

        void Gather<T>(T[] from,T[] to){
            for(int i=0;i<size;i++)if(map[i]!=0)to[map[i]-1]=from[i];
        }
        T[] Cut<T>(T[] full){
            var values=new T[count];
            Gather(full,values);
            return values;
        }
        var mesh=new Mesh {
            indexFormat=source.indexFormat,
            vertices=Cut(source.vertices), normals=Cut(source.normals), tangents=Cut(source.tangents),
            uv=Cut(source.uv), uv2=Cut(source.uv2), uv3=Cut(source.uv3)
        };
        mesh.SetBindposes(source.GetBindposes());
        mesh.boneWeights=Cut(source.boneWeights);
        mesh.SetTriangles(elements,0,false);
        mesh.bounds=source.bounds;

        var v=new Vector3[size];var n=new Vector3[size];var t=new Vector3[size];
        var dv=new Vector3[count];var dn=new Vector3[count];var dt=new Vector3[count];
        for(int shape=0;shape<source.blendShapeCount;shape++){
            string name=source.GetBlendShapeName(shape);
            for(int frame=0;frame<source.GetBlendShapeFrameCount(shape);frame++){
                source.GetBlendShapeFrameVertices(shape,frame,v,n,t);
                Gather(v,dv);Gather(n,dn);Gather(t,dt);
                mesh.AddBlendShapeFrame(name,source.GetBlendShapeFrameWeight(shape,frame),dv,dn,dt);
            }
        }
        return mesh;
    }
}
}
