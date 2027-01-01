using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    internal sealed partial class PatrolBattery
    {
        // Deterministic muzzle placement for the health and splinter drills. The normal battery
        // tick owns flight, closest contact, damage and the network shot record.
        internal void TestShot(int gun, Ocean.Frame sea, Vector3 feet, Vector3 travel)
        {
            var ball = cycles[gun];
            var start = feet + Vector3.up*1.35f - travel.normalized*3;
            ball.Fire(sea.ToWorld(start),sea.Rotation*Quaternion.LookRotation(travel),Vector2.zero);
            ball.LaunchTime = sea.Time;
            Guns[gun].Shot++;
        }
    }
}

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool healthDrill = HasFlag("-healthTest");
        float drillTime;
        int stage;

        void HitWatch(int ship, int post)
        {
            var time = sailing.Ship.Seconds;
            var pose = Range.Brigs[ship].At(time);
            var centre = pose.position + pose.rotation*(Range.Watch[ship][post].Feet + Vector3.up*1.14f);
            Verify(Range.Sweep(centre + pose.rotation*Vector3.right*.62f,centre,time,time,out var hit) &&
                hit.Kind==GunCycle.Impact.Character && hit.Index==ship && hit.Sailor==(ulong)post,
                $"watch contact {ship}/{post} was {hit.Kind}");
            Range.Apply(hit);
        }

        void CheckBodies()
        {
            var sweep = new CharacterSweep(new Vector3(-5,1,0),Vector3.right*10,9);
            sweep.Test(2,Vector3.right);
            sweep.Test(1,Vector3.left);
            Verify(sweep.Found && sweep.Contact(UnityEngine.Pose.identity,0).Sailor==1,"nearest body");
            sweep = new CharacterSweep(new Vector3(-5,1,0),Vector3.right*10,3);
            sweep.Test(1,Vector3.zero);
            Verify(!sweep.Found,"solid cover");
            sweep = new CharacterSweep(new Vector3(0,3,0),Vector3.down*3,3);
            sweep.Test(1,Vector3.zero);
            Verify(sweep.Found,"vertical hit");
            var health = new CharacterHealth();
            health.CannonHit(Vector3.forward);
            var push = health.Step(.17f)+health.Step(.28f);
            Verify(health.HP==10 && Mathf.Abs(push.z-2)<.001f,"cannon force");
            health.Step(2.04f);
            Verify(health.Disabled,"full stun");
            health.Step(.02f);
            Verify(!health.Disabled,"release after stun");
            health.CannonHit(Vector3.right);
            Verify(health.Dead && health.Step(.5f)==Vector3.zero,"no lethal shove");
            health=default;
            health.Damage(9);
            health.CannonHit(Vector3.left);
            Verify(health.HP==1 && health.Disabled,"one point above lethal threshold");
            health=default;
            health.Damage(10);
            health.CannonHit(Vector3.left);
            Verify(health.Dead && health.Remaining==10,"exact lethal threshold");
            var m = new DeckLayout.Motion { Blocked = (a,b)=>CharacterBody.Blocks(a,b,new Vector3(0,0,-3)) };
            var feet = new Vector3(-1,0,-3);
            for (int i=0;i<30;i++) m.Step(ref feet,Vector3.right,0,.02f);
            Verify(feet.x<=-.58f && feet.x>-.7f,"body blocks walking");
            Verify(CharacterBody.Blocks(Vector3.left,Vector3.right,Vector3.zero),
                "a long step cannot pass through a sailor");
            Verify(!CharacterBody.Blocks(Vector3.left*.1f,Vector3.left*.2f,Vector3.zero) &&
                CharacterBody.Blocks(Vector3.left*.1f,Vector3.right*.2f,Vector3.zero),
                "separate an overlapping landing without crossing the other sailor");
            Verify(!CharacterBody.Blocks(feet,feet+Vector3.right*.1f,new Vector3(0,DeckLayout.Hold,-3)),"separate decks");
            m.Blocked=null;
            for (int i=0;i<30;i++) m.Step(ref feet,Vector3.right*2,0,.02f);
            Verify(feet.x<=DeckLayout.WidthAt(-3)-.49f && feet.x>1.9f,"rail stops throw");

            // From the actual port aft muzzle, clear the rail and hit the
            // moored gunner. Start this fixed-bearing shot at muster, since
            // the watch can walk away while the second client connects.
            Range.Reset();
            var frame = new Ocean.Frame(default);
            var pilot = crew[1];
            pilot.Pose.Feet=HelmStance;
            ApplyHelm(1,new Sailing.Request { Order=Sailing.Order.Take,Turn=sailing.Ship.Turn });
            Verify(sailing.Ship.Pilot==1,"occupied helm");
            Range.JackalHull.Move(frame,frame,0);
            var chin=HelmStance+Vector3.up*1.45f;
            Verify(Range.JackalHull.Sweep(chin+Vector3.left,chin,0,0,out var helm) &&
                helm.Kind==GunCycle.Impact.Character && helm.Sailor==1,"visible pilot hitbox");
            HitSailor(helm);
            ApplyHelm(1,new Sailing.Request { Order=Sailing.Order.Take,Turn=sailing.Ship.Turn });
            Verify(sailing.Ship.Pilot==0 && pilot.Health.Disabled,"pilot thrown off and locked out");
            Respawn(1,pilot);
            var ball = new GunCycle();
            bool reached=false;
            for (float elevation=GunCycle.MinElevation;elevation<=21;elevation+=.1f)
            {
                ball.Remaining=0;
                ball.Flying=false;
                Battery.Launch(ball,0,3.5f,elevation,frame,Vector2.zero);
                if (ball.Step(3,Range)!=GunCycle.Impact.Character || ball.Contact.Sailor!=2) continue;
                Verify(Range.Watch[0][2].Health.HP==100 && !Range.Watch[0][2].Reaction.Active,
                    "forecast is harmless");
                Range.Apply(ball.Contact);
                Verify(Range.Watch[0][2].Health.HP==10 && ball.Step(.02f,Range)==GunCycle.Impact.None,
                    "one terminal contact from port aft");
                reached=true;
                break;
            }
            Verify(reached,"gunner reachable from the Jackal");
            Range.Reset();
            for (int ship=0;ship<PatrolBrig.Count;ship++)
            {
                for (int p=0;p<Range.Watch[ship].Length;p++)
                {
                    HitWatch(ship,p);
                    Verify(Range.Watch[ship][p].Health.HP==10 && Range.Brigs[ship].Health==100,"individual health");
                }
            }
            Range.Reset();
            Debug.Log("Character coverage passed on all six ships");
        }

        // A private server waits for two clients. No network message can request a staged hit.
        void StageHealthTest()
        {
            if (crew.Count<(solo ? 1 : 2) || !crew.TryGetValue(1,out var first)) return;
            if (stage==0)
            {
                CheckBodies();
                Hands.Hire(Hands.Offers[1]);
                Watch.Sync(Hands,Battery,Hull);
                ApplyGun(1,new GunBattery.Request { Index=0,Kind=GunBattery.Action.Take });
                Verify(Battery.Held(1)==0,"player starts on gun");
                stage++;
            }
            drillTime+=Time.fixedDeltaTime;
            if (stage==1 && drillTime>=1.5f)
            {
                Enemy.TestShot(0,AuthorityFrame,first.Pose.Feet,new Vector3(1,0,.65f));
                for (int i=1;i<6;i+=2) HitWatch(i,2);
                stage++;
            }
            if (stage==2 && drillTime>=2.2f)
            {
                Verify(first.Health.HP==10 && first.Health.Disabled && Battery.Held(1)<0,"forced release");
                Verify(Battery.InRange(2,first.Pose.Feet),"within reach of the opposite gun");
                ApplyGun(1,new GunBattery.Request { Index=2,Kind=GunBattery.Action.Take,Turn=Battery.Guns[2].Turn });
                Verify(Battery.Held(1)<0,"no re-entry during stun");
                // The first shot sends the hire ducking. Aim down over the
                // rail at the lowered torso so this remains a direct-hit drill.
                ref var hire=ref Watch.Poses[0];
                Enemy.TestShot(1,AuthorityFrame,hire.Feet-Vector3.up*hire.Lowered,new Vector3(1,-.32f,0));
                stage++;
            }
            if (stage==3 && drillTime>=3.4f)
            {
                Verify(Watch.Poses[0].Health.HP==10,"hire survived");
                Enemy.TestShot(2,AuthorityFrame,Watch.Poses[0].Feet,Vector3.right);
                stage++;
            }
            if (stage==4 && drillTime>=5)
            {
                Verify(!first.Health.Disabled && Watch.Poses[0].Health.Dead,"stun wears off and hire killed");
                for (int i=1;i<6;i+=2)
                {
                    Verify(Range.Manned(PatrolBattery.Start(i/2)),"gunner recovered");
                    HitWatch(i,2);
                }
                Enemy.TestShot(3,AuthorityFrame,first.Pose.Feet,Vector3.left);
                stage++;
            }
        }

        // Capture after the camera has applied the latest injury state.
        IEnumerator HealthPhoto(string name)
        {
            yield return new WaitForEndOfFrame();
            view.Capture(name);
        }

        // The solo cannon drill hits both a player and a hired pirate.
        // Capture independently of the photos and the later casualty checks.
        IEnumerator PirateMix()
        {
            Time.captureFramerate=30;
            using var mix=new CannonPlaytest.Mix("Pirates");
            for(int i=0;i<210;i++)
            {
                yield return new WaitForEndOfFrame();
                mix.Render();
            }
            Time.captureFramerate=0;
        }

        IEnumerator HealthTest()
        {
            if(solo && view && HasFlag("-soundMix")) StartCoroutine(PirateMix());
            float deadline=Time.realtimeSinceStartup+55;
            int hurtSounds=0,cries=0,landings=0,weights=0;
            if(view) Reactions.OnPlay=(cue,distance)=>
            {
                if(distance>17) return; // Only the player and hire on this deck.
                if(cue==SailorAudio.Cue.Hurt) hurtSounds++;
                if(cue==SailorAudio.Cue.LastBreath) cries++;
                if(cue==SailorAudio.Cue.FirstContact) landings++;
                if(cue==SailorAudio.Cue.Weight) weights++;
            };
            bool hurt=false, recovered=false, killed=false, hireHurt=false, hireKilled=false;
            while (Time.realtimeSinceStartup<deadline)
            {
                yield return null;
                if (!crew.TryGetValue(1,out var player)) continue;
                var hp=player.Health;
                var hand=Watch.Poses[0];
                if (hp.HP==10 && hp.Disabled && hp.Remaining<1.9f && !hurt)
                {
                    hurt=true;
                    float travel=Vector3.Distance(player.Pose.Feet,DeckLayout.Spawn(1));
                    Verify(travel>1.75f && travel<2.01f && Battery.Held(1)<0,"replicated throw "+travel);
                    Verify(!Range.Manned(0) && !Range.Manned(3) && !Range.Manned(4) && !Range.Manned(7) &&
                        Range.Manned(5) && !Range.Manned(10) && !Range.Manned(16) && Range.Manned(11),"gun pairs");
                    Debug.Log($"Cannon hit left {hp.HP} HP, travelled {travel:F2} m");
                    if (view && LocalId==1) yield return HealthPhoto("Stunned");
                }
                if (hand.Health.HP==10 && hand.Health.Disabled) hireHurt=true;
                if (hand.Health.Dead) hireKilled=true;
                if (view && hand.Health.Dead && hand.Health.FallenFor>2)
                    Verify(displayHands.Body(0)?.Settled==true,"fallen hire remains visible");
                if (view && LocalId!=1 && hp.Dead && hp.FallenFor>2)
                    Verify(player.Model && player.Model.gameObject.activeInHierarchy && player.Figure.Down,
                        "crewmate stays on deck");
                if (hp.HP==10 && !hp.Disabled && !recovered)
                {
                    recovered=true;
                    if (view && LocalId==1) yield return HealthPhoto("Recovered");
                }
                if (hp.Dead && !killed && view && LocalId==1) yield return HealthPhoto("Returning");
                if (hp.Dead) killed=true;
                if (!killed || !hp.Dead || hp.Remaining>0) continue;
                if(view)
                {
                    yield return null;
                    Verify(GetComponent<GunView>().Fallen(1,2),"British gunner remains down");
                    Reactions.OnPlay=null;
                    Verify(hurtSounds==2 && cries==2 && landings==2 && weights==2,
                        $"player and hire sounds {hurtSounds}/{cries}/{landings}/{weights}");
                    Verify(displayHands.Body(0)?.Settled==true && (LocalId==1 || player.Figure.Down),
                        "both casualties stay down");
                }
                Verify(hurt && recovered && hireHurt && hireKilled,"all hit states received");
                Verify(hp.Dead && hand.Health.Dead &&
                    hand.Recruit!=0 && !Range.Manned(0) && !Range.Manned(4) && !Range.Manned(10),"no automatic recovery");
                Verify(Hull.Integrity==100 && (solo || LocalId==1 || LocalHealth.HP==100),"no collateral damage");
                for (int i=0;i<4;i++) Verify(Enemy.Guns[i].Impact==GunCycle.Impact.Character,"terminal shot "+i);
                if (solo)
                {
                    CannonPlaytest.Flood(ref Range.Brigs[1],sailing.Ship.Seconds-PatrolBrig.ResetSeconds-1);
                    yield return new WaitForFixedUpdate();
                    Verify(Range.Brigs[1].Generation==1 && Range.Manned(0) && !Range.Manned(4),"replacement watch");
                    yield return null;
                    if(view) Verify(!GetComponent<GunView>().Fallen(1,2),"replacement gunner is upright");
                }
                Debug.Log("Health test passed: stun, release, persistent casualties and gun pairs");
                yield return new WaitForSeconds(.4f);
                Application.Quit();
                yield break;
            }
            Verify(false,"health drill timeout");
        }
    }
}
