using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    internal interface ICanvasGaps
    {
        bool OpenSheet(int slot,Collider face,Vector3 p,float radius);
    }

    // Re-cooking a 200,000-triangle hull for each ball would stop the
    // simulation mid-volley. Only resolve a gap at an actual timber contact.
    // The next face, crew member or gun behind it still catches the shot.
    internal static class TimberTrace
    {
        internal static bool Opening(HullDamage damage,WarshipPlan ship,Vector3 p,float radius)
        {
            if(damage==null) return false;
            foreach(var mark in damage.Cuts)
            {
                if(mark.Hits==0 || mark.Patched || Mathf.Abs(p.z-mark.Z)>1.6f ||
                    Mathf.Abs(p.x-mark.X)>1.6f || Mathf.Abs(p.y-mark.Y)>1.8f) continue;
                var cut=new BrokenTimber(mark,damage.Ship,ship);
                if(cut.Clear(p,radius)) return true;
            }
            return false;
        }

        internal static bool Trace(PhysicsScene scene,int layers,Vector3 from,Vector3 ray,float length,
            float radius,HullDamage hull,WarshipPlan plan,Collider wood,out RaycastHit hit,
            ICanvasGaps canvas,int slot=0)
        {
            float skipped=0;
            for(int step=0;;step++)
            {
                var start=from+ray*skipped;
                bool found=radius==0 ?
                    scene.Raycast(start,ray,out hit,length-skipped,layers,QueryTriggerInteraction.Ignore) :
                    scene.SphereCast(start,radius,ray,out hit,length-skipped,layers,QueryTriggerInteraction.Ignore);
                if(!found) return false;
                hit.distance+=skipped;
                if(step>=48) return true;
                // A sphere sweep starting inside a triangle can report zero
                // instead of the contact. Its centre is already within a bore.
                Vector3 at=radius>0 && hit.distance==skipped ? start : hit.point;
                // Original brigs already have re-cut collision meshes. Fitted
                // ships have a timber surface and separate canvas colliders.
                Collider face=hit.collider;
                if(hull!=null && (plan==null ? JackalTarget.IsTimber(face) : face==wood))
                {
                    if(hull.Revision==0 || !Opening(hull,plan,at,radius)) return true;
                }
                else if(canvas==null || !canvas.OpenSheet(slot,face,at,radius)) return true;
                skipped=hit.distance+(radius>0 ? .03125f : .002f);
                if(skipped>=length) { hit=default; return false; }
            }
        }
    }
}
