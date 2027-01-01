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
        // Selection persists across missed inputs. Only the spyglass lift expires.
        FirearmState PresentedWeapon(ulong id,Sailor sailor)
        {
            var state=sailor.Weapon;
            if(state.Kind!=Item.Empty || (uint)sailor.Key>=sailor.Bag.KeyCount ||
                !Stack.HandTool(sailor.Bag[sailor.Key].Kind) || sailor.Health.Disabled || HandsBusy(id,sailor) ||
                Hull.Stroke(id)>0 || Repairing(id)) return state;
            state.Tool=sailor.Bag[sailor.Key].Kind;
            state.Glass=state.Tool==Item.Spyglass && (sailor.Input.Buttons&GuardButton)!=0 &&
                Time.time-sailor.LastInput<=.25f;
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
            var tool=busy || helm || steering ? Item.Empty : sight.Tool;
            rig.Spyglass(tool==Item.Spyglass,sight.Glass,sight.Pitch);
            rig.CarryTool(tool);
        }
    }
}
