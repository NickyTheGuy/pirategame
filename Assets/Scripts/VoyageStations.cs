using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckView
    {
        internal Vector3 WheelCentre=>wheel.position;
    }

    public sealed partial class DeckSession
    {
        // The glass is cosmetic. Preserve the empty weapon slot and the
        // size of both packets. Only the authority interprets the held key.
        FirearmState PresentedWeapon(ulong id,Sailor sailor)
        {
            var state=sailor.Weapon;
            if(state.Kind!=Item.Empty || (sailor.Input.Buttons&GuardButton)==0 ||
                Time.time-sailor.LastInput>.25f || HandsBusy(id,sailor) ||
                (sailor.Input.Buttons&(HullDamage.Repair|HullDamage.Bail))!=0) return state;
            for(int slot=0;slot<sailor.Bag.KeyCount;slot++)
                if(sailor.Bag[slot].Kind==Item.Spyglass)
                {
                    state.Glass=true;
                    state.Pitch=sailor.Input.Pitch;
                    break;
                }
            return state;
        }

        void ShowInstruments(ulong id,Sailor sailor,bool helm)
        {
            if(!sailor.Model || !sailor.Model.gameObject.activeInHierarchy) return;
            var rig=sailor.Figure.Rig.Wardrobe;
            if(!rig || !rig.Motion) return;
            bool busy=sailor.Health.Disabled || Hull.Lost || WorkingCaptain(id) || cargo.Load(id)!=null ||
                sailor.Aid.Target!=0 || Battery.Held(id)>=0;
            var sight=solo ? PresentedWeapon(id,sailor) : sailor.Weapon;
            rig.Motion.Instruments(helm,view.WheelCentre,sailing.Ship.Wheel,busy,
                sight.Glass,sight.Pitch,sight.Kind!=Item.Empty);
        }
    }
}
