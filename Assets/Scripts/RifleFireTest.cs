using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool rifleTest=HasFlag("-rifleFireTest") && !HasFlag("-rifleFireDrill");
        float passTime;

        // Normal pilot, guns and controls. Only change the fleet's starting point.
        void ClosePass()
        {
            ref var lead=ref Range.Brigs[1];
            lead.Position=new Vector2(16,-43);
            lead.Heading=180;
            lead.TurnRate=0;
            Range.LineUp();
            command.Yaw=65;
            pitch=0;
        }

        IEnumerator MovingPassTest()
        {
            helmTest=true;
            float deadline=Time.time+12;
            while(Time.time<deadline)
            {
                yield return null;
                int count=0;
                foreach(var hand in Range.Watch[3]) if(hand.FiredAt>0) count++;
                if(count==0) continue;
                Verify(count>=2,"middle ship opened with a volley");
                Debug.Log($"Moving pass test passed, {count} rifles at {sailing.Ship.Seconds:F2}s, HP {LocalHealth.HP}");
                if(view)
                {
                    yield return new WaitForSeconds(.15f);
                    yield return new WaitForEndOfFrame();
                    view.Capture("PassingVolley");
                }
                Application.Quit();
                yield break;
            }
            Verify(false,"moving patrol fired at the player");
        }

        // Keep the middle brig alongside for the automated test. Suppress cannon
        // fire here so the only possible damage to either client is musket fire.
        void StageLine(float dt)
        {
            if(crew.Count>=(solo ? 1 : 2)) passTime+=dt;
            ref var lead=ref Range.Brigs[1];
            lead.Position=sailing.Ship.Position+new Vector2(passTime<2 ? -20.5f : -17,58);
            lead.Heading=lead.TurnRate=lead.Speed=0;
            lead.SampleTime=sailing.Ship.Seconds;
            Range.LineUp();
        }

        void CheckLine()
        {
            const float dt=.02f;
            var player=crew[LocalId];
            var eye=player.Pose.Feet+Vector3.up*1.28f+Vector3.right*1.5f;
            void Strike(Vector3 direction)
            {
                FireFromWatch(AuthorityFrame,1,-1,eye,direction,true);
                StepBullets(AuthorityFrame,dt);
            }
            Strike(Vector3.forward);
            Verify(player.Health.HP==100,"miss");
            Strike(Vector3.left);
            Verify(player.Health.HP==75 && !player.Health.Disabled,"musket hit without cannon stun");
            for(int n=0;n<3;n++) Strike(Vector3.left);
            Verify(player.Health.Dead,"four hits");
            bullets.Clear();
            Recover(LocalId,player,CharacterHealth.RespawnSeconds);
            Verify(player.Health.Dead,"musket casualty waits for rum");
            Respawn(LocalId,player);
            var ship=new Sailing.State { Position=new Vector2(0,200), Seconds=1 };
            Range.Step(ref ship,dt,Enemy);
            Verify(Range.Engaged,"spotted at close range");
            for(int b=1;b<PatrolBrig.Count;b+=2)
            {
                var line=Range.Lines[b];
                var watch=Range.Watch[b];
                int half=(watch.Length-line.First+1)/2;
                for(int i=0;i<half-1;i++) line.Sights[line.First+i].Ready=true;
                Verify(!line.Order(watch),"hold below half "+b);
                line.Sights[line.First+half-1].Ready=true;
                Verify(line.Order(watch),"fire at half "+b);
                line.StandDown(false);
                line.Sights[line.First].Ready=true;
                Verify(line.Order(watch),"independent fire "+b);
                line.StandDown(true);
                if(half>1)
                {
                    watch[^1].Health.Damage(100);
                    for(int i=0;i<half-1;i++) line.Sights[line.First+i].Ready=true;
                    Verify(line.Order(watch),"only survivors count "+b);
                    watch[^1].Health=default;
                    line.StandDown(true);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    Range.Brigs[b].Position=ship.Position-Vector2.right*side*18;
                    Range.Brigs[b].Heading=0;
                    for(int frame=0;frame<380;frame++)
                    {
                        ship.Seconds+=dt;
                        Range.StepWatch(b,ship,dt,Enemy);
                    }
                    for(int i=2;i<watch.Length;i++)
                    {
                        var hand=watch[i];
                        Verify(hand.Feet.x*side>0 && hand.Action==(i<line.First ? TaskAtSea.Gun : TaskAtSea.Aim),
                            $"ship {b} side {side} hand {i} out of line at {hand.Feet:F2}");
                    }
                }
            }

            // Put one rifleman abeam, without the other two ships in his lane.
            // Crossing the exact range boundary still requires an exposed target.
            ref var lead=ref Range.Brigs[1];
            lead.Position=new Vector2(-20.01f,0);
            lead.Heading=lead.TurnRate=lead.Speed=0;
            Range.LineUp();
            var sea=new Ocean.Frame(new Sailing.State { Seconds=1 });
            for(int n=0;n<85;n++)
            {
                Range.StepWatch(1,default,dt,Enemy);
                StepRifles(sea,dt);
            }
            Verify(Range.Watch[1][^1].FiredAt==0,"beyond 20 metres");
            lead.Position=new Vector2(-20,0);
            player.Pose.Feet=Vector3.up*DeckLayout.Hold;
            for(int n=0;n<85;n++) StepRifles(sea,dt);
            Verify(Range.Watch[1][^1].FiredAt==0,"player below deck");
            player.Pose.Feet=new Vector3(-1.5f,0,.75f);
            for(int n=0;n<74;n++) StepRifles(sea,dt);
            Verify(Range.Watch[1][^1].FiredAt==0,"hold aim for the full warning");
            player.Pose.Feet=Vector3.up*DeckLayout.Hold;
            StepRifles(sea,dt);
            player.Pose.Feet=new Vector3(-1.5f,0,.75f);
            for(int n=0;n<74;n++) StepRifles(sea,dt);
            Verify(Range.Watch[1][^1].FiredAt==0,"cover interrupted the volley");
            StepRifles(sea,dt);
            Verify(Range.Watch[1][^1].FiredAt==1,"exposed at exactly 20 metres");
            bullets.Clear();
            Respawn(LocalId,player);
            Range.Reset();
        }

        // Stay with one member of the opening volley through the whole
        // twelve seconds. The test clock drives frames, never the poses.
        IEnumerator ReloadStudy(GunView guns,bool film)
        {
            const int ship=3;
            var hands=Range.Watch[ship];
            int slot=hands.Length-2;
            int frame=0,sample=0;
            float fired=0,start=0,worst=0,stroke=0,support=0;
            bool paper=false,rolling=false;
            bool portrait=HasFlag("-marineStudy"),ready=false;
            float[] seconds={.065f,.4f,1.69f,2.25f,3.02f,4.2f,4.98f,6.5f,7.14f,7.5f,7.9f,8.82f,9.8f,10.5f,11.3f,12.18f};
            var end=new WaitForEndOfFrame();
            // The portrait camera puts the listener beside three firing locks.
            float volume=AudioListener.volume;
            if(film && portrait) AudioListener.volume=volume*.62f;
            var mix=film ? new CannonPlaytest.Mix() : null;
            while(Time.time<joinedAt+35)
            {
                yield return null;
                if(fired==0)
                {
                    int steady=0;
                    foreach(var sight in Range.Lines[ship].Sights)
                        if(sight.Held>RifleLine.OpeningAim-(portrait ? 1.15f : .9f)) steady++;
                    rolling|=steady>=2;
                    foreach(var hand in hands)
                        if(hand.FiredAt>0) fired=hand.FiredAt;
                    if(fired>0)
                    {
                        start=Time.time;
                        if(hands[slot].FiredAt==0) slot=System.Array.FindIndex(hands,h=>h.FiredAt>0);
                    }
                }
                // Set the camera before the smoke billboards and audio listener update.
                var pose=Range.Brigs[ship].At(Sea.Time);
                Vector3 Deck(Vector3 p)=>Sea.ToDeck(pose.position+pose.rotation*(hands[slot].Feet+p));
                var eye=Deck(new Vector3(1.04f,1.94f,2.76f));
                var target=Deck(new Vector3(.48f,1.24f,0));
                float fov=48;
                if(portrait)
                {
                    // Follow the working hand up the barrel, widening for the long stroke.
                    float elapsed=fired==0 ? 0 : Time.time-start;
                    float Beat(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,elapsed));
                    float low=Beat(.23f,1.15f)-Beat(3.67f,4.66f);
                    float high=Beat(3.53f,5.87f)-Beat(10.55f,12.05f);
                    float wide=Beat(5.5f,6.38f)-Beat(10.48f,11.17f);
                    // Cut across the rail on the lift. From the lock side the
                    // raised elbow hides the entire ramrod behind the foremast.
                    if(elapsed>=3.87f && elapsed<11.24f)
                    {
                        eye=Deck(new Vector3(.335f+.27f*high,1.73f+.24f*wide,2.08f+.35f*wide));
                        target=Deck(new Vector3(.19f,1.347f+.38f*wide,0));
                        fov=32+9*wide;
                    }
                    else
                    {
                        eye=Deck(new Vector3(1.045f+.49f*low,1.57f+.14f*low,-1.68f));
                        target=Deck(new Vector3(.29f-.124f*low,1.388f-.144f*low,0));
                        fov=32+8*low;
                    }
                }
                var sky=Quaternion.Inverse(Sea.Rotation)*pose.rotation*Vector3.up;
                eyes.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,sky));
                eyes.fieldOfView=fov;
                yield return end;
                mix?.Render(rolling || fired>0);
                if(film && (rolling || fired>0)) view.Capture("Reload"+(frame++).ToString("D3"));
                if(portrait && rolling && fired==0 && !ready) { view.Capture("Ready"); ready=true; }
                if(fired==0) continue;
                var model=guns.WatchModel(ship,slot);
                float t=model.ReloadPhase;
                paper|=model.HasPacket;
                support=Mathf.Max(support,model.SupportGap);
                if(t>=ReloadBeat.Draw && t<=ReloadBeat.Stowed)
                {
                    worst=Mathf.Max(worst,model.RodGap);
                    stroke=Mathf.Max(stroke,model.RodTravel);
                }
                float age=Time.time-start;
                if(sample<seconds.Length && age>=seconds[sample])
                {
                    view.Capture("Step"+sample.ToString("D2"));
                    sample++;
                }
                if(!film) frame++;
                if(age>=12.33f) break;
            }
            mix?.Dispose();
            if(film && portrait) AudioListener.volume=volume;
            Time.captureFramerate=0;
            Debug.Log($"Reload study frames {frame} travel {stroke:F3} m grip gap {worst*1000:F1} mm support {support*1000:F1} mm");
            var man=guns.WatchModel(ship,slot);
            Verify(paper && !man.HasPacket && stroke>.8f && man.RodTravel<.002f,"cartridge used and rammer stowed");
            Verify(worst<.015f && support<.015f,"rifleman holds the stock and rod");
            Debug.Log("Reload study passed");
            Application.Quit();
        }

        IEnumerator RifleFireTest()
        {
            helmTest=true;
            if(solo) CheckLine();
            command.Yaw=-90;
            pitch=0;
            var guns=GetComponent<GunView>();
            if(view) guns.HideSightForCapture();
            if(solo && view && HasFlag("-reloadStudy"))
            {
                Time.captureFramerate=30;
                yield return ReloadStudy(guns,HasFlag("-filmReload"));
                yield break;
            }
            var frame=view ? new WaitForEndOfFrame() : null;
            float deadline=Time.time+55,first=0,aimSince=0;
            bool photo=false,smoke=false,second=false;
            while(Time.time<deadline)
            {
                yield return frame;
                var hands=Range.Watch[3];
                var brig=Range.Brigs[3];
                var pose=brig.At(Sea.Time);
                void Photo(string name,Vector3 at,Vector3 to,float angle) =>
                    FleetPhoto(name,pose.position+pose.rotation*at,pose.position+pose.rotation*to,angle);
                // StageLine starts outside firing range. Measure the actual
                // shouldered pose after the rifleman has settled on target.
                bool aiming=hands[^3].Action==TaskAtSea.Aim && hands[^3].FiredAt==0 &&
                    (brig.Position-sailing.Ship.Position).magnitude<=RifleLine.RangeMetres;
                if(!aiming) aimSince=0;
                else if(aimSince==0) aimSince=Sea.Time;
                if(!photo && view && aiming && Sea.Time-aimSince>=.6f)
                {
                    photo=true;
                    var feet=hands[^3].Feet;
                    Photo("Line",new(8,3.5f,2.6f),new(2,1,-1.92f),64);
                    Photo("Aim",feet+new Vector3(1.42f,1.61f,-2.2f),feet+new Vector3(.52f,1.26f,0),41);
                    Photo("Grip",feet+new Vector3(1.12f,1.61f,2.2f),feet+new Vector3(.52f,1.26f,0),43);
                    view.Capture("FromDeck");
                    var sentry=guns.WatchModel(3,hands.Length-3);
                    float gap=ReadyMusketGap(sentry);
                    Debug.Log($"Rifle aim grip {gap*1000:F2} mm, trigger {sentry.TriggerGap*1000:F2} mm");
                    Verify(gap<.015f && sentry.TriggerGap<.002f,"grip while aiming");
                }
                // A client can receive the opening volley and a later shot in
                // one snapshot. Roster order does not tell us who fired first.
                if(first==0)
                    foreach(var hand in hands)
                        if(hand.FiredAt>0 && (first==0 || hand.FiredAt<first)) first=hand.FiredAt;
                if(first==0) continue;
                int count=0;
                foreach(var hand in hands)
                {
                    if(hand.FiredAt<=0) continue;
                    Verify(hand.Role==PatrolRange.WatchRole.Rifleman,"only riflemen fire");
                    if(hand.FiredAt==first) count++;
                    if(hand.FiredAt>first+MusketReload) second=true;
                }
                if(!smoke)
                {
                    Verify(!view || photo,"inspected grip before opening volley");
                    Debug.Log($"Rifle shot times {hands[^3].FiredAt:F2}, {hands[^2].FiredAt:F2}, {hands[^1].FiredAt:F2}");
                    Verify(count>=2 && (!solo || passTime>=2+RifleLine.OpeningAim-.03f),
                        "simultaneous opening volley at close range");
                    Debug.Log($"Opening volley {count} at {first:F2}s, player {LocalId} HP {LocalHealth.HP}");
                    smoke=true;
                    if(view)
                    {
                        yield return new WaitForSeconds(.115f);
                        yield return frame;
                        Photo("Volley",new(9,3.42f,2.2f),new(2,1,-2),56);
                        view.Capture("VolleyDeck");
                        yield return new WaitForSeconds(1);
                        yield return frame;
                        Photo("Reload",new(8,3,-6),new(2,1,-2),57);
                    }
                }
                if(!second) continue;
                Verify(LocalHealth.HP%25==0,"25 damage per bullet");
                for(int j=0;j<6;j+=2)
                    foreach(var hand in Range.Watch[j]) Verify(hand.FiredAt==0,"moored watch quiet");
                Debug.Log($"Rifle fire test passed on {LocalId}, HP {LocalHealth.HP}");
                Application.Quit();
                yield break;
            }
            Verify(false,"opening and repeat fire "+first);
        }
    }
}
