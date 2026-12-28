using System.Collections.Generic;
using System.Linq;
using PG.CrewBases1710;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // Deck movement, tools and gun IK finish first. The twelve 02U helpers run at 10000.
    [DefaultExecutionOrder(9900)]
    internal sealed class JackalRig : MonoBehaviour
    {
        static GameObject source;
        CrewWardrobe clothes;
        PistolSling sling;

        internal void ShowStrap(ushort visible)
        {
            if (!sling && (visible&7)!=0) sling=PistolSling.Attach(clothes);
            if (sling) sling.Apply(visible);
        }
        readonly List<(Transform from,Transform to,Quaternion offset)> joints=new();
        Transform hips,driverHips;

        // Firearms keep the full skinned arm and fingers. Only the cutlass
        // supplies the entire forearm and meets the character at the elbow.
        sealed class Sleeve
        {
            internal Transform upper,fore,hand;
            internal Transform watchFrame;
            internal float side;
            internal PlayerHand fingers;
            internal HandHold hold;
            internal Quaternion foreInHand;
            internal Vector3 target,restFore,restHand;
            internal bool active,blade;
            internal void Restore()
            {
                fore.localPosition=restFore;
                hand.localPosition=restHand;
                upper.localScale=fore.localScale=hand.localScale=Vector3.one;
            }
            internal void Join()
            {
                if(!active || blade) fingers.Relax();
                if(!active) return;
                var start=upper.position;
                var reach=target-start;
                float d=reach.magnitude;
                if(d<.001f) return;
                float a=Vector3.Distance(start,fore.position);
                float b=Vector3.Distance(fore.position,hand.position);
                if(blade)
                {
                    upper.rotation=Quaternion.FromToRotation(fore.position-start,reach)*upper.rotation;
                    upper.localScale=new Vector3(1,d/a,1);
                    fore.position=target;
                    fore.localScale=Vector3.one*.0001f;
                    return;
                }
                // Use the animated elbow as the bend plane, including during reloads.
                Vector3 axis=reach/d;
                var pole=Vector3.ProjectOnPlane(fore.position-start,axis).normalized;
                if(watchFrame)
                {
                    // The original deck motion can still be at port arms when
                    // the ramrod crosses the face. Keep the elbow outside the coat.
                    var outboard=watchFrame.right*side-.88f*watchFrame.up-.48f*watchFrame.forward;
                    var open=Vector3.ProjectOnPlane(outboard,axis);
                    if(open.sqrMagnitude>.02f) pole=open.normalized;
                }
                if(pole.sqrMagnitude<.5f) pole=Vector3.ProjectOnPlane(-upper.root.up,axis).normalized;
                float scale=Mathf.Max(1,d/(a+b));
                a*=scale;b*=scale;
                float along=Mathf.Clamp((a*a-b*b+d*d)/(2*d),-a,a);
                var elbow=start+along*axis+Mathf.Sqrt(Mathf.Max(0,a*a-along*along))*pole;
                upper.rotation=Quaternion.FromToRotation(fore.position-start,elbow-start)*upper.rotation;
                // Share pronation over the arm. Applying the whole turn at
                // the elbow can collapse the skin when the palm faces up.
                var lower=target-elbow;
                var neutral=Quaternion.FromToRotation(hand.position-fore.position,lower)*fore.rotation;
                var aligned=Quaternion.FromToRotation(hold.turn*Vector3.up,lower)*hold.turn*foreInHand;
                var twist=Vector3.SignedAngle(neutral*Vector3.forward,aligned*Vector3.forward,lower);
                // Fade the shared turn near a full inversion so crossing the
                // signed-angle boundary cannot snap the sleeve by 115 degrees.
                twist*=Mathf.SmoothStep(1,0,Mathf.InverseLerp(125,180,Mathf.Abs(twist)));
                upper.rotation=Quaternion.AngleAxis(.32f*twist,elbow-start)*upper.rotation;
                // Slide the joints for overreach. Never stretch gripping fingers.
                // Keep the lining on the forearm when the palm turns over.
                // Limit cloth twist without limiting the wrist or its fingers.
                var roll=watchFrame ? Quaternion.AngleAxis(.61f*twist,lower)*neutral :
                    Quaternion.AngleAxis(-.27f*twist,lower)*aligned;
                fore.SetPositionAndRotation(elbow,roll);
                hand.SetPositionAndRotation(target,hold.turn);
                fingers.Close(hold);
            }
        }
        readonly Sleeve[] sleeves=new Sleeve[2];
        internal void JoinWeapon(bool right,Vector3 target,bool sword,HandHold hold)
        {
            var sleeve=sleeves[right ? 0 : 1];
            sleeve.target=target;
            sleeve.hold=hold;
            sleeve.active=true;
            sleeve.blade=sword;
        }
        internal void FreeArm(bool right) => sleeves[right ? 0 : 1].active=false;
        internal bool Joined(bool right)
        {
            var s=sleeves[right ? 0 : 1];
            return s.active && (s.blade ? s.fore.localScale.y<.001f : s.hand.localScale==Vector3.one) &&
                Vector3.Distance((s.blade ? s.fore : s.hand).position,s.target)<.002f;
        }
        Vector3 hipOffset;
        internal ulong Attire { get; private set; }
        internal int Face { get; private set; }=-1;
        internal CrewWardrobe Clothes => clothes;
        internal Dictionary<string,SkinnedMeshRenderer> Parts {get;private set;}
        Dictionary<string,CrewWardrobe.Piece> items;
        Dictionary<string,CrewWardrobe.Look> looks;
        readonly List<string> worn=new();

        static GameObject Template => source ? source : source=Resources.Load<GameObject>("Wardrobe/CrewBases1710");
        internal static Texture HandSkin(int face) =>
            Template.GetComponent<CrewWardrobe>().portraits[face].GetTexture("_BaseMap");

        static GameObject fleetTemplate;
        static JackalRig Spawn(bool patrol=false)
        {
            if(patrol && !fleetTemplate) fleetTemplate=Resources.Load<GameObject>("EnemyCrew");
            var go=Instantiate(patrol ? fleetTemplate : Template);
            var rig=go.AddComponent<JackalRig>();
            var w=rig.clothes=go.GetComponent<CrewWardrobe>();
            rig.Parts=go.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r=>r.name);
            rig.items=w.Library.items.ToDictionary(x=>x.id);
            rig.looks=w.Library.looks.ToDictionary(x=>x.id);
            return rig;
        }

        internal static JackalRig Create(SkinnedMeshRenderer driver,Transform parent,bool patrol=false)
        {
            var rig=Spawn(patrol);
            rig.transform.SetParent(parent,false);
            rig.Bind(driver);
            if(patrol)
                for(int i=0;i<rig.sleeves.Length;i++)
                {
                    rig.sleeves[i].watchFrame=parent;
                    rig.sleeves[i].side=i==0 ? 1 : -1;
                }
            return rig;
        }

        internal void Wear(ulong suit,int face)
        {
            if(Attire==suit && Face==face) return;
            if(face!=Face) clothes.SelectIdentity(clothes.Library.identities[face].id);
            Face=face;
            Attire=suit;
            worn.Clear();
            for(int i=0;i<4;i++)
            {
                int style=(int)(suit>>(4*i))&15;
                if(style==0) continue;
                var look=looks[WardrobeItems.Looks[style]];
                foreach(string id in look.items)
                    if(items[id].bundle==17+i) worn.Add(id);
            }
            for(int i=0;i<Inventory.AccessoryCount;i++)
            {
                string item=WardrobeItems.Piece((Item)(byte)(suit>>(16+8*i)));
                if(item!=null) worn.Add(item);
            }
            clothes.Replace(worn,clothes.Character.female?1:0);
        }

        void Bind(SkinnedMeshRenderer old)
        {
            var src=old.bones.ToDictionary(t=>t.name);
            var dst=clothes.Surface.bones.ToDictionary(t=>t.name);
            void Track(string a,string b,string childA=null,string childB=null)
            {
                var from=src[a];var to=dst[b];
                var align=childA==null ? Quaternion.identity :
                    Quaternion.FromToRotation(dst[childB].position-to.position,src[childA].position-from.position);
                joints.Add((from,to,Quaternion.Inverse(from.rotation)*align*to.rotation));
            }
            hips=dst["Hips"];driverHips=src["Hips"];
            hipOffset=hips.localPosition-hips.parent.InverseTransformPoint(driverHips.position);
            Track("Hips","Hips");
            Track("Chest","Spine");
            Track("Neck","Neck");
            // Determine sides spatially. The reference FBX and 02U label their arms differently.
            foreach(var arm in new[]{"L","R"})
            {
                string side=Vector3.Dot(src["Arm"+arm].position-driverHips.position,
                    dst["LeftUpperArm"].position-dst["RightUpperArm"].position)>0 ? "Left" : "Right";
                Track("Arm"+arm,side+"UpperArm","Fore"+arm,side+"LowerArm");
                Track("Fore"+arm,side+"LowerArm","Hand"+arm,side+"Hand");
                // Keep the hand's longitudinal axis in line with the forearm.
                var hand=dst[side+"Hand"];
                var align=Quaternion.FromToRotation(hand.position-dst[side+"LowerArm"].position,
                    src["Hand"+arm].position-src["Fore"+arm].position);
                var fore=dst[side+"LowerArm"];
                sleeves[arm=="L" ? 0 : 1]=new Sleeve {upper=dst[side+"UpperArm"],fore=fore,hand=hand,
                    fingers=new PlayerHand(dst,side),foreInHand=Quaternion.Inverse(hand.rotation)*fore.rotation,
                    restFore=fore.localPosition,restHand=hand.localPosition};
                var wrist=src["Hand"+arm];
                joints.Add((wrist,hand,Quaternion.Inverse(wrist.rotation)*align*hand.rotation));
                Track("Leg"+arm,side+"UpperLeg","Shin"+arm,side+"LowerLeg");
                Track("Shin"+arm,side+"LowerLeg","Shoe"+arm,side+"Foot");
                Track("Shoe"+arm,side+"Foot");
            }
        }

        int resolvedFrame=-1;
        void LateUpdate()
        {
            if(resolvedFrame!=Time.frameCount) Resolve();
        }

        // A watch reactivated in GunView.LateUpdate can miss Unity's current
        // callback list. Apply its complete pose before the first camera draw.
        internal void Resolve()
        {
            if(!driverHips) return;
            resolvedFrame=Time.frameCount;
            foreach(var sleeve in sleeves) sleeve.Restore();
            hips.localPosition=hips.parent.InverseTransformPoint(driverHips.position)+hipOffset;
            foreach(var link in joints)
                link.to.rotation=link.from.rotation*link.offset;
            foreach(var sleeve in sleeves) sleeve.Join();
        }

        internal float ContactError(bool right)
        {
            var s=sleeves[right ? 0 : 1];
            return s.active ? Vector3.Distance(s.hand.position,s.target) : 0;
        }
        internal Vector3 PalmAt(bool right) => sleeves[right ? 0 : 1].hand.position;

        // Keep separate baked meshes for simultaneous ship inspection draws.
        // A second figure can be rendered in the same command buffer as the first.
        static JackalRig mannequin;
        static readonly Dictionary<int,JackalPortrait> portraits=new();
        sealed class JackalPortrait
        {
            internal ulong Attire=ulong.MaxValue;
            internal int Capacity=-1;
            internal readonly List<(Mesh mesh,Texture texture,Color tint)> parts=new();
        }

        internal static void Inspect(ulong attire,int face,Matrix4x4 model,CommandBuffer draw,
            Material shader,MaterialPropertyBlock props,ushort strap=0)
        {
            if(!mannequin)
            {
                mannequin=Spawn();
                mannequin.gameObject.name="Wardrobe inspection";
                var bones=mannequin.clothes.Surface.bones.ToDictionary(b=>b.name);
                foreach(string side in new[]{"Left","Right"})
                {
                    var arm=bones[side+"UpperArm"];
                    var fore=bones[side+"LowerArm"];
                    float sign=Mathf.Sign(arm.position.x);
                    arm.rotation=Quaternion.FromToRotation(fore.position-arm.position,
                        new Vector3(.29f*sign,-1,0))*arm.rotation;
                    fore.rotation=Quaternion.AngleAxis(-9,Vector3.right)*fore.rotation;
                }
                mannequin.gameObject.SetActive(false);
            }
            if(!portraits.TryGetValue(face,out var portrait)) portraits.Add(face,portrait=new JackalPortrait());
            // Cache the clothes and leather by cut. The weapons are drawn separately
            // so drawing or changing a pistol doesn't rebake every garment.
            int count=strap&7;
            mannequin.gameObject.SetActive(true);
            mannequin.Wear(attire,face);
            mannequin.ShowStrap(strap);
            if(portrait.Attire!=attire || portrait.Capacity!=count)
            {
                foreach(var part in portrait.parts) Destroy(part.mesh);
                portrait.parts.Clear();
                void Bake(SkinnedMeshRenderer r)
                {
                    if(!r.enabled || r.forceRenderingOff) return;
                    var mesh=new Mesh {name="Wardrobe preview "+r.name,hideFlags=HideFlags.DontSave};
                    r.BakeMesh(mesh,false);
                    // BakeMesh(false) yields metres. These FBX renderers have a 100x unit conversion.
                    var matrix=Matrix4x4.TRS(r.transform.position,r.transform.rotation,Vector3.one);
                    var points=mesh.vertices;var normals=mesh.normals;
                    for(int i=0;i<points.Length;i++)
                    {
                        points[i]=matrix.MultiplyPoint3x4(points[i]);
                        normals[i]=matrix.MultiplyVector(normals[i]);
                    }
                    mesh.vertices=points;mesh.normals=normals;
                    mesh.RecalculateBounds();
                    if(r==mannequin.clothes.Surface && (mesh.bounds.size.y<1.4f || mesh.bounds.size.y>2.1f))
                        Debug.LogError("Wardrobe portrait outside inspection scale "+mesh.bounds);
                    portrait.parts.Add((mesh,r.sharedMaterial.GetTexture("_BaseMap"),
                        r==mannequin.sling?.Leather ? r.sharedMaterial.GetColor("_BaseColor") : Color.white));
                }
                foreach(var r in mannequin.Parts.Values) Bake(r);
                if(count>0) Bake(mannequin.sling.Leather);
                portrait.Attire=attire;
                portrait.Capacity=count;
            }
            foreach(var piece in portrait.parts)
            {
                props.SetVector("_Paint",piece.tint);
                props.SetTexture("_MainTex",piece.texture);
                draw.DrawMesh(piece.mesh,model,shader,0,0,props);
            }
            props.SetVector("_Paint",Color.white);
            props.SetFloat("_Saddlery",1);
            for(int i=0;i<count;i++)
            {
                var seat=mannequin.sling.Seat(i);
                if(Inventory.Seated(strap,i)==Item.Empty) continue;
                foreach(var piece in seat.GetComponentsInChildren<MeshFilter>())
                {
                    var paint=piece.GetComponent<MeshRenderer>().sharedMaterial;
                    props.SetTexture("_MainTex",paint.GetTexture("_Grain"));
                    draw.DrawMesh(piece.sharedMesh,model*piece.transform.localToWorldMatrix,shader,0,0,props);
                }
            }
            props.SetFloat("_Saddlery",0);
            props.SetTexture("_MainTex",Texture2D.whiteTexture);
            mannequin.gameObject.SetActive(false);
        }
    }
}
