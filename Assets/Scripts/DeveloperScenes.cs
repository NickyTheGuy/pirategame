using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    internal enum DeveloperScene { Game, IslandView, FleetDock, OpenOcean, GunneryRange, BoardingDrill, Duel, CombatMoves }

    public sealed partial class DeckSession
    {
        // Camera visits borrow the current voyage. The practice setups
        // own their crew, collision targets and combat state for a whole session.
        DeveloperScene sessionScene = DuelLaunch ? DeveloperScene.Duel :
            HasFlag("-combatMoves") ? DeveloperScene.CombatMoves :
            HasFlag("-boardingDrill") ? DeveloperScene.BoardingDrill :
            HasFlag("-mooredDrill") ? DeveloperScene.GunneryRange : DeveloperScene.Game;

        internal DeveloperScene CurrentScene => Surveying ? windward.View : sessionScene;
        internal const Key SurveyKey = Key.F6;

        // The same key returns from any camera view to its underlying session.
        internal DeveloperScene? SurveyShortcutTarget
        {
            get
            {
                if (!solo || DuelMode || RehearsingCombat || !windward || !eyes || InMenu || Shipyard.IsOpen || Carrying ||
                    WorkingCaptain(LocalId) || Hull.Lost || LocalHealth.Disabled || LocalGun >= 0 || atStation)
                    return null;
                return Surveying ? sessionScene : DeveloperScene.IslandView;
            }
        }

        static bool IsView(DeveloperScene scene) => scene is DeveloperScene.IslandView or
            DeveloperScene.FleetDock or DeveloperScene.OpenOcean;

        internal bool CanVisit(DeveloperScene scene)
        {
            if (!solo || !Playing || !windward || !eyes || MenuVisible || Shipyard.IsOpen) return false;
            if (!IsView(scene) || sessionScene != DeveloperScene.Game || Surveying) return true;
            return !Carrying && !WorkingCaptain(LocalId) && !Hull.Lost && !LocalHealth.Disabled &&
                LocalGun < 0 && !atStation && !InventoryOpen;
        }

        internal void VisitScene(DeveloperScene scene)
        {
            if (!CanVisit(scene) || CurrentScene == scene) return;
            var next = IsView(scene) ? DeveloperScene.Game : scene;
            if (next != sessionScene)
            {
                // Tear down the old mode before choosing the next one. Only
                // local sessions enter here, so network handlers stay intact.
                bool panel = DeveloperOpen;
                Range.SetMooredDrill(next == DeveloperScene.GunneryRange);
                Leave();
                sessionScene = next;
                DeveloperOpen = panel;
                Play(true, true);
            }
            if (IsView(scene))
            {
                LowerHandTools();
                windward.BeginSurvey(eyes,view,scene);
            }
            else if (Surveying) windward.EndSurvey();
        }
    }
}
