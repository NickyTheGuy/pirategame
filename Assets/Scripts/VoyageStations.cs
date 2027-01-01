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
        // Reliable selection owns the carry. Only the lift expires if input
        // stops arriving. Both flags fit in the existing public pose byte.
        FirearmState PresentedWeapon(ulong id,Sailor sailor)
        {
            var state=sailor.Weapon;
            if(state.Kind!=Item.Empty || (uint)sailor.Key>=sailor.Bag.KeyCount ||
                sailor.Bag[sailor.Key].Kind!=Item.Spyglass || sailor.Health.Disabled || HandsBusy(id,sailor) ||
                (sailor.Input.Buttons&(HullDamage.Repair|HullDamage.Bail))!=0) return state;
            state.CarryingGlass=true;
            state.Glass=(sailor.Input.Buttons&GuardButton)!=0 && Time.time-sailor.LastInput<=.25f;
            state.Pitch=sailor.Input.Pitch;
            return state;
        }

        void ShowInstruments(ulong id,Sailor sailor,bool helm)
        {
            if(!sailor.Model || !sailor.Model.gameObject.activeInHierarchy) return;
            var rig=sailor.Figure.Rig.Wardrobe;
            if(!rig) return;
            bool busy=sailor.Health.Disabled || Hull.Lost || WorkingCaptain(id) || cargo.Load(id)!=null ||
                sailor.Aid.Target!=0 || Battery.Held(id)>=0;
            var sight=solo ? PresentedWeapon(id,sailor) : sailor.Weapon;
            bool steering=rig.Motion && rig.Motion.Steering(helm,view.WheelCentre,sailing.Ship.Wheel,
                busy || !helm && sight.Kind!=Item.Empty);
            rig.Spyglass(sight.CarryingGlass && !busy && !helm && !steering,sight.Glass,sight.Pitch);
        }
    }
}
