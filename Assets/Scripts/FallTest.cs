using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Opt-in only. Inspect the skinned vertices, including the long coats,
        // in both fall directions. Gameplay never reads back a mesh.
        void StudyContact()
        {
            string failure=null;
            var mesh=new Mesh();
            var verts=new System.Collections.Generic.List<Vector3>();
            for(int r=0;r<PirateModel.RigCount;r++)
            {
                var m=new PirateModel(r,transform);
                var b=m.Root.GetComponentInChildren<SkinnedMeshRenderer>();
                // Retargeted rigs disable this reference skin and animate
                // their own outfit. Stow the reference hand prop too, or a
                // hidden cannonball or bottle counts as a fingertip here.
                int free=b.sharedMesh.GetBlendShapeIndex("FreeHands");
                if(!b.enabled && free>=0) b.SetBlendShapeWeight(free,100);
                var weights=b.sharedMesh.boneWeights;
                var bones=b.bones;
                Vector3 feet=new Vector3(-.76f,0,-2.45f);
                foreach(int sign in new[] {-1,1})
                {
                    m.Follow(new WatchPose { Feet=feet,Facing=90 },0,.1f,default,true);
                    CharacterHealth h=default;
                    h.Damage(100,Vector3.right*sign);
                    float min=10;
                    string worst="";
                    float[] lows=new float[bones.Length];
                    for(int f=0;f<=48;f++)
                    {
                        m.Fall(h,feet,90,null,-1);
                        b.BakeMesh(mesh);
                        mesh.GetVertices(verts);
                        var toWorld=b.transform.localToWorldMatrix;
                        System.Array.Fill(lows,10f);
                        for(int i=0;i<verts.Count;i++)
                        {
                            float d=toWorld.MultiplyPoint3x4(verts[i]).y;
                            int k=weights[i].boneIndex0;
                            if(d<min) { min=d; worst=bones[k].name+" @"+f; }
                            lows[k]=Mathf.Min(lows[k],d);
                        }
                        h.Step(1/30f);
                    }
                    int chest=System.Array.FindIndex(bones,bone=>bone.name=="Chest");
                    var log=$"Contact {r} {sign} min={min:F3} {worst} resting chest={lows[chest]:F3}";
                    Debug.Log(log);
                    if(!m.Settled || min<=-.08f || Mathf.Abs(lows[chest])>=.065f) failure??=log;
                    // A late observer must reach the same resting pose in one frame.
                    var head=System.Array.Find(bones,bone=>bone.name=="Neck");
                    var settled=head.position;
                    m.Stand();
                    h.Step(10);
                    m.Fall(h,feet,90,null,-1);
                    Verify(m.Settled && (head.position-settled).sqrMagnitude<.00001f,"late observer");
                    m.Stand();
                }
                Destroy(m.Root.gameObject);
            }
            Destroy(mesh);
            Verify(failure==null,failure);
        }

        // One visible prop through recoil, a fall, a snapshot gap and
        // recovery. Inspect the rendered parts in the moving deck frame.
        IEnumerator StudyWeapons()
        {
            var across=new Vector3(.25f,0,Boarding.StowZ-1);
            Verify(!DeckLayout.RoomToFall(across,Vector3.forward) &&
                DeckLayout.RoomToFall(across,Vector3.forward,new Boarding{ Bridged=true }),
                "falling over the stowed plank clears when the gangway is laid");
            var feet=new Vector3(.77f,0,-2.13f);
            const float facing=143;
            CharacterHealth health=default;
            health.Damage(100,Vector3.right);
            CharacterHealth late=health;
            late.Step(3);
            PG.Enemy1710.EnemyWeapon Only(Transform root,string label,bool down=false)
            {
                var all=root.GetComponentsInChildren<PG.Enemy1710.EnemyWeapon>();
                Verify(all.Length==1,"one "+label+" on "+root.name);
                if(down)
                {
                    float low=float.PositiveInfinity;
                    foreach(var piece in all[0].parts)
                    {
                        var m=transform.worldToLocalMatrix*piece.transform.localToWorldMatrix;
                        var b=piece.sharedMesh.bounds;
                        var up=new Vector3(m.m10,m.m11,m.m12);
                        low=Mathf.Min(low,m.MultiplyPoint3x4(b.center).y-Vector3.Dot(b.extents,
                            new Vector3(Mathf.Abs(up.x),Mathf.Abs(up.y),Mathf.Abs(up.z))));
                    }
                    Verify(low>=feet.y-.001f && low<feet.y+.12f,$"{label} resting on planks {low:F3}");
                }
                return all[0];
            }
            // Wait through the outfit's bend and flex callbacks. The rig is
            // in metres after BakeMesh, before the importer unit conversion.
            var end=new WaitForEndOfFrame();
            var mesh=new Mesh();
            var points=new System.Collections.Generic.List<Vector3>();
            void Rest(PirateModel actor)
            {
                float low=float.PositiveInfinity;
                foreach(var part in actor.Wardrobe.Parts.Values)
                {
                    if(!part.enabled || !part.gameObject.activeInHierarchy || !part.sharedMesh) continue;
                    part.BakeMesh(mesh,false);
                    mesh.GetVertices(points);
                    var relative=transform.worldToLocalMatrix*
                        Matrix4x4.TRS(part.transform.position,part.transform.rotation,Vector3.one);
                    foreach(var p in points) low=Mathf.Min(low,relative.MultiplyPoint3x4(p).y);
                }
                Verify(Mathf.Abs(low-feet.y)<.05f,$"outfit on deck {actor.Root.name} {low:F3}");
            }
            var remote=view.MakeSailor(17,feet);
            var display=new FirearmView(eyes,remote,transform);
            foreach(var kind in new[]{Item.Flintlock,Item.FineMusket,Item.OfficerCutlass})
            {
                var kit=Inventory.Hire();
                int slot=Stack.IsMusket(kind) ? Inventory.Rifle : Stack.IsCutlass(kind) ? Inventory.Melee : Inventory.Pistol;
                Verify(Inventory.Move(Inventory.Parcel(new Stack(kind)),0,kit,slot),"draw "+kind);
                remote.Rig.Dress(15,0,kit.Look(slot,true),0);
                void Draw()
                {
                    remote.Show(feet,facing,default,1);
                    display.Draw(kind,false,0,0,0,Sea,false);
                }
                Draw();
                var held=Only(remote.Root,"held "+kind);
                var socket=held.transform.parent;
                var at=held.transform.localPosition;
                remote.Show(feet,facing,health,1,weapon:display);
                display.Draw(Item.Empty,false,0,0,0,Sea,false);
                remote.Show(feet,facing,late,1,weapon:display);
                yield return end;
                Rest(remote.Rig);
                Verify(remote.Rig.WeaponOnDeck && Only(remote.Root,"dropped "+kind,true)==held,"lose "+kind);
                Draw();
                Verify(!remote.Rig.WeaponOnDeck && Only(remote.Root,"recovered "+kind)==held &&
                    held.transform.parent==socket && Vector3.Distance(at,held.transform.localPosition)<.0001f,
                    "recover "+kind+" in original grip");
            }
            display.Dispose();
            Destroy(remote.Root.gameObject);

            foreach(var role in new[]{PatrolRange.WatchRole.Rifleman,PatrolRange.WatchRole.Shipwright,
                PatrolRange.WatchRole.Gunner,PatrolRange.WatchRole.Captain})
            {
                var m=new PirateModel(PirateModel.British(role),transform,13,duty:role,shipTier:7);
                bool rifle=role==PatrolRange.WatchRole.Rifleman, gun=role==PatrolRange.WatchRole.Gunner;
                var pose=new WatchPose{Feet=feet,Facing=facing,Action=rifle || gun ? TaskAtSea.Aim : TaskAtSea.Fence};
                var kind=rifle ? Item.OfficerMusket : gun ? Item.Flintlock : Item.Cutlass;
                void Draw() => m.Follow(pose,3,.3f,default,true,weapon:kind);
                Draw();
                var held=Only(m.Root,"drawn "+role);
                m.Fall(health,feet,facing,null,-1);
                m.Fall(late,feet,facing,null,-1);
                yield return end;
                Rest(m);
                Verify(m.WeaponOnDeck && Only(m.Root,"fallen "+role,true)==held,"drop "+role);
                Draw();
                Verify(!m.WeaponOnDeck && Only(m.Root,"armed "+role)==held,"returned "+role);
                Destroy(m.Root.gameObject);
            }
            Destroy(mesh);
            Debug.Log("Seven weapon releases and recoveries passed");
        }

        // One sound per transition, even when two frames share a snapshot.
        void CheckReactionSounds()
        {
            CharacterHealth status=default;
            SailorAudio.Track track=default;
            SailorAudio.Cue Read() => track.Advance(status,.58f,.85f);
            Verify(Read()==SailorAudio.Cue.None,"quiet first observation");
            status.Damage(50);
            Verify(Read()==SailorAudio.Cue.Hurt && Read()==SailorAudio.Cue.None,"one grunt per wound");
            status.Damage(50);
            Verify(Read()==SailorAudio.Cue.LastBreath && Read()==SailorAudio.Cue.None,"one fatal reaction");
            status.Step(.57f);
            Verify(Read()==SailorAudio.Cue.FirstContact && Read()==SailorAudio.Cue.None,"first contact once");
            status.Step(.25f);
            Verify(Read()==SailorAudio.Cue.Weight && Read()==SailorAudio.Cue.None,"weight once");
            status.Step(3);
            track=default;
            Verify(Read()==SailorAudio.Cue.None && Read()==SailorAudio.Cue.None,"quiet late join");
            status=default;
            Verify(Read()==SailorAudio.Cue.None,"quiet respawn");
            status.CannonHit(Vector3.left);
            Verify(Read()==SailorAudio.Cue.Hurt,"cannon survivor");
            status.CannonHit(Vector3.right);
            status.Step(2);
            Verify(Read()==SailorAudio.Cue.None,"skip missed fall after a snapshot gap");
        }

        // Capture the same wound without the pistol masking the falloff.
        // First straight ahead, then to starboard, then on the port brig.
        IEnumerator ListenAcrossWater()
        {
            var target=Range.Practice;
            var feet=target[0].Feet;
            crew[LocalId].Pose.Feet=feet-Vector3.forward*2.22f;
            command.Yaw=pitch=0;
            int heard=0;
            float previous=0;
            Reactions.OnPlay=(cue,metres)=>
            {
                Verify(cue==SailorAudio.Cue.Hurt && metres>previous+1,"successively farther hits");
                Debug.Log($"Wound at {metres:F1} m");
                previous=metres;
                heard++;
            };
            Time.captureFramerate=30;
            using var mix=new CannonPlaytest.Mix("Distance");
            for(int frame=0;frame<150;frame++)
            {
                if(frame==40)
                {
                    target[0].Health=default;
                    target[0].Feet=feet+Vector3.forward*4;
                    command.Yaw=-38;
                }
                if(frame==12 || frame==57) target[0].Health.Damage(50);
                if(frame==85) command.Yaw=0;
                if(frame==102) HitWatch(0,2);
                yield return new WaitForEndOfFrame();
                mix.Render();
            }
            Reactions.OnPlay=null;
            Time.captureFramerate=0;
            Verify(heard==3 && previous>15,"hear both deck hits and one across the water");
        }

        IEnumerator FallTest()
        {
            CheckReactionSounds();
            helmTest=true;
            float limit=Time.realtimeSinceStartup+45;
            while((Bag==null || !crew.ContainsKey(LocalId)) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(Bag!=null && crew.ContainsKey(LocalId),"joined the fall drill");
            var me=crew[LocalId];
            var practice=Range.Practice;
            var feet=practice[0].Feet;
            me.Pose.Feet=feet-Vector3.forward*2.22f;
            Equip(Inventory.BaseKeys);
            command.Yaw=0;
            pitch=10;
            yield return new WaitForSeconds(.7f);
            Time.captureFramerate=30;
            bool film=HasFlag("-allFrames");
            bool side=HasFlag("-sideView");
            var mix=view && HasFlag("-soundMix") ? new CannonPlaytest.Mix("Sailors") : null;
            int heard=0;
            if(view) Reactions.OnPlay=(cue,distance)=>
            {
                Verify((int)cue==++heard,"unexpected or repeated sound "+cue);
                Debug.Log($"Sailor sound {cue} at {distance:F1} m, fall age {practice[0].Health.FallenFor:F3}");
            };
            for(int frame=0;frame<210;frame++)
            {
                if(frame==25)
                {
                    RequestFirearm(FirearmAction.Fire);
                    yield return new WaitForFixedUpdate();
                    Verify(practice[0].Health.HP==50 && practice[0].Reaction.Cause==CrewReaction.Sound.Wounded,
                        "first hit triggers a flinch");
                }
                if(frame==85)
                {
                    Verify(!practice[0].Reaction.Active && !practice[0].Health.Disabled,"recovered from pistol wound");
                    Equip(Inventory.BaseKeys+1);
                }
                if(frame==105)
                {
                    RequestFirearm(FirearmAction.Fire);
                    yield return new WaitForFixedUpdate();
                    Verify(practice[0].Health.Dead && me.Shots==2,"finishing hit");
                }
                if(frame>106)
                {
                    float turn=Mathf.SmoothStep(0,1,(frame-108)/34f);
                    float approach=Mathf.SmoothStep(0,1,(frame-137)/58f);
                    me.Pose.Feet=feet+new Vector3(1.1f*approach,0,-2.22f+1.84f*approach);
                    command.Yaw=6*turn-32*approach;
                    pitch=10+19*turn+23*approach;
                }
                if(view) yield return new WaitForEndOfFrame();
                else yield return null;
                mix?.Render();
                if(view && frame==43 && HasFlag("-riflemanDrill"))
                    Verify(practiceModel.Wounded && practiceModel.MusketGap<.015f,"wounded rifleman kept both grips");
                if(view && (film || frame%3==0))
                {
                    view.Capture("Fall"+frame.ToString("D3"));
                    if(side)
                    {
                        var cam=eyes.transform;
                        var pose=new UnityEngine.Pose(cam.position,cam.rotation);
                        var grip=cam.Find("Firearm grip");
                        bool drawn=grip && grip.gameObject.activeSelf;
                        if(drawn) grip.gameObject.SetActive(false);
                        float follow=Mathf.SmoothStep(0,1,(frame-109)/30f);
                        cam.position=feet+new Vector3(2.42f,1.24f,-.8f);
                        cam.LookAt(feet+new Vector3(.14f*follow,.8f-.4f*follow,.38f*follow));
                        view.Capture("Side"+frame.ToString("D3"));
                        cam.SetPositionAndRotation(pose.position,pose.rotation);
                        if(drawn) grip.gameObject.SetActive(true);
                    }
                }
            }
            mix?.Dispose();
            if(view)
            {
                Reactions.OnPlay=null;
                Verify(heard==4,"one surviving grunt, one fatal cry and two contacts");
            }
            Time.captureFramerate=0;
            Verify(!Blocked(LocalId,feet,feet) && practice[0].Health.Dead,"fallen body is passable");
            if(view) Verify(practiceModel.Settled && practiceModel.Root.gameObject.activeInHierarchy &&
                practiceModel.Wounded && !practiceModel.MusketDrawn,
                "body and wound persisted");
            StepPractice(CharacterHealth.RespawnSeconds);
            Verify(practice[0].Health.HP==100 && (!view || (!practiceModel.Settled && !practiceModel.Wounded)),
                "new sailor is upright and unmarked");
            if(view && HasFlag("-riflemanDrill")) Verify(practiceModel.MusketDrawn,"replacement rifleman armed");
            if(view && HasFlag("-poseStudy")) { StudyContact(); yield return StudyWeapons(); }
            if(view && HasFlag("-soundRange")) yield return ListenAcrossWater();
            Debug.Log("Fall test passed");
            Application.Quit();
        }
    }
}
