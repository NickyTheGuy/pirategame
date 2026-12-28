using System.Collections;
using System.Collections.Generic;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Run on a fresh graphical solo client. Mute does not disable play requests.
        IEnumerator CheckDeckSounds()
        {
            helmTest=true;
            var heard=new Dictionary<string,int>();
            int Count(string name) => heard.TryGetValue(name,out var n) ? n : 0;
            deckMix.Heard=name=>{
                heard[name]=Count(name)+1;
                if(name is not ("Aye" or "Aye2" or "Flood" or "Flood2" or "Cut" or "Whiz")) return;
                var group=name is "Cut" or "Whiz" ? VoyageMix.World : VoyageMix.Crew;
                Verify(System.Array.Exists(GetComponentsInChildren<AudioSource>(),
                    source=>source.clip && source.clip.name==name && source.outputAudioMixerGroup==group),
                    name+" mixer group");
            };
            var me=crew[LocalId];
            SetBoardingDrill();
            yield return new WaitForSeconds(.5f);
            Verify(Count("Arms")==0 && Count("Draw")==0,"silent join");
            Equip(Inventory.Melee);
            yield return new WaitForSeconds(.15f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.68f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.68f);
            Verify(Count("Cut")==2 && Count("Draw")==1,"one sweep per cut");
            Equip(Inventory.Melee);
            yield return new WaitForSeconds(.38f);
            Equip(3);
            yield return new WaitForSeconds(.45f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.74f);
            Verify(Count("Thrust")==1 && Count("Sheathe")==1,"one thrust and one stow");
            Equip(3);
            var start=LocalFeet+new Vector3(.58f,1.48f,-4);
            Verify(PassedEar(start,start+Vector3.forward*8,LocalFeet,out _) &&
                !PassedEar(start,start+Vector3.forward*3,LocalFeet,out _) &&
                !PassedEar(start+Vector3.right*3,start+Vector3.forward*8+Vector3.right*3,LocalFeet,out _),
                "a flyby needs both clearance and proximity");
            PassBy(start,start+Vector3.forward*8,LocalId);
            Verify(Count("Whiz")==0,"no near miss on a direct hit");
            PassBy(start,start+Vector3.forward*8,0);
            Verify(Count("Whiz")==1,"one flyby");
            command.Buttons=DeckLayout.Jump;
            yield return new WaitForSeconds(1.1f);
            Verify(Count("Scuff")==1 && Count("Land")==1,"jump takeoff and landing");
            GiveOrder(CrewAction.Fire,Watch.Poses[0].Recruit);
            yield return new WaitForSeconds(.2f);
            Verify(Count("Aye")+Count("Aye2")==1,"order acknowledged once");
            yield return new WaitForSeconds(2.9f);
            // Use the same simulated leak as H in a solo voyage. A swell can
            // lift that opening above the waterline before the first inflow.
            SetPracticeHits(1);
            float deadline=Time.time+8;
            while(Hull.Water<=.01f && Time.time<deadline) yield return null;
            Verify(Hull.Water>.01f,"water reaches the hold");
            yield return new WaitForSeconds(1.1f);
            Verify(Count("Flood")+Count("Flood2")==1,"water warning once");
            var chest=new Parcel{Data=new Parcel.State{Id=1,Origin=-1,Slot=-1,Place=Stowage.Loose,
                Kind=Freight.TreasureChest,Feet=LocalFeet}};
            cargo.Items.Add(chest);
            yield return null;
            int drops=Count("Drop");
            Verify(cargo.Take(chest,LocalId),"lift treasure");
            yield return null;
            cargo.Drop(chest,LocalFeet,0,true);
            yield return null;
            Verify(cargo.Take(chest,LocalId),"pick it up again");
            yield return null;
            cargo.Stow(chest);
            yield return null;
            Verify(Count("Lift")==2 && Count("Drop")==drops+1 && Count("Rack")==1 && Count("Coins")==4,
                "one rattle per movement and one rack arrival");
            var bed=new GameObject("Impact sound check").transform;
            var gun=new CannonAudio.Gun(new CannonAudio(),bed,bed);
            void CheckImpact(GunCycle.Impact surface,string expected)
            {
                var shot=new GunBattery.State{Impact=surface,Position=Sea.ToWorld(LocalFeet),Velocity=Vector3.right*80};
                gun.Impact(bed,Sea,eyes.transform.position,shot,false,0);
                Verify(gun.Striking && bed.GetChild(0).GetComponent<AudioSource>().clip.name==expected,expected);
            }
            CheckImpact(GunCycle.Impact.Canvas,"Tear");
            CheckImpact(GunCycle.Impact.Spar,"Spar");
            CheckImpact(GunCycle.Impact.Wood,"HullCrack");
            Destroy(bed.gameObject);
            deckMix.Heard=null;
            Leave();
            Verify(!Playing,"leave voyage");
            Debug.Log("Deck audio passed");
            Application.Quit(0);
        }
    }
}
