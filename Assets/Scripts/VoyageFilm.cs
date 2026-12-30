using System;
using System.Collections;
using System.IO;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Standalone automated coverage. Record the same game camera, after LateUpdate,
        // as the cutlass trial. Optional audio is the game's listener, never the desktop.
        IEnumerator VoyageFilm()
        {
            string[] args=Environment.GetCommandLineArgs();
            string shot=args[Array.IndexOf(args,"-voyageFilm")+1];
            string revision=Environment.GetEnvironmentVariable("PG_TEST_REVISION") ?? Application.buildGUID;
            Debug.Log($"PG-Test {revision} voyage {shot} build {Application.buildGUID}");
            helmTest=freeTestCursor=true;
            Time.captureFramerate=60;
            UnityEngine.Random.InitState(1710);
            var end=new WaitForEndOfFrame();
            var me=crew[LocalId];
            using(var film=new GunnerFrames())
            using(var csv=new StreamWriter("PG-Test-film.csv"))
            using(var mix=HasFlag("-soundCheck") ? new FilmAudio() : null)
            {
                csv.WriteLine("revision,frame,sea,x,y,z,yaw,pitch,hand,shots,swings,thrust,remaining,guard,stock,hp,opponent,stage,boardingClock");
                int n=0;
                IEnumerator Shoot(int count,Action<int> input,int settle=60)
                {
                    for(int f=-settle;f<count;f++)
                    {
                        if(f>=0) input(f);
                        yield return end;
                        mix?.Render(f>=0);
                        if(f<0) continue;
                        var p=me.Pose.Feet;
                        var w=me.Weapon;
                        csv.WriteLine(FormattableString.Invariant($"{revision},{n++},{Sea.Time:F4},{p.x:F4},{p.y:F4},{p.z:F4},{command.Yaw:F3},{pitch:F3},{InHand},{me.Shots},{me.Thrusts},{w.Thrust:F4},{w.Remaining:F4},{w.Guarding},{w.Stock},{me.Health.HP},{Range.Practice?[0].Health.HP},{fight.Stage},{fight.Clock:F4}"));
                        film.Write();
                    }
                }
                switch(shot)
                {
                    case "Cutlass":
                    case "Bayonet":
                    {
                        bool sword=shot=="Cutlass";
                        PracticeOnDeck(false);
                        me.Pose.Feet=Range.Practice[0].Feet-Vector3.forward*(sword ? 1.19f : 1.22f);
                        pitch=11;
                        yield return Shoot(365,f=>
                        {
                            int key=sword ? Inventory.Melee : Inventory.Rifle;
                            if(f==12 || f==316) Equip(key);
                            if(sword && f==59) {testGuard=true; RequestFirearm(FirearmAction.Parry);}
                            if(f==112) testGuard=false;
                            if(f==127 || f==184 || f==235 || f==281)
                                RequestFirearm(FirearmAction.Fire);
                            // Back out of range to check the missed last swing.
                            command.Move=f>=251 && f<266 ? Vector2.down : Vector2.zero;
                        });
                        Verify(me.Thrusts==4 && me.Shots==0,"four swings without a shot");
                        break;
                    }
                    case "Pistol":
                    case "Musket":
                    {
                        bool rifle=shot=="Musket";
                        int key=rifle ? Inventory.Rifle : Inventory.Pistol;
                        int endLoad=146+(int)(ReloadTime(Bag[key].Kind)*60);
                        command.Yaw=273;
                        pitch=3;
                        yield return Shoot(endLoad+222,f=>
                        {
                            if(f==12 || f==endLoad+111) Equip(key);
                            if(f==58 || f==endLoad+10) testSight=true;
                            if(f==89 || f==endLoad+39) RequestFirearm(FirearmAction.Fire);
                            if(f==118 || f==endLoad+70) testSight=false;
                            if(f==146 || f==endLoad+76) RequestFirearm(FirearmAction.Reload);
                            if(!rifle && (f==endLoad+139 || f==endLoad+190)) Equip(Inventory.BaseKeys);
                        });
                        Verify(me.Shots==2 && Bag[key].Spent && me.Weapon.Remaining==0,"second shot and cancelled reload");
                        break;
                    }
                    case "Spyglass":
                        command.Yaw=267;
                        pitch=-4;
                        yield return Shoot(312,f=>
                        {
                            if(f==8 || f==292) Equip(0);
                            testSight=f>=32 && f<231;
                            command.Yaw=267+9*Fade(87,215,f);
                            pitch=-4+6*Fade(87,215,f);
                            if(f==90) Verify(Spyglass.AtFullZoom,"spyglass focused");
                        });
                        Verify(!UsingSpyglass,"glass lowered");
                        break;
                    default: throw new ArgumentException("Unknown automated voyage take "+shot);
                }
                Debug.Log($"PG-Test {revision} {shot} captured {n} frames");
            }
            Debug.Log($"PG-Test {revision} {shot} voyage film passed");
            Application.Quit();
        }

        sealed class FilmAudio : IDisposable
        {
            readonly int channels=AudioSettings.speakerMode==AudioSpeakerMode.Mono ? 1 : 2;
            readonly float volume=AudioListener.volume;
            readonly BinaryWriter output;
            float peak;
            internal FilmAudio()
            {
                Verify(AudioRenderer.Start(),"offline listener");
                output=new BinaryWriter(File.Create($"PG-Test-{AudioSettings.outputSampleRate}-{channels}.f32"));
                AudioListener.volume=1;
            }
            internal void Render(bool record)
            {
                int count=AudioRenderer.GetSampleCountForCaptureFrame()*channels;
                using var pcm=new Unity.Collections.NativeArray<float>(count,Unity.Collections.Allocator.Temp);
                Verify(count>0 && AudioRenderer.Render(pcm),"offline mix");
                if(!record) return;
                for(int i=0;i<count;i++)
                {
                    peak=Mathf.Max(peak,Mathf.Abs(pcm[i]));
                    output.Write(pcm[i]);
                }
            }
            public void Dispose()
            {
                AudioListener.volume=volume;
                AudioRenderer.Stop();
                output.Dispose();
                Debug.Log($"PG-Test listener peak {peak:F5}");
            }
        }
    }
}
