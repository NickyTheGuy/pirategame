using System.Collections.Generic;
using UnityEngine;

namespace PirateGame
{
    internal static partial class CombatMotion
    {
        internal enum Kind
        {
            Cut, Thrust, Short, Link, Cancel, Step, Duck, Slip, Twist, Blocked,
            Guard, Parry, Brace, Emergency, Miss, Late, Chain, Double, Riposte, Clash, Lock,
            Point, Stock, PointParry, Swap, Kick, Hilt, Elbow, Pommel, Shoulder, BackElbow,
            Seize, Shove, Grapple, Disarm, Pull, Throw, Rail, Mast, Cannon, Tackle, Shield,
            Whip, Toss, Distract, Break, Wound, Recoil, Stance, Finish, Style, WeaponGuard, Rally, Measure
        }

        internal readonly struct Move
        {
            internal readonly string Group,Name;
            internal readonly Kind Action;
            internal readonly int Line,Power;
            internal readonly Weapon Tool;
            internal readonly float Seconds;
            internal Move(string group,string name,Kind action,float seconds,int line,int power,Weapon tool)
            {
                Group=group; Name=name; Action=action; Seconds=seconds; Line=line; Power=power; Tool=tool;
            }
            internal bool CanMove=>Action is Kind.Cut or Kind.Thrust or Kind.Short;
            internal bool HasTakes => Action switch {
                Kind.Cut or Kind.Thrust or Kind.Short or Kind.Link or Kind.Style or Kind.Stock or
                Kind.Parry or Kind.Brace or Kind.Emergency or Kind.Riposte or Kind.Chain or Kind.Double or
                Kind.Clash or Kind.PointParry or Kind.Wound or Kind.Recoil or Kind.Finish or
                Kind.Kick or Kind.Hilt or Kind.Pommel or Kind.Elbow or Kind.BackElbow or Kind.Shoulder or
                Kind.Whip or Kind.Tackle or Kind.Break => true,
                Kind.Point => Line!=3,
                _ => false
            };
            internal Vector2 Direction => Directions[Line%8];
        }

        // Clockwise from the top. Cut names refer to the direction of travel.
        internal static readonly Vector2[] Directions={ Vector2.up, new Vector2(1,1).normalized, Vector2.right,
            new Vector2(1,-1).normalized, Vector2.down, new Vector2(-1,-1).normalized, Vector2.left, new Vector2(-1,1).normalized };
        internal static readonly string[] StepNames={"Forward","Forward right","Right","Back right","Back","Back left","Left","Forward left"};
        internal static readonly string[] Tools={"Unarmed","Cutlass","Musket","Pistol","Bottle","Rapier","Boarding axe","Dagger","Sabre","Boarding pike"};
        internal static List<Move> Book(bool studies)
        {
            var list=new List<Move>();
            string group="Cuts";
            void Add(string name,Kind kind,float duration=1.35f,int line=0,int power=0,Weapon weapon=Weapon.Cutlass) =>
                list.Add(new Move(group,name,kind,duration,line,power,weapon));
            string[] paths={"Rising","Up right","Right","Down right","Overhead","Down left","Left","Up left"};
            string[] lines={"High","High right","Outside","Low right","Low","Low left","Inside","High left"};
            string[] weights={"Light","Heavy","Charged"};
            for(int weight=0;weight<3;weight++)
            {
                group=weights[weight]+" cuts";
                for(int i=0;i<8;i++) Add(paths[(5+i)%8],Kind.Cut,1.06f+.30f*weight,(5+i)%8,weight);
                Add("Straight thrust",Kind.Thrust,1.14f+.25f*weight,0,weight);
                Add("Short grip",Kind.Short,1.08f+.22f*weight,6,weight);
            }
            group="Combinations";
            Add("Cross to backhand",Kind.Link,1.48f);
            Add("Chop to rising cut",Kind.Link,1.68f,1);
            Add("Point to hilt",Kind.Link,1.5f,2);
            Add("Cancel to guard",Kind.Cancel,1.17f);
            Add("Cancel to dodge",Kind.Cancel,1.12f,1);
            for(int j=0;j<2;j++)
            {
                group=j==0 ? "Steps" : "Sprint evasion";
                for(int i=0;i<8;i++) Add(StepNames[i],Kind.Step,j==0 ? .85f : 1.08f,i,j);
            }
            group="Close evasion";
            Add("Duck",Kind.Duck,.77f);
            Add("Lean left",Kind.Slip,.82f,6);
            Add("Lean right",Kind.Slip,.82f,2);
            Add("Twist left",Kind.Twist,.85f,6);
            Add("Twist right",Kind.Twist,.85f,2);
            Add("Late slip",Kind.Slip,1.24f,2,1);
            Add("Cannon stop",Kind.Blocked,.93f,2);
            group="Guards";
            int n=0;
            foreach(string name in new[]{"Outside","Inside","Medium","St George","Hanging"})
                Add(name,Kind.Guard,1.49f,n++);
            for(int j=0;j<3;j++)
            {
                group=new[]{"Parries","Held blocks","Emergency parries"}[j];
                for(int i=0;i<8;i++) Add(lines[i],j==0 ? Kind.Parry : j==1 ? Kind.Brace : Kind.Emergency,1.32f,i);
            }
            group="Replies";
            Add("Early release",Kind.Miss);
            Add("Late guard",Kind.Late);
            Add("Repeated miss",Kind.Miss,1.76f,1);
            Add("Exhausted parry",Kind.Parry,1.57f,6,1);
            Add("Chained parries",Kind.Chain,1.8f);
            Add("Two blades",Kind.Double,1.6f);
            for(int i=0;i<8;i++) for(int j=0;j<2;j++)
                Add(weights[j]+" / "+paths[i],Kind.Riposte,1.6f+j*.4f,i,j);
            group="Crossed steel";
            Add("Light deflection",Kind.Clash);
            Add("Heavy beats light",Kind.Clash,1.61f,1);
            Add("Heavy collision",Kind.Clash,1.72f,2);
            n=0;
            foreach(string name in new[]{"Bind and release","Break with kick","Break with shove","Interrupted lock"})
                Add(name,Kind.Lock,2.05f,n++);
            group="Bayonet";
            n=0;
            foreach(string name in new[]{"High thrust","Low thrust","Short jab","Cross guard"})
                Add(name,Kind.Point,1.48f,n++,0,Weapon.Musket);
            Add("Stock blow",Kind.Stock,1.34f,0,0,Weapon.Musket);
            Add("High redirect",Kind.PointParry,1.55f);
            Add("Low redirect",Kind.PointParry,1.55f,1);
            Add("Catch the stock",Kind.PointParry,1.55f,2);
            group="Close fighting";
            foreach(var pair in new[]{("Kick",Kind.Kick),("Hilt punch",Kind.Hilt),("Elbow",Kind.Elbow),
                ("Pommel",Kind.Pommel),("Shoulder check",Kind.Shoulder),("Rear elbow",Kind.BackElbow),
                ("Arm seizure",Kind.Seize),("Shove",Kind.Shove),("Grapple",Kind.Grapple),
                ("Disarm",Kind.Disarm),("Pull off balance",Kind.Pull),("Throw into sailor",Kind.Throw),
                ("Rail shove",Kind.Rail),("Mast pin",Kind.Mast),("Cannon drive",Kind.Cannon),
                ("Sprint tackle",Kind.Tackle),("Human shield",Kind.Shield)})
                Add(pair.Item1,pair.Item2,pair.Item2>=Kind.Seize ? 2.01f : 1.25f);
            Add("Pistol whip",Kind.Whip,1.24f,0,0,Weapon.Pistol);
            Add("Throw spent pistol",Kind.Toss,1.44f,0,0,Weapon.Pistol);
            Add("Throw bottle",Kind.Toss,1.44f,0,0,Weapon.Bottle);
            Add("Distract",Kind.Distract);
            Add("Recover weapon",Kind.Disarm,1.8f,1);
            Add("Interrupted grapple",Kind.Grapple,1.57f,1);
            group="Openings";
            Add("Posture break",Kind.Break,1.8f);
            Add("Quick critical",Kind.Break,1.6f,1);
            Add("Heavy critical",Kind.Break,1.95f,2);
            Add("Interrupted finish",Kind.Finish,1.55f,1);
            n=0;
            foreach(string part in new[]{"Head","Neck","Torso","Weapon arm","Free arm","Leg","Knockdown"})
                Add(part+" hit",Kind.Wound,1.51f,n++);
            n=0;
            foreach(string outcome in new[]{"Clean hit","Graze","Heavy miss","Wood stop","Steel bounce","Guard strain","Interrupted wind-up","Sweep through"})
                Add(outcome,Kind.Recoil,1.42f,n++);
            group="Stance";
            n=0;
            foreach(string stance in new[]{"Low carry","Naval guard","Advance","Circle","Sprint","Confined","Exhaustion","Injured","Victory flourish","Wipe blade"})
                Add(stance,Kind.Stance,1.98f,n++);
            Add("Blade to pistol",Kind.Swap,1.26f);
            Add("Pistol to blade",Kind.Swap,1.26f,1);
            group="Crew";
            n=0;
            foreach(string cue in new[]{"Hesitate","Rally","Retreat","Surrender","Cover ally","Flank","Protect casualty","Regroup","Yield together","Hold fire"})
                Add(cue,Kind.Rally,2.12f,n++);
            group="Armoury";
            foreach(Weapon tool in new[]{Weapon.Cutlass,Weapon.Musket,Weapon.Rapier,Weapon.Axe,Weapon.Dagger,Weapon.Sabre,Weapon.Pike})
            {
                if(!studies && tool>=Weapon.Rapier) continue;
                string name=Tools[(int)tool]+" / ";
                Add(name+"Attack",Kind.Style,tool==Weapon.Dagger ? .93f : tool is Weapon.Axe or Weapon.Pike ? 1.76f : 1.3f,0,0,tool);
                Add(name+"Guard",Kind.WeaponGuard,1.45f,0,0,tool);
                Add(name+"Return",Kind.Style,1.96f,1,0,tool);
                Add(name+"Finish",Kind.Finish,1.94f,0,0,tool);
            }
            group="Read the point";
            n=0;
            foreach(string reply in new[]{"Hold guard","Parry","Late tap","Slip inside","Step right","Step left",
                "Backstep","Walk right","Late step"})
                Add(reply,Kind.Measure,1.62f,n++);
            return list;
        }
    }
}
