using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Small, interruptible actions in the space of the deck. Keep the order,
    // position and weapon choice in the voyage simulation.
    internal struct WatchIdle
    {
        internal float Look, Nod, Turn, Lean, Weight, Inspect, Roll;
        internal float Breath, Cuff, Survey;

        internal void Settle(float weight)
        {
            Look*=weight;
            Nod*=weight;
            Turn*=weight;
            Lean*=weight;
            Weight*=weight;
            Inspect*=weight;
            Roll*=weight;
            Breath*=weight;
            Cuff*=weight;
            Survey*=weight;
        }

        // Look only at an intact fitting on this level, in front of the sailor.
        // Sample once as a glance starts, not every frame for the whole watch.
        internal static bool Fitting(Vector3 feet,float heading,DeckSession home,
            PatrolRange range,int ship,bool preferGun,out Vector2 angles)
        {
            var local=Quaternion.Euler(0,-heading,0);
            float best=float.MaxValue;
            Vector3 target=default;
            void Consider(Vector3 point,bool gun)
            {
                var offset=local*(point-feet);
                if(offset.y<.28f || offset.y>1.23f || offset.z<.18f ||
                    Mathf.Abs(offset.x)>2.3f*offset.z) return;
                float distance=offset.x*offset.x+offset.z*offset.z;
                if(distance>4.6f*4.6f || distance<.38f*.38f) return;
                float score=distance+(gun==preferGun ? 0 : 7);
                if(score>=best) return;
                best=score;
                target=offset;
            }
            StorePlan stores;
            uint broken;
            angles=default;
            if(range!=null && ship>=0)
            {
                ref readonly var brig=ref range.Brigs[ship];
                stores=StorePlan.Navy(brig.Code);
                broken=brig.BrokenStores;
                var plan=brig.Plan;
                if(plan!=null)
                {
                    foreach(var gun in plan.guns) Consider(gun.at,true);
                }
                else
                    for(int i=PatrolBattery.Start(ship/2);i<PatrolBattery.Start(ship/2+1);i++)
                        Consider(PatrolBattery.Pivot(i),true);
            }
            else if(home)
            {
                stores=StorePlan.Pirate(home.PirateTier);
                broken=home.Range.JackalHull.BrokenStores;
                var battery=home.Battery;
                for(int i=0;i<battery.Guns.Length;i++)
                    if(battery.Installed(i)) Consider(battery.Centre(i),true);
            }
            else return false;
            foreach(var item in stores.Items)
                if(item.kind==StorePlan.Kind.Barrel && (item.bit&broken)==0)
                    Consider(item.at+Vector3.up*(.71f*item.scale),false);
            if(best==float.MaxValue) return false;
            angles.x=Mathf.Atan2(target.x,target.z)*Mathf.Rad2Deg;
            angles.y=Mathf.Min(42,Mathf.Atan2(1.56f-target.y,
                Mathf.Sqrt(target.x*target.x+target.z*target.z))*Mathf.Rad2Deg);
            return true;
        }
    }

    internal sealed partial class PirateModel
    {
        WatchIdle idlePose;
        float quiet,untilLook,span;
        int looks;
        Vector2 sight;
        bool checking,cuff,horizon;
        float bias;

        // A short stop on the Jackal lasts about two seconds. On a longer
        // watch, leave varying amounts of quiet between distinct gestures.
        void AtEase(bool ready,float time,float dt,Item weapon,PatrolRange range,int ship,
            bool easeOut=false,bool atGun=false)
        {
            if(!ready)
            {
                quiet=span=0;
                if(easeOut) idlePose.Settle(Mathf.Exp(-10*dt));
                else idlePose=default;
                return;
            }
            idlePose=default;
            float seed=Recruit*.618034f+role*.319f;
            float Phase(float step)=>Mathf.Repeat(seed+step,1);
            if(quiet==0) untilLook=.12f+.64f*Phase(looks*.73f);
            quiet+=dt;
            float age=quiet-untilLook;
            if(age>=0 && span==0)
            {
                bool carried=!atGun && (weapon!=Item.Empty || pirate && !pirate.Gear.Kit.Busy &&
                    pirate.Gear.Kit.Musket!=Item.Empty);
                int start=Mathf.FloorToInt(Phase(0)*4);
                int step=Phase(.42f)<.5f ? 1 : 3;
                int choice=(start+step*looks)%4;
                bias=Phase(looks*.382f)<.5f ? -1 : 1;
                checking=carried && choice==1;
                cuff=!carried && !atGun && choice==1;
                horizon=false;
                if(checking) sight=new Vector2(Stack.IsCutlass(weapon) ? 17 : -8,33);
                else if(cuff) sight=new Vector2(15*bias,37);
                else if(choice==3 || choice==2 && Phase(.5f*looks+.2f)<.42f ||
                    !WatchIdle.Fitting(Root.localPosition,heading,HomeDeck,
                    range,ship,atGun || choice==0,out sight))
                {
                    horizon=true;
                    sight=new Vector2(bias*(37+23*Phase(.34f+looks*.79f)),3-14*Phase(looks*.57f));
                }
                span=(checking ? 2.54f : cuff ? 2.2f : horizon ? 1.94f : 1.56f)+Phase(.27f+looks*.43f)*.54f;
                looks++;
            }
            float tick=time+seed*5.3f;
            idlePose.Breath=Mathf.Sin(1.66f*tick+.3f*Mathf.Sin(.83f*tick));
            idlePose.Weight=Ease(quiet,0,.48f)*(.72f*Mathf.Sin(1.04f*tick)+.28f*Mathf.Sin(1.71f*tick));
            if(age<0) return;
            float gaze=Beat(age,0,.37f,span-.56f,span-.10f);
            float follow=Beat(age,.10f,.62f,span-.55f,span);
            float second=Beat(age,.7f,.97f,1.16f,1.49f);
            // Scan back along the horizon before letting the shoulders follow.
            float scan=horizon ? bias*Ease(age,.63f,span-.59f) : 0;
            idlePose.Look=(sight.x-29*scan)*gaze+(checking ? -11 : bias*6)*second;
            idlePose.Nod=sight.y*gaze+(sight.y>0 ? 4.5f : -3)*second;
            idlePose.Turn=(sight.x-14*scan)*.37f*follow;
            idlePose.Lean=Mathf.Max(0,sight.y)*.245f*follow;
            idlePose.Weight+=(horizon ? bias : Mathf.Sign(sight.x))*.59f*follow;
            if(horizon) idlePose.Survey=bias*follow;
            if(cuff) idlePose.Cuff=bias*Beat(age,.04f,.71f,span-.76f,span);
            if(checking)
            {
                idlePose.Inspect=Beat(age,.07f,.75f,span-.8f,span-.11f);
                idlePose.Roll=Beat(age,.42f,1.04f,span-1.26f,span-.53f);
            }
            if(age>=span)
            {
                untilLook=quiet+.42f+1.21f*Phase(looks*.617f+seed*1.37f);
                span=0;
            }
        }
    }
}
