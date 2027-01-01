using System.Collections.Generic;
using Unity.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    public sealed partial class DeckSession : MonoBehaviour
    {
        const string InputMessage = "deck.input";
        const string FleetMessage="deck.fleet";
        const string PatrolMessage = "deck.patrol";
        internal PatrolBattery Enemy { get; private set; }
        const string CutMessage = "deck.cuts";
        int sentRevision;
        const string StateMessage = "deck.crew";
        const string GunMessage = "deck.cannon";
        internal const float EyeHeight = 1.65f;
        // Held inputs survive multiple physics ticks and are sampled again each frame.
        const byte HeldMask = HullDamage.Repair | HullDamage.Bail | DeckLayout.Sprint | DeckLayout.Crouch |
            ReviveButton | GuardButton;

        struct Command
        {
            public Vector2 Move;
            public float Yaw, Pitch;
            public byte Buttons;
            public int RepairTarget;
        }

        struct Pose
        {
            public Vector3 Feet;
            public float Yaw, Lowered;
            public Vector3 Eye => Feet + Vector3.up * (EyeHeight - Lowered);
        }

        class Sailor
        {
            public readonly Inventory Bag = Inventory.Sailor();
            public Purse Purse = new();
            public int SentSilver = -1;
            public byte Outfit;
            public ulong Look;
            public ulong Attire => Look&WeaponKit.Clothes;
            public ushort Strap;
            public int SentBag = -1, SentChest = -1, SentCargo = -1;
            public bool SentShelves;
            public byte SentPlankSpace;
            public Pose Pose;
            public Vector3 BeforeHelm;
            public CharacterHealth Health;
            public SailorAudio.Track Sounds;
            public StepTrack Steps;
            public Command Input;
            public Treatment Aid;
            public float BucketStroke;
            public float LastInput;
            public uint InputSent,InputReceived;
            public double LastContact,NextRefresh;
            public bool SlowPeer;
            public DeckLayout.Motion Motion;
            public PirateWalk Walk;
            public DeckView.Shipmate Figure;
            public Transform Model => Figure?.Root;
            public int Key=-1, Shots, Thrusts;
            public int NextStroke, NextTake, NextGuard;
            public BladeContact Contact;
            public float MeleeCooldown;
            public FirearmInput? Buffered;
            public MeleeImpact Impact;
            public Vector3 ThrustAim;
            public Backstep Kick;
            public PistolSurface LastHit;
            public FirearmState Weapon;
            public FirearmView Display;
        }

        readonly Dictionary<ulong, Sailor> crew = new();
        NetworkManager network;
        Camera eyes;
        internal SailorAudio Reactions { get; private set; }
        int receivedWatch;
        internal bool WatchReady(int ship) => solo || (receivedWatch & (1<<ship))!=0;
        internal bool DeckReady => solo || crew.ContainsKey(LocalId);
        DeckView view;
        DamageControl damage;
        internal int AimedCut => damage ? damage.Target(new Ray(eyes.transform.position,eyes.transform.forward)) : 0;
        bool AimedMast => damage && damage.AtMast(new Ray(eyes.transform.position,eyes.transform.forward));
        internal bool FocusedRepair => AimedMast && (damage.AtBrokenMast && ShipPlanks>0 ||
            damage.Canvas.CanvasDamage && ShipLinen>0) || AimedCut!=0 && ShipPlanks>0;
        // Only totals travel to sailors out of reach of the sea chest.
        ushort remotePlanks, remoteLinen;
        internal int ShipPlanks => solo || network.IsServer ? Chest.SupplyCount(Item.Planks) : remotePlanks;
        internal int ShipLinen => solo || network.IsServer ? Chest.SupplyCount(Item.Linen) : remoteLinen;
        Command command;
        const float StartPitch = 9;
        float pitch = StartPitch;
        float nextSend;
        bool snapshotDue;
        readonly List<ulong> snapshotRecipients=new();
        readonly int[] nextWatchSlice=new int[PatrolBrig.Count];
        bool walkTest;
        JackalWalkTest route;
        float joinedAt;
        bool sawJump, sawWalk;
        bool solo;
        bool repairPreview;
        float nextDrill;
        int drillZone = 4;
        ulong drillId;
        float remoteStroke;
        DamagePlaytest damageTest;
        public HullDamage Hull { get; private set; } = new();
        public bool CanDrill => solo || repairPreview;
        internal float LocalStroke => solo ? Hull.Stroke(LocalId) : remoteStroke;
        internal Vector3 LocalFeet => crew.TryGetValue(LocalId, out var me) ? me.Pose.Feet : DeckLayout.Spawn(LocalId);
        internal bool Working(int index) => Hull.Sections[index].Worker == LocalId;
        public bool Playing { get; private set; }
        bool paused;
        public bool InMenu { get => paused || InventoryOpen; set => paused=value; }
        // The local player can move again while the last of the ink is lifting.
        internal bool Resuming { get; set; }
        internal bool DrawingVisible => (paused || Resuming) && !InventoryOpen;
        internal bool Arriving { get; set; }
        // Duel clients receive a round snapshot instead of a voyage roster.
        internal bool ViewReady => DuelMode ? duel.State.Round > 0 : CrewReady;
        internal bool MenuVisible => InMenu || Resuming || Arriving;
        internal bool DebugShotGuide { get; set; } // Local display only, reset on application exit.
        internal bool ShowFps { get; set; }
        bool atStation;
        internal PatrolRange Range { get; private set; }
        public GunBattery Battery { get; private set; }
        void OnDestroy()
        {
            if(boardingArms) Destroy(boardingArms);
            foreach(var sailor in crew.Values) sailor.Display?.Dispose();
            if(carryMesh) Destroy(carryMesh);
            Spyglass?.Dispose();
            if (inventorySettings) Destroy(inventorySettings);
            ToolView?.Dispose();
            if (windward) Destroy(windward.gameObject);
            if(serverBoat) CloseBoat();
            else
            {
                if(ocean!=null) Range.UseHull(ocean.Original);
                Range?.Close();
            }
            simulationHull?.Dispose();
        }
        public int LocalGun => Playing ? Battery.Held(LocalId) : -1;
        static bool BetweenDecks(Vector3 p) => p.y < 0 && p.y > DeckLayout.Hold;
        public int NearbyGun => Playing && !BoardingActive && !StationLocked && crew.TryGetValue(LocalId, out var me)
            ? Battery.Nearest(me.Pose.Feet) : -1;
        internal bool Surveying => solo && windward && windward.Flying;
        int developerClosed = -1;
        bool developerOpen, releasePanelKey;
        internal bool DeveloperOpen
        {
            get => developerOpen;
            set
            {
                developerOpen = value;
                if (value) return;
                developerClosed = Time.frameCount;
                releasePanelKey = Keyboard.current?.dKey.isPressed == true;
            }
        }
        internal bool UsingDeveloperPanel => developerOpen || releasePanelKey || developerClosed == Time.frameCount;
        public bool StationLocked => UsingDeveloperPanel || DuelMode || Surveying || Piloting || atStation || LocalGun >= 0 || Hull.Lost || LocalHealth.Disabled || WorkingCaptain(LocalId);
        public bool IsSolo => solo;

        public Shipwright.ShipwrightPreview Shipyard { get; private set; }

        public bool TryRefit(Shipwright.Refit plan)
        {
            if (!OnJackal || !Playing || !solo || Carrying || BoardingActive || Hull.Lost || LocalHealth.Disabled || Piloting || LocalGun>=0 || !crew.TryGetValue(LocalId,out var sailor)) return false;
            var p=sailor.Pose.Feet;
            if (BetweenDecks(p) || !DeckLayout.StationClear(p.x,p.z,p.y<0,plan.EmptyMask)) return false;
            if (!Chest.ResizeLoot(plan.Totals().Crates)) return false;
            Battery.Fit(plan);
            Range.JackalHull.Fit(plan);
            sailing.Fitted = Range.JackalHull.Drive;
            Hull.Fit(plan);
            if(view) view.Fit(plan);
            return true;
        }

        public void SetStationLock(bool locked)
        {
            atStation = locked;
            command.Move = Vector2.zero;
            command.Buttons = 0;
            nextSend = 0;
        }

        internal int LocalFace => WardrobeItems.PlayerFace(LocalId);
        ulong LocalId => solo ? 1UL : network.LocalClientId;

        internal IEnumerable<object> Begin(NetworkManager manager, bool opening)
        {
            network = manager;
            SeaWind.Apply(SeaWind.Default.Snapshot);
            var banks = opening ? WindwardMap.Prepare() : null;
            var watch = opening ? Resources.LoadAsync<GameObject>("EnemyCrew") : null;
            Melee.Knockback=!HasFlag("-noMeleeKnockback");
            // Keep the audio sources and mixing in the test, silence only this player.
            if (HasFlag("-mute"))
            {
                AudioListener.volume = 0;
                Debug.Log($"Muted player. Listener volume={AudioListener.volume}");
            }
            Range = new PatrolRange(healthDrill || splinterDrill || HasFlag("-musketTest") || HasFlag("-hitTest") || HasFlag("-mooredDrill") || HasFlag("-brigTest") ||
                HasFlag("-cannonTest") || HasFlag("-sailTest") || HasFlag("-crewTest") || HasFlag("-fleetBoard") || liveBoardTest);
            foreach (var step in Range.Build(opening)) yield return step;
            Range.JackalHull.CheckCrew = CheckCrew;
            Range.JackalHull.Deck=this;
            Battery = new GunBattery(Range);
            Watch = new CrewWatch(this);
            Enemy = new PatrolBattery();
            if(manager.IsServer && UseWarships) Range.Deploy(PatrolChoice);
            if(manager.IsServer && !DuelMode && !LegacyServer) ocean=new SharedOcean(this);
            network.OnConnectionEvent += Connection;
            if(network.IsServer && HasFlag("-coverTest")) StartCoroutine(CoverServer());
            repairPreview = network.IsServer && HasFlag("-repairPreview");
            if (network.IsServer && HasFlag("-windTest")) StartCoroutine(WindTest());
            if (network.IsServer) yield break;
            walkTest = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-walkTest");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) yield break;
            yield return null;
            eyes = Camera.main;
            Reactions=new SailorAudio(eyes.transform);
            deckMix=new DeckMix(this);
            yield return null;
            view = gameObject.AddComponent<DeckView>();
            view.Create(eyes);
            yield return null;
            if (watch != null && !watch.isDone) yield return watch;
            var guns = gameObject.AddComponent<GunView>();
            foreach (var step in guns.Initialize(this, view, eyes)) yield return step;
            steel=new GameObject("Melee effects").AddComponent<GunEffects>();
            steel.transform.SetParent(transform,false);
            damage = gameObject.AddComponent<DamageControl>();
            damage.Initialize(this);
            Shipyard=gameObject.AddComponent<Shipwright.ShipwrightPreview>();
            Shipyard.Initialize(this);
            InitInventory();
            yield return null;
            displayHands=new CrewDisplay(transform);
            gameObject.AddComponent<BoardingView>().Initialize(this,view.Ship);
            Leave();
            guns.enabled = true;
            if (opening)
            {
                if (!banks.IsCompleted) yield return new WaitUntil(() => banks.IsCompleted);
                ShowIslands(banks.GetAwaiter().GetResult());
                yield return null;
            }
        }

        public void RegisterMessages()
        {
            if(DuelMode) { RegisterDuel(); return; }
            if(ocean!=null) { ocean.Register(); return; }
            network.CustomMessagingManager.RegisterNamedMessageHandler(network.IsServer ? PrizeAction : PrizeState,
                network.IsServer ? ReceiveCargoAction : ReceiveCargo);
            network.CustomMessagingManager.RegisterNamedMessageHandler(network.IsServer ? MoveMessage : BagMessage,
                network.IsServer ? ReceiveMove : ReceiveBag);
            network.CustomMessagingManager.RegisterNamedMessageHandler(network.IsServer ? Orders : Manifest,
                network.IsServer ? TakeOrder : ReadRoster);
            if (network.IsServer)
            {
                network.CustomMessagingManager.RegisterNamedMessageHandler(FirearmRequest, ReceiveFirearm);
                network.CustomMessagingManager.RegisterNamedMessageHandler(InputMessage, ReceiveInput);
                network.CustomMessagingManager.RegisterNamedMessageHandler(GunMessage, ReceiveGun);
                network.CustomMessagingManager.RegisterNamedMessageHandler(HelmMessage, ReceiveHelm);
                network.CustomMessagingManager.RegisterNamedMessageHandler(GrappleMessage, ReceiveGrapple);
            }
            else
            {
                network.CustomMessagingManager.RegisterNamedMessageHandler(FirearmReport, ReceiveDischarge);
                network.CustomMessagingManager.RegisterNamedMessageHandler(SoundMessage, ReceiveSound);
                network.CustomMessagingManager.RegisterNamedMessageHandler(StateMessage, ReceiveCrew);
                network.CustomMessagingManager.RegisterNamedMessageHandler(FleetMessage,ReceiveFleet);
                network.CustomMessagingManager.RegisterNamedMessageHandler(CutMessage, ReceiveCuts);
                network.CustomMessagingManager.RegisterNamedMessageHandler(TimberMessage,ReceiveTimber);
                network.CustomMessagingManager.RegisterNamedMessageHandler(PatrolMessage, ReceivePatrol);
                RegisterFleetClient();
            }
        }

        public void Leave()
        {
            savePurses=null;
            ClearCompany();
            // Initialization also calls Leave. Only suppress station input
            // for the frame of a real panel close, never on an unopened voyage.
            if(DeveloperOpen) DeveloperOpen = false;
            if(DuelMode) EndDuel();
            cameraKick=Quaternion.identity;
            meleeSuspended=false;
            if(steel) steel.ClearMelee();
            ClearShips();
            ResetInventory();
            ResetRumView();
            if(firstPerson!=null) firstPerson.Root.gameObject.SetActive(false);
            cargo.Reset();
            ConfigureBoarding(null);
            System.Array.Clear(trips,0,trips.Length);
            prizeStep=0;
            receivedShelves=false;
            HideCargo();
            fight=default;
            rackRoom=roomTime=0;
            presented=default;
            boardingMoving=false;
            boardingTransit=0;
            crossing=default;
            EndTitleView();
            if (windward) { windward.EndSurvey(); windward.gameObject.SetActive(false); }
            if (view) view.SetArchipelago(null);
            Playing = solo = InMenu = Resuming = Arriving = atStation = false;
            Hull = new HullDamage();
            damageTest = null;
            remoteStroke = nextDrill = 0;
            remotePlanks = remoteLinen = 0;
            drillZone = 4;
            drillId = 0;
            repairPreview = false;
            Reactions?.Clear();
            deckMix?.Clear();
            receivedWatch=0;
            RestartTimber();
            EndPractice();
            bullets.Clear();
            Range.Reset();
            Enemy = new PatrolBattery();
            Battery = new GunBattery(Range);
            if (Shipyard) Shipyard.ResetVoyage();
            ResetHands();
            sailing = new Sailing();
            SeaWind.Apply(SeaWind.Default.Snapshot);
            aligned = chase = false;
            if (view)
            {
                view.FitHull(null);
                GetComponent<GunView>().SwitchBattery();
                deckWalk=null;
                view.Fit(new Shipwright.Refit());
                Sea = new Ocean.Frame(default);
                view.ShowVoyage(default, Sea);
            }
            foreach (var sailor in crew.Values)
            {
                sailor.Display?.Dispose();
                if (sailor.Model) Destroy(sailor.Model.gameObject);
            }
            crew.Clear();
            if (!eyes) return;
            RefreshCursor();
            eyes.fieldOfView = Options.Fov;
            eyes.transform.SetPositionAndRotation(new Vector3(-1.55f, 1.85f, -5.8f), Quaternion.Euler(6, -3, 0));
        }

        WindwardMap windward;
        bool titleView;
        // Also true for the initial render under opaque paper, before play starts.
        internal bool ShowingDeck => !titleView;

        void ShowIslands(WindwardMap.Banks banks = null)
        {
            if (!windward)
            {
                windward = new GameObject("Windward chart").AddComponent<WindwardMap>();
                windward.Load(this, banks);
            }
            windward.gameObject.SetActive(true);
            view.SetArchipelago(windward);
        }

        internal void FrameTitle(float seconds, bool prepareDeck)
        {
            if (!titleView)
            {
                ShowIslands();
                windward.Follow(Sea);
                if (prepareDeck)
                {
                    // Warm the same materials and view as a new voyage without
                    // spawning a sailor or starting the simulation.
                    eyes.transform.SetPositionAndRotation(Spawn(1).Feet + Vector3.up * EyeHeight,
                        Quaternion.Euler(StartPitch, 0, 0));
                    return;
                }
                windward.ShowTitleShore(true);
                titleView = true;
            }
            windward.LookToShore(eyes, view, seconds);
        }

        void EndTitleView()
        {
            if (!titleView) return;
            titleView = false;
            view.EndSurvey();
            windward.ShowTitleShore(false);
            eyes.fieldOfView = Options.Fov;
            eyes.transform.SetPositionAndRotation(new Vector3(-1.55f, 1.85f, -5.8f), Quaternion.Euler(6, -3, 0));
            view.ShowVoyage(default, Sea);
        }

        public void Play(bool offline) => Play(offline, false);

        void Play(bool offline, bool restart)
        {
            EndTitleView();
            solo = offline;
            if (restart)
            {
                if (sessionScene == DeveloperScene.Game || sessionScene == DeveloperScene.BoardingDrill)
                    Range.Deploy();
            }
            else if(solo && UseWarships) Range.Deploy(PatrolChoice,PatrolBoard);
            if (solo && view) ShowIslands();
            else if (windward)
            {
                windward.gameObject.SetActive(false);
                view.SetArchipelago(null);
            }
            if (solo) CrewReady=true;
            Playing = true;
            command = default;
            route = null;
            pitch = StartPitch;
            joinedAt = nextSend = Time.time;
            sawJump = sawWalk = false;
            if (solo)
            {
                crew[LocalId] = JoinDeck(LocalId);
                OpenSoloPurse(crew[LocalId]);
                // Restarts from Developer Options must not replay startup flags
                // or recursively launch an automated test.
                if (restart)
                {
                    helmTest = freeTestCursor = false;
                    if (DuelMode) BeginDuel();
                    else if (sessionScene == DeveloperScene.CombatMoves) StartCoroutine(CombatRehearsal());
                    else
                    {
                        if (sessionScene == DeveloperScene.BoardingDrill) StageBoardingPractice();
                        eyes.transform.SetPositionAndRotation(crew[LocalId].Pose.Feet + Vector3.up * EyeHeight,
                            Quaternion.Euler(pitch,command.Yaw,0));
                        RefreshCursor();
                    }
                    return;
                }
                StaffPlaytest();
                if(HasFlag("-gunAction") && HasFlag("-fullWatch")) StartGunneryPass();
                if(HasFlag("-fullWatch"))Watch.Sync(Hands,Battery,Hull);
                if(HasFlag("-wardrobeTest")) StageWardrobe(LocalId);
                else if(StrapTrial) StageStraps(LocalId);
                else if(ClothingTrial) StageClothing(LocalId);
                Debug.Log("Solo voyage started");
                if (view && HasFlag("-sceneMenuTest")) StartCoroutine(CheckSceneMenu());
                if(view && HasFlag("-coverTest")) StartCoroutine(CoverTest());
                if(view && HasFlag("-dockTest")) StartCoroutine(DockTest());
                if(view && HasFlag("-fleetRigTest")) StartCoroutine(FleetRigTest());
                if(view && liveBoardTest) StartCoroutine(LiveBoardTest());
                if(view && HasFlag("-fleetBoard")) StartCoroutine(FleetBoardTest());
                if(view && HasFlag("-boardingMatrix")) StartCoroutine(BoardingMatrix());
                if(view && HasFlag("-fleetService")) StartCoroutine(FleetServiceTest());
                if (view && HasFlag("-floodDrill"))
                {
                    FaceHold();
                    Hull.ReadWater(60);
                }
                if (HasFlag("-repairPreview")) Drill(crew[LocalId].Pose.Feet);
                if (System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-jackalTest"))
                    route = new JackalWalkTest();
            }
            if(DuelMode) { BeginDuel(); return; }
            if(solo && view && sessionScene == DeveloperScene.CombatMoves)
            {
                StartCoroutine(CombatRehearsal());
                return;
            }
            bool frameTest = solo && view && HasFlag("-frameTest");
            freeTestCursor = frameTest || crouchTest || (solo && (HasFlag("-flagTest") || HasFlag("-meleeTest")));
            bool broadside = HasFlag("-broadsideTest");
            bool patrolTest = broadside || HasFlag("-patrolTest");
            helmTest = frameTest || patrolTest || HasFlag("-helmTest") || HasFlag("-anchorTest");
            if (HasFlag("-windTest"))
            {
                helmTest = true;
                StartCoroutine(WindTest());
            }
            else if (frameTest) StartCoroutine(FrameTest());
            else if (patrolTest) StartCoroutine(PatrolTest(broadside));
            else if (helmTest) StartCoroutine(HelmTest());
            if(lootTest) StartCoroutine(CargoTrial());
            if(deliveryTest) StartCoroutine(DeliveryChecks());
            if(sprintTest) StartCoroutine(SprintTrial());
            if(crouchTest) StartCoroutine(CrouchTrial());
            if(solo && (HasFlag("-goodsTest") || HasFlag("-goodsDrill") ||
                HasFlag("-salvageTest") || HasFlag("-salvageDrill"))) StartCoroutine(GoodsTrial());
            if(lootDrill && solo) command.Yaw=90;
            if (HasFlag("-fleetTest")) StartCoroutine(FleetTest());
            if(solo && (PatrolBoard || HasFlag("-boardingDrill") || HasFlag("-pairedBoardingDrill") || HasFlag("-soloBoardingDrill")))
                StartCoroutine(StartKiteDrill());
            if(solo && view && HasFlag("-gunCrewTest")) StartCoroutine(GunCrewTest());
            if(!solo && view && gunNet) StartCoroutine(GunClient());
            if(HasFlag("-warshipTest")) StartCoroutine(WarshipTest());
            if(!solo && (companyTest || moraleTest)) StartCoroutine(CompanyTrial());
            if(moraleTest) StartCoroutine(MoraleTrial());
            if (HasFlag("-boardingTest")) StartCoroutine(BoardingTrial());
            if (solo && view && Application.isBatchMode && HasFlag("-voyageFilm")) StartCoroutine(VoyageFilm());
            if (pairedBoardingTest)
                StartCoroutine(PairedBoardingTrial());
            if (solo && HasFlag("-tacticsTest")) StartCoroutine(TacticsChecks());
            if (solo && HasFlag("-trafficTest")) StartCoroutine(TrafficChecks());
            if (solo && HasFlag("-grappleTest")) StartCoroutine(GrappleChecks());
            if(reviveTest || solo && (HasFlag("-reviveDrill") || physicianTest)) StartCoroutine(ReviveTrial());
            if (healthDrill) StartCoroutine(HealthTest());
            if (splinterDrill) StartCoroutine(SplinterTest());
            if (HasFlag("-inventoryTest")) StartCoroutine(InventoryTest());
            if (solo && HasFlag("-silverTest")) StartCoroutine(SilverTrial());
            if (!solo && view && HasFlag("-heldToolTest")) StartCoroutine(HeldToolTest());
            if (solo && view && HasFlag("-compassTest")) StartCoroutine(CompassTest());
            if (view && HasFlag("-spyglassTest")) StartCoroutine(solo ? SpyglassTest() : SpyglassCrewTest());
            if (HasFlag("-clothingTest")) StartCoroutine(ClothingTest());
            if (HasFlag("-wardrobeTest")) StartCoroutine(WardrobeTest());
            if (HasFlag("-strapTest")) StartCoroutine(StrapTest());
            if (HasFlag("-pistolTest")) StartCoroutine(PistolTest());
            if (solo && (HasFlag("-meleeTest") || HasFlag("-bayonetDrill") || HasFlag("-cutlassTest") || HasFlag("-musketTest") || HasFlag("-hitTest") ||
                HasFlag("-fallTest") || HasFlag("-riflemanDrill")))
                PracticeOnDeck(HasFlag("-riflemanDrill"));
            if (solo && HasFlag("-fallTest")) StartCoroutine(FallTest());
            if (HasFlag("-hitTest")) StartCoroutine(HitTest());
            if (solo && HasFlag("-wardrobeStudy")) StartCoroutine(WardrobeStudy());
            if(solo && view && (HasFlag("-reloadDrill") || HasFlag("-reloadFit"))) StartCoroutine(ReloadDrill());
            else if(solo && view && (HasFlag("-watchDrill") || HasFlag("-watchFit"))) StartCoroutine(WatchDrill());
            if (solo && view && HasFlag("-cargoStudy")) StartCoroutine(CargoStudy());
            if (solo && HasFlag("-riflemanTest")) StartCoroutine(RiflemanTest());
            if (HasFlag("-cutlassTest")) StartCoroutine(CutlassTest());
            if (solo && view && HasFlag("-meleeTest")) StartCoroutine(MeleeTest());
            if(solo && view && HasFlag("-deckAudioTest")) StartCoroutine(CheckDeckSounds());
            if(solo && HasFlag("-audioDrill"))
            {
                SetBoardingDrill();
                command.Yaw=26;
            }
            if (solo && HasFlag("-rifleFireDrill"))
            {
                ClosePass();
                if (HasFlag("-rifleFireTest")) StartCoroutine(MovingPassTest());
            }
            else if (rifleTest) StartCoroutine(RifleFireTest());
            if (HasFlag("-musketTest")) StartCoroutine(MusketTest());
            if (HasFlag("-crewTest")) StartCoroutine(CrewPlaytest.Run(this,view));
            if (solo && HasFlag("-watchTest")) StartCoroutine(WatchTest());
            if (HasFlag("-sailTest")) StartCoroutine(SailPlaytest.Run(this, view));
            if (solo && view && HasFlag("-flagTest")) StartCoroutine(SailPlaytest.Flag(this, view));
            if (HasFlag("-skipTest")) StartCoroutine(CannonPlaytest.Skip(this, view));
            if (HasFlag("-brigTest")) StartCoroutine(CannonPlaytest.Brig(this, view));
            if (HasFlag("-damageTest"))
            {
                damageTest = new DamagePlaytest(this,view);
                StartCoroutine(damageTest.Run());
            }
            if (solo && view && System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-refitTest"))
                StartCoroutine(Shipwright.RefitPlaytest.Run(this,view));
            if (System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-cannonTest"))
                StartCoroutine(CannonPlaytest.Run(this, view));
            if (eyes)
            {
                eyes.transform.SetPositionAndRotation(Spawn(LocalId).Feet + Vector3.up * EyeHeight,
                    Quaternion.Euler(pitch, 0, 0));
                RefreshCursor();
            }
            if (solo && windward && view && (HasFlag("-survey") || HasFlag("-surveyTest")))
            {
                HelmView();
                windward.BeginSurvey(eyes,view);
                if (HasFlag("-surveyTest")) StartCoroutine(SurveyTest());
            }
        }

        static Pose Spawn(ulong id) => new Pose { Feet = DeckLayout.Spawn(id) };
        static bool HasFlag(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(),name) >= 0;

        // Only authoritative hit resolution can supply the point, strength and voyage-unique impact ID.
        public bool HitHull(ulong impactId, Vector3 localPoint, int strength, float normalPower = 0,
            float aboveSea = 0, Vector3 normal = default, float? impactTime = null)
        {
            if (!solo && !(network.IsServer && network.IsListening)) return false;
            if (!Hull.Hit(impactId,localPoint.x,localPoint.z,strength,localPoint.y,normalPower,aboveSea,
                normal.x,normal.y,normal.z,impactTime)) return false;
            if (Hull.Lost) EndStations();
            return true;
        }

        // Only the local voyage can be reset. Drill servers keep their existing
        // authority and send individual practice impacts through crew input.
        internal void SetPracticeHits(int hits)
        {
            if (!solo || !Playing || DuelMode || hits < 0 || hits == Hull.PracticeHits) return;
            if (hits > 0)
            {
                Hull.SetPracticeHits(hits, view ? view.WaterlineOffset : 0);
                return;
            }
            bool sunk = Hull.Lost;
            Hull = Hull.Restored();
            command.RepairTarget = 0;
            if (!sunk) return;
            sailing.Ship.Foundering = 0;
            sailing.Ship.Motion = sailing.Ship.Response = Vector3.zero;
            aligned = false;
            chase = true; // Leave the wreck camera through the normal helm exit.
            RefreshCursor();
        }

        void Drill(Vector3 feet)
        {
            if (!CanDrill || Time.time < nextDrill || Hull.Lost) return;
            nextDrill = Time.time + (solo ? .35f : 3f);
            if (drillId==0 && HasFlag("-criticalTest") && (repairPreview || HasFlag("-damageTest")))
            {
                HitHull(ulong.MaxValue-drillId++,new Vector3(2,-1.59f,HullDamage.Station(4)),25,.97f,-.12f);
                return;
            }
            if(!OnJackal)
            {
                float z=Mathf.Clamp(feet.z,-Vessel.length*.29f,Vessel.length*.29f);
                var side=feet.x<0 ? -1 : 1;
                HitHull(ulong.MaxValue-drillId++,new Vector3(side*(Vessel.HalfWidth(z)-.16f),
                    Ocean.Level-ShipWaterline-.19f,z),HullDamage.DrillDamage,.8f,-.19f,side*Vector3.right);
                return;
            }
            int index = HullDamage.WithinReach(feet.x,feet.y,feet.z);
            if (index < 0) index = drillZone;
            drillZone = (index + 1) % HullDamage.Count;
            HitHull(ulong.MaxValue - drillId++,new Vector3(HullDamage.Side(index)*2,-1.59f,HullDamage.Station(index)),
                HullDamage.DrillDamage);
        }

        void Connection(NetworkManager sender, ConnectionEventData e)
        {
            if (solo) return;
            if(ocean!=null) { ocean.Connection(e); return; }
            if (sender.IsServer && e.EventType == ConnectionEvent.ClientConnected)
            {
                if (crew.Count == 0 && Hull.Lost)
                {
                    ResetHands();
                    ResetInventory();
                    Hull = new HullDamage();
                    bullets.Clear();
                    Range.Reset();
                    Enemy = new PatrolBattery();
                    Battery = new GunBattery(Range);
                    sailing = new Sailing();
                    drillId = 0;
                    drillZone = 4;
                    nextDrill = 0;
                }
                RestartTimber(); // Include the complete plank history for a new sailor.
                nextRoster=0;
                crew[e.ClientId] = JoinDeck(e.ClientId);
                if(networkTrial && crew.Count==1 && Range.Timber(5).Cuts.Count==0) StageTimber();
                crew[e.ClientId].LastContact=Time.realtimeSinceStartupAsDouble;
                if(DuelMode)
                {
                    if(crew.Count==1) ResetDuel(e.ClientId);
                    else crew[e.ClientId].Pose=Observer();
                    return;
                }
                if (HasFlag("-inventoryTest")) StageRepairTest(e.ClientId);
                if (HasFlag("-wardrobeTest")) StageWardrobe(e.ClientId);
                else if (StrapTrial) StageStraps(e.ClientId);
                else if (ClothingTrial) StageClothing(e.ClientId);
                if (HasFlag("-musketTest") || HasFlag("-cutlassTest")) crew[e.ClientId].Pose.Feet=new Vector3(1,DeckLayout.Hold,
                    crew.Count==1 ? 1.41f : 2.83f);
                if (HasFlag("-musketTest") && crew.Count==2) StageStockTarget();
                if (repairPreview && drillId == 0) Drill(crew[e.ClientId].Pose.Feet);
            }
            if (e.EventType == ConnectionEvent.PeerDisconnected ||
                e.EventType == ConnectionEvent.ClientDisconnected)
            {
                if (sender.IsServer)
                {
                    sailing.Release(e.ClientId);
                    Battery.Release(e.ClientId);
                    Hull.Release(e.ClientId);
                    // A reconnect has no identity proof. Keep the outfit and retire its access.
                    foreach(var hire in Hands.Roster)
                        if(hire.Owner==e.ClientId) hire.Owner=ulong.MaxValue;
                }
                if (crew.Remove(e.ClientId, out var sailor))
                {
                    if(sender.IsServer) SetDown(cargo.Load(e.ClientId),sailor.Pose.Feet,sailor.Pose.Yaw);
                    sailor.Display?.Dispose();
                    if(sailor.Model) Destroy(sailor.Model.gameObject);
                    if(DuelMode && sender.IsServer && e.ClientId==duel.State.Captain)
                        foreach(var next in crew.Keys) { ResetDuel(next); break; }
                }
            }
        }

        public void GunCommand(int index, GunBattery.Action kind, float traverse = 0, float elevation = 0)
        {
            if (!Playing || InMenu || atStation || LocalHealth.Disabled || index < 0 || index >= Battery.Guns.Length) return;
            var request = new GunBattery.Request
            {
                Index = index, Kind = kind, Turn = Battery.Guns[index].Turn,
                Traverse = traverse, Elevation = elevation
            };
            if (solo) ApplyGun(LocalId, request);
            else if (network.IsConnectedClient)
            {
                using var packet = new FastBufferWriter(32, Allocator.Temp);
                packet.WriteValueSafe(request);
                network.CustomMessagingManager.SendNamedMessage(GunMessage, NetworkManager.ServerClientId,
                    packet, NetworkDelivery.ReliableSequenced);
            }
        }

        void ReceiveGun(ulong id, FastBufferReader reader)
        {
            if (!reader.TryBeginRead(FastBufferWriter.GetWriteSize<GunBattery.Request>())) return;
            reader.ReadValueSafe(out GunBattery.Request request);
            ApplyGun(id, request);
        }

        void ApplyGun(ulong id, GunBattery.Request request)
        {
            if (cargo.Load(id)!=null || BoardingActive || sailing.Ship.Pilot == id || Hull.Lost || !crew.TryGetValue(id, out var sailor) ||
                sailor.Health.Disabled || BetweenDecks(sailor.Pose.Feet)) return;
            if (!Battery.Apply(id, sailor.Pose.Feet, request, AuthorityFrame)) return;
            if (request.Kind == GunBattery.Action.Take || request.Kind == GunBattery.Action.Leave)
            {
                Hull.Release(id);
                sailor.Input.Move = Vector2.zero;
                sailor.Input.Buttons = 0;
                sailor.Pose.Lowered = 0;
            }
        }

        void ReceiveInput(ulong id, FastBufferReader reader)
        {
            if (!crew.TryGetValue(id, out var sailor) || !reader.TryBeginRead(21)) return;
            // Even a stationary or incapacitated player sends an input heartbeat.
            sailor.LastContact=Time.realtimeSinceStartupAsDouble;
            if(sailor.Health.Disabled) return;
            reader.ReadValueSafe(out Vector2 move);
            reader.ReadValueSafe(out float yaw);
            reader.ReadValueSafe(out float tilt);
            if(!(Mathf.Abs(tilt)<=85)) return;
            reader.ReadValueSafe(out byte buttons);
            reader.ReadValueSafe(out int repairTarget);
            if (!(move.sqrMagnitude <= 1.01f && Mathf.Abs(yaw) <= 360)) return;
            sailor.Input = new Command { Move = move, Yaw = yaw, Pitch=tilt, Buttons = buttons, RepairTarget = repairTarget };
            sailor.LastInput = Time.time;
            if(TimingBoarding && reader.TryBeginRead(sizeof(uint)))
            {
                reader.ReadValueSafe(out sailor.InputSent);
                sailor.InputReceived=ClockMillis;
            }
        }

        void FixedUpdate()
        {
            if(steppingMatrix) return;
            if(solo && liveBoardTest) return;
            if(ocean!=null) { ocean.Tick(); return; }
            if(DuelMode) { FixedDuel(); return; }
            if (solo)
            {
                if (Surveying || gunCrewStudy) return;
                if (InMenu || (Shipyard && Shipyard.IsOpen))
                {
                    Hull.Release(LocalId);
                    crew[LocalId].Aid=default;
                    command.Buttons = 0;
                    return;
                }
                var player = crew[LocalId];
                if (route != null)
                    route.Tick(player.Pose.Feet, ref command.Move, ref command.Buttons, ref command.Yaw, ref pitch);
                if((command.Buttons & ReviveButton)!=0) command.Pitch=pitch;
                player.Input = command;
                player.LastInput = Time.time;
                command.Buttons &= HeldMask;
            }
            else if (!network.IsServer || !network.IsListening) return;
            if(reviveTest && !solo && crew.Count==2) StageRevive();
            if(crouchTest && (solo || crew.Count==2)) StageCrouch();
            if (healthDrill && !Hull.Lost) StageHealthTest();
            if (splinterDrill && !Hull.Lost) StageSplinters();
            if (boardingTest && !Hull.Lost) StageBoarding();
            if(gunNet && !solo && crew.Count==2 && trialStep==0) StageGuns();
            if (moraleTest && !Hull.Lost) StageMorale();
            if (networkTrial && !solo && crew.Count==2 && trialStep==0)
            {
                trialClock+=Time.fixedDeltaTime;
                if(trialClock>10)
                {
                    Range.Deploy(7,true);
                    PrepareRaid();
                    StrikeSails(5);
                    foreach(var pair in crew)
                    {
                        Verify(!ApplyGrapple(pair.Key,false) && !fight.Active,"server rejects T7 from Jackal");
                        Range.Deploy(12,true);
                        Verify(!ApplyGrapple(pair.Key,false) && !fight.Active,"server rejects intact T2");
                        StrikeSails(1);
                        Verify(FixtureGrapple(pair.Key) && fight.Ship==1,"network boarding order");
                        Debug.Log("PG-Test server rejected T7 and intact S2, accepted disabled S2");
                        break;
                    }
                    trialStep++;
                }
            }
            if (pairedBoardingTest && !solo && trialStep==0 && crew.Count==2)
            {
                SetPairedDrill(crew[1]);
                trialStep++;
            }
            if(pairedBoardingTest && trialStep==(solo ? 0 : 1) && sailing.Ship.Seconds>1)
            {
                Verify(FixtureGrapple(1),"paired single plank drill");
                trialStep++;
            }
            if ((lootTest || (solo ? lootDrill : deliveryTest)) && !Hull.Lost) StagePrize();
            if (!Hull.Lost) Simulate(Time.fixedDeltaTime);
            else if (sailing.Ship.Foundering < 1)
            {
                var before = AuthorityFrame;
                ref var wreck = ref sailing.Ship;
                wreck.Speed = wreck.TurnRate = 0;
                wreck.Slide = Vector2.zero;
                wreck.Foundering = Mathf.MoveTowards(wreck.Foundering, 1, Time.fixedDeltaTime / PatrolBrig.SinkSeconds);
                Ocean.Step(ref wreck, Time.fixedDeltaTime, Hull.Water / HullDamage.Capacity, Hull.Heel, sailing.Hull);
                if(leadShip) Enemy.Step(this,before,AuthorityFrame,wreck.Canvas,Time.fixedDeltaTime);
            }
            if (!solo && network.IsServer && fleetDrill) FleetDrill();
            if (solo || crew.Count == 0 || Time.fixedTime < nextSend) return;
            // Several physics ticks can run before the transport can flush.
            // Keep the 25 Hz schedule, but only publish the newest tick.
            nextSend=Time.fixedTime+.039f;
            snapshotDue=true;
        }

        void Simulate(float dt)
        {
            if(leadShip) SeaWind.Step(dt);
            sailing.Heel = Hull.Heel;
            var before = AuthorityFrame;
            sailing.Fitted=Range.JackalHull.Drive;
            var previous = sailing.Ship.Position;
            if(BoardingActive) Tow(dt);
            else sailing.Step(dt, Hull.Water / HullDamage.Capacity);
            if (rifleTest) StageLine(dt);
            if(leadShip) Range.Step(ref sailing.Ship, dt, Enemy, sailing.Hull, solo);
            else Range.Navigate(ref sailing.Ship,dt,Vessel);
            if (solo && windward) windward.CheckShore(previous, ref sailing.Ship,sailing.Hull);
            if(BoardingActive) UpdateCrossing();
            Battery.Step(dt);
            if(solo) foreach(var spare in gunsByTier)
                if(spare!=null && spare!=Battery) spare.Step(dt);
            if (leadShip && !rifleTest) Enemy.Step(this,before,AuthorityFrame,sailing.Ship.Canvas,dt);
            if (Hull.Lost) return;
            StepMeleeCrew(dt);
            if(Range.Practice!=null) StepPractice(dt);
            int mending=0;
            foreach (var entry in crew)
            {
                var sailor = entry.Value;
                sailor.Motion.Crossing=crossing;
                sailor.Motion.BrokenStores=Range.JackalHull.BrokenStores;
                StepFirearm(entry.Key,sailor,dt);
                if (sailor.Health.Disabled)
                {
                    if(entry.Key==fight.Captain) rackRoom=0;
                    sailor.Kick=default;
                    Recover(entry.Key,sailor,dt);
                    continue;
                }
                if(WorkingCaptain(entry.Key))
                {
                    sailor.Pose.Lowered=0;
                    continue;
                }
                if (entry.Key == sailing.Ship.Pilot)
                {
                    sailor.Pose.Yaw = 0;
                    continue;
                }
                int gun = Battery.Held(entry.Key);
                if (gun >= 0)
                {
                    sailor.Pose.Yaw = Battery.Facing(gun) * 90 + Battery.Guns[gun].Traverse;
                    continue;
                }
                if (Time.time - sailor.LastInput > .25f)
                {
                    sailor.Input.Move = Vector2.zero;
                    sailor.Input.Buttons = 0;
                }
                var input = sailor.Input;
                if(cargo.Load(entry.Key)!=null) input.Buttons &= DeckLayout.Crouch;
                ref var pose = ref sailor.Pose;
                pose.Yaw = input.Yaw;
                var direction = Quaternion.Euler(0, input.Yaw, 0) * new Vector3(input.Move.x, 0, input.Move.y);
                if(sailor.Kick.Active)
                {
                    direction=sailor.Kick.Step(dt)/(DeckLayout.Speed*dt);
                    input.Buttons=0;
                }
                float drop = (input.Buttons & DeckLayout.Crouch) != 0 ? DeckLayout.CrouchDrop : 0;
                pose.Lowered = Mathf.MoveTowards(pose.Lowered, drop, dt * DeckLayout.CrouchDrop / DeckLayout.CrouchSeconds);
                if (!OnJackal)
                {
                    var walk=WalkFor(entry.Key,sailor);
                    walk.Crossing=crossing;
                    walk.Blocked=sailor.Motion.Blocked;
                    direction=RackStep(entry.Key,sailor,direction,dt);
                    walk.Step(ref pose.Feet,direction,input.Buttons,dt,sailor.Health.StepMelee(dt,Melee.Knockback));
                    if(crossing.Away(pose.Feet))
                    {
                        Hull.Release(entry.Key);
                        continue;
                    }
                    if((input.Buttons & HullDamage.Drill)!=0) Drill(pose.Feet);
                    sailor.Input.Buttons &= unchecked((byte)~HullDamage.Drill);
                    if((input.Buttons & HullDamage.Repair)!=0) mending |= Range.JackalHull.ReachableMasts(pose.Feet);
                    Hull.Work(Chest,entry.Key,pose.Feet.x,pose.Feet.y,pose.Feet.z,input.Buttons,dt,input.RepairTarget);
                    continue;
                }
                sailor.Motion.Step(ref pose.Feet, direction, input.Buttons, dt, Battery.EmptyMask,
                    sailor.Health.StepMelee(dt,Melee.Knockback));
                if(crossing.Away(pose.Feet))
                {
                    Hull.Release(entry.Key);
                    continue;
                }
                if (!BetweenDecks(sailor.Pose.Feet) && (input.Buttons & HullDamage.Drill) != 0)
                    Drill(pose.Feet);
                sailor.Input.Buttons &= unchecked((byte)~HullDamage.Drill);
                if((input.Buttons & HullDamage.Repair)!=0 && JackalTarget.Near(pose.Feet)) mending |= 1;
                Hull.Work(Chest,entry.Key,pose.Feet.x,pose.Feet.y,pose.Feet.z,
                    BetweenDecks(sailor.Pose.Feet) ? (byte)0 : input.Buttons,dt,input.RepairTarget);
            }
            Range.JackalHull.Repair(Chest,mending!=0,dt,mending);
            if(Hands.Roster.Count>0 && crew.Count>0)
            {
                if(fight.Bridged)
                {
                    guardPositions.Place(Range.Watch[fight.Ship],crossing);
                    steppingBoarders=true;
                }
                try { Watch.Step(Hands,Hull,Chest,Battery,Range,AuthorityFrame,dt); }
                finally { steppingBoarders=false; }
            }
            var frame = AuthorityFrame;
            StepBullets(frame,dt);
            if(leadShip) StepRifles(frame,dt);
            if(BoardingActive) StepBoarding(dt);
            StepRevives(dt);
            if(spacingTest) CheckSpacing();
            InterruptCargo();
            Ocean.Flood(Hull, new UnityEngine.Pose(frame.Origin, frame.Rotation), frame.Time, dt);
            if (Hull.Lost) EndStations();
        }

        void EndStations()
        {
            cargo.LoseHold();
            System.Array.Clear(trips,0,trips.Length);
            if(BoardingActive) CastOff();
            Watch.Stop(Battery,Hull);
            foreach (ulong id in crew.Keys)
            {
                sailing.Release(id);
                Battery.Release(id);
                Hull.Release(id);
            }
        }

        void SendCrew()
        {
            SendInventories();
            SendCargo();
            SendCuts();
            if(Time.fixedTime>=nextRoster && (nextRoster==0 || Hands.Roster.Count>0)) SendRoster();
            // A stalled renderer cannot drain the socket. Keep reliable events
            // above intact, but send that peer only a periodic fresh snapshot
            // until inputs resume. Never hold up the other captain.
            double clock=Time.realtimeSinceStartupAsDouble;
            snapshotRecipients.Clear();
            foreach(var pair in crew)
            {
                var sailor=pair.Value;
                bool slow=clock-sailor.LastContact>.35;
                if(pairedBoardingTest && slow!=sailor.SlowPeer && sailor.LastContact>0)
                    Debug.Log($"PG-Test client {pair.Key} slow={slow} at {sailing.Ship.Seconds:F2}");
                sailor.SlowPeer=slow;
                if(slow && clock<sailor.NextRefresh) continue;
                snapshotRecipients.Add(pair.Key);
                sailor.NextRefresh=clock+1;
            }
            if(snapshotRecipients.Count==0) return;
            const int hullBytes = 5 + 2*sizeof(ushort) + HullDamage.Count * 19;
            int sailorBytes = 43 + FastBufferWriter.GetWriteSize<Treatment>() + FastBufferWriter.GetWriteSize<CharacterHealth>() + FastBufferWriter.GetWriteSize<FirearmState>();
            if(TimingBoarding) sailorBytes+=sizeof(uint);
            using var packet = new FastBufferWriter(128 + FastBufferWriter.GetWriteSize<Vector3>() + FastBufferWriter.GetWriteSize<Boarding>() +
                FastBufferWriter.GetWriteSize<Sailing.State>() + crew.Count * sailorBytes + hullBytes +
                2 * FastBufferWriter.GetWriteSize<PatrolBrig.Sail>() + FastBufferWriter.GetWriteSize<MastState>(), Allocator.Temp);
            packet.WriteValueSafe(deckRevision);
            packet.WriteValueSafe(sailing.Ship);
            packet.WriteValueSafe(SeaWind.Current.Snapshot);
            packet.WriteValueSafe(fight);
            if(gangways!=null && fight.Active)
                foreach(int berth in berthAt) packet.WriteValueSafe((sbyte)berth);
            packet.WriteValueSafe(crew.Count);
            foreach (var pair in crew)
            {
                packet.WriteValueSafe(pair.Key);
                packet.WriteValueSafe(pair.Value.Pose.Feet);
                packet.WriteValueSafe(pair.Value.Pose.Yaw);
                packet.WriteValueSafe(pair.Value.Pose.Lowered);
                packet.WriteValueSafe(Hull.Stroke(pair.Key));
                packet.WriteValueSafe(pair.Value.Health);
                packet.WriteValueSafe(PresentedWeapon(pair.Key,pair.Value));
                packet.WriteValueSafe(pair.Value.Aid);
                packet.WriteValueSafe(pair.Value.Bag.Outfit);
                bool working=HandsBusy(pair.Key,pair.Value);
                int drawn=working ? -1 : pair.Value.Key;
                packet.WriteValueSafe(pair.Value.Bag.Look(drawn,working ||
                    (pair.Value.Input.Buttons&(HullDamage.Repair|HullDamage.Bail|ReviveButton))!=0));
                packet.WriteValueSafe(pair.Value.Bag.Stowed(drawn));
            }
            packet.WriteValueSafe(Range.JackalHull.State(0));
            packet.WriteValueSafe(Range.JackalHull.State(1));
            if(!OnJackal)
                for(int i=0;i<2;i++)
                    for(int j=0;j<Outfit.Damage[i].Hits;j++) packet.WriteValueSafe(Outfit.Tears[i,j]);
            packet.WriteValueSafe(Range.JackalHull.Masts);
            packet.WriteValueSafe(Range.JackalHull.Progress);
            packet.WriteValueSafe(Range.JackalHull.BrokenStores);
            packet.WriteValueSafe(Hull.Water);
            packet.WriteValueSafe(repairPreview);
            packet.WriteValueSafe((ushort)ShipPlanks);
            packet.WriteValueSafe((ushort)ShipLinen);
            foreach (var section in Hull.Sections)
            {
                packet.WriteValueSafe(section.Health);
                packet.WriteValueSafe(section.Patched);
                packet.WriteValueSafe((byte)Mathf.Min(255, section.Holes));
                packet.WriteValueSafe(section.RepairIndex);
                packet.WriteValueSafe(section.Worker);
                packet.WriteValueSafe(section.Progress);
            }
            // Optional tail in the same order as the sailors above. Older
            // clients ignore it and older servers omit it.
            if(TimingBoarding)
            {
                uint now=ClockMillis;
                foreach(var sailor in crew.Values)
                {
                    uint wait=unchecked(now-sailor.InputReceived);
                    packet.WriteValueSafe(sailor.InputSent==0 || wait>250 ? 0u : unchecked(sailor.InputSent+wait));
                }
            }
            network.CustomMessagingManager.SendNamedMessage(StateMessage,snapshotRecipients,packet,packet.Length<=1200 ? NetworkDelivery.UnreliableSequenced : NetworkDelivery.ReliableFragmentedSequenced);
            SendStations(Watch.Poses,true);
            SendStations(Battery.Guns,false);

            // Repeat the commission on every bounded watch slice. A dropped
            // snapshot cannot leave the next slice using another hull's posts.
            // Give the boarded ship first place after the crew. Keep every
            // visible watch at full rate. Beyond the 105 m crew draw distance
            // rotate one slice per ship, still sending each hull every update.
            int first=fight.Active ? fight.Ship : 0;
            for (int k=0;k<PatrolBrig.Count;k++)
            {
                int i=(first+k)%PatrolBrig.Count;
                var line=Range.Watch[i];
                int header=12+FastBufferWriter.GetWriteSize<PatrolBrig>();
                int size=FastBufferWriter.GetWriteSize<PatrolRange.Watchman>();
                int capacity=(1200-header)/size;
                bool distant=(!fight.Active || i!=first) &&
                    (Range.Brigs[i].Position-sailing.Ship.Position).sqrMagnitude>130*130;
                int offset=distant && nextWatchSlice[i]<line.Length ? nextWatchSlice[i] : 0;
                for(int start=offset;start<line.Length;start+=capacity)
                {
                    int n=Mathf.Min(capacity,line.Length-start);
                    using var ship=new FastBufferWriter(header+n*size,Allocator.Temp);
                    ship.WriteValueSafe(i);
                    ship.WriteValueSafe(Range.Brigs[i]);
                    ship.WriteValueSafe(start);
                    ship.WriteValueSafe(n);
                    for(int j=start;j<start+n;j++) ship.WriteValueSafe(line[j]);
                    network.CustomMessagingManager.SendNamedMessage(FleetMessage,snapshotRecipients,ship,NetworkDelivery.UnreliableSequenced);
                    if(distant)
                    {
                        nextWatchSlice[i]=start+n;
                        break;
                    }
                }
            }
            for(int start=0;start<Enemy.Guns.Length;start+=8)
            {
                using var guns=new FastBufferWriter(4+8*FastBufferWriter.GetWriteSize<GunBattery.State>(),Allocator.Temp);
                guns.WriteValueSafe(start);
                for(int i=start;i<Mathf.Min(Enemy.Guns.Length,start+8);i++) guns.WriteValueSafe(Enemy.Guns[i]);
                network.CustomMessagingManager.SendNamedMessage(PatrolMessage,snapshotRecipients,guns,NetworkDelivery.UnreliableSequenced);
            }
        }

        void ReceiveFleet(ulong sender,FastBufferReader reader)
        {
            if (!Playing || solo || sender!=NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out int i);
            if ((uint)i>=PatrolBrig.Count) return;
            int previous=Range.Brigs[i].Code,life=Range.Brigs[i].Generation;
            reader.ReadValueSafe(out Range.Brigs[i]);
            if(Range.Brigs[i].Code!=previous || life!=Range.Brigs[i].Generation) Range.Muster(i);
            reader.ReadValueSafe(out int start);
            reader.ReadValueSafe(out int n);
            if(start<0 || n<1 || start>Range.Watch[i].Length-n) return;
            for (int j=start; j<start+n; j++) reader.ReadValueSafe(out Range.Watch[i][j]);
            receivedWatch|=1<<i;
            Range.Sync(i);
        }

        void ReceivePatrol(ulong sender,FastBufferReader reader)
        {
            if (!Playing || solo || sender!=NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out int start);
            if ((uint)start>=Enemy.Guns.Length) return;
            for(int i=start;i<Mathf.Min(Enemy.Guns.Length,start+8);i++) reader.ReadValueSafe(out Enemy.Guns[i]);
        }

        void ReceiveCrew(ulong sender, FastBufferReader reader)
        {
            if (!Playing || solo || sender != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out int revision);
            if(revision!=deckRevision) return;
            reader.ReadValueSafe(out sailing.Ship);
            bool routed=fight.Routed;
            reader.ReadValueSafe(out Vector3 wind);
            SeaWind.Apply(wind);
            var prior=fight;
            reader.ReadValueSafe(out fight);
            boardingMoving=prior.Stage==fight.Stage && prior.Ship==fight.Ship && fight.Clock>prior.Clock;
            int local=-1;
            if(gangways!=null && fight.Active)
            {
                System.Array.Fill(postOf,-1);
                for(int i=0;i<berthAt.Length;i++)
                {
                    reader.ReadValueSafe(out sbyte berth);
                    berthAt[i]=berth;
                    if(berth>=0) postOf[berth]=i;
                }
            }
            reader.ReadValueSafe(out int count);
            for (int i = 0; i < count; ++i)
            {
                reader.ReadValueSafe(out ulong id);
                reader.ReadValueSafe(out Vector3 feet);
                reader.ReadValueSafe(out float yaw);
                reader.ReadValueSafe(out float lowered);
                reader.ReadValueSafe(out float stroke);
                if (id == LocalId) { remoteStroke = stroke; local=i; }
                if (!crew.TryGetValue(id, out var sailor))
                {
                    crew[id] = sailor = new Sailor();
                    if (view && id != network.LocalClientId) sailor.Figure = view.MakeSailor(id, feet);
                    if (eyes && id == network.LocalClientId) eyes.transform.position = feet + Vector3.up * (EyeHeight - lowered);
                }
                bool down=sailor.Health.Dead;
                reader.ReadValueSafe(out sailor.Health);
                if(down && !sailor.Health.Dead && id==LocalId && sailor.Health.HP==CharacterHealth.Maximum)
                {
                    Equipped=-1;
                    aligned=false;
                    if(routed) Ransom();
                }
                sailor.Pose = new Pose { Feet = feet, Yaw = yaw, Lowered = lowered };
                sailor.BucketStroke=stroke;
                reader.ReadValueSafe(out sailor.Weapon);
                reader.ReadValueSafe(out sailor.Aid);
                reader.ReadValueSafe(out sailor.Outfit);
                reader.ReadValueSafe(out sailor.Look);
                reader.ReadValueSafe(out sailor.Strap);
            }
            for (int i=0;i<2;i++)
            {
                reader.ReadValueSafe(out PatrolBrig.Sail sail);
                Range.JackalHull.Sync(i,sail);
            }
            if(!OnJackal)
                for(int i=0;i<2;i++)
                    for(int j=0;j<Outfit.Damage[i].Hits;j++) reader.ReadValueSafe(out Outfit.Tears[i,j]);
            reader.ReadValueSafe(out MastState masts);
            Range.JackalHull.Masts=masts;
            reader.ReadValueSafe(out Range.JackalHull.Progress);
            reader.ReadValueSafe(out uint brokenStores);
            Range.JackalHull.BrokenStores=brokenStores;
            reader.ReadValueSafe(out float water);
            Hull.ReadWater(water);
            reader.ReadValueSafe(out repairPreview);
            reader.ReadValueSafe(out remotePlanks);
            reader.ReadValueSafe(out remoteLinen);
            for (int i = 0; i < HullDamage.Count; i++)
            {
                ref var section = ref Hull.Sections[i];
                reader.ReadValueSafe(out section.Health);
                reader.ReadValueSafe(out section.Patched);
                reader.ReadValueSafe(out byte holes);
                section.Holes = holes;
                // Sampling skips sealed sections. Clear the last wave reading
                // even if the reliable cut update trails this crew snapshot.
                if (holes==0) section.Wet=section.Fill=0;
                reader.ReadValueSafe(out section.RepairIndex);
                reader.ReadValueSafe(out section.Worker);
                reader.ReadValueSafe(out section.Progress);
            }
            ReadBoardingTiming(reader,count,local);
            var frame = AuthorityFrame;
            Ocean.SampleHoles(Hull, new UnityEngine.Pose(frame.Origin,frame.Rotation),frame.Time);
        }

        void FlushCrew()
        {
            if(!snapshotDue) return;
            snapshotDue=false;
            if(network.IsServer && network.IsListening && crew.Count>0) SendCrew();
        }

        void Update()
        {
            if(ocean!=null) ocean.Flush();
            else FlushCrew();
            if(Playing || network && network.IsServer)
                Range?.PrepareRelief(!solo && network && !network.IsServer);
            if (!Playing) return;
            if (releasePanelKey && Keyboard.current?.dKey.isPressed != true) releasePanelKey = false;
            if(DuelMode) { UpdateDuel(); return; }
            if(inspectingWatch) return;
            bool suspended=UsingDeveloperPanel || InMenu || Surveying || (Shipyard && Shipyard.IsOpen) || !Melee.Buffer ||
                (!helmTest && !Application.isFocused);
            if(suspended && !meleeSuspended) RequestFirearm(FirearmAction.CancelBuffer);
            meleeSuspended=suspended;
            if ((LocalHealth.Disabled || BoardingActive) && Shipyard && Shipyard.IsOpen) Shipyard.Toggle();
            if (solo && windward && eyes)
            {
                if (Application.isFocused && Keyboard.current != null && Keyboard.current[SurveyKey].wasPressedThisFrame &&
                    SurveyShortcutTarget.HasValue)
                {
                    if (Surveying) windward.EndSurvey();
                    else
                    {
                        LowerHandTools();
                        windward.BeginSurvey(eyes,view);
                    }
                }
                if (Surveying)
                {
                    command.Move = Vector2.zero;
                    command.Buttons = 0;
                    InventoryInput();
                    ShowQuickKeys();
                    windward.Fly(Sea);
                    return;
                }
            }
            if (eyes) InventoryInput();
            if(eyes && !UsingDeveloperPanel && !InMenu && !Shipyard.IsOpen && !atStation && LocalGun<0 && !Hull.Lost &&
                !LocalHealth.Disabled && Application.isFocused && Keyboard.current!=null &&
                Keyboard.current.gKey.wasPressedThisFrame) OrderGrapple();
            if (!helmTest) command.Move = Vector2.zero;
            command.Buttons &= unchecked((byte)~HeldMask);
            command.RepairTarget = 0;
            if (Piloting)
            {
                command.Buttons = 0;
                if (eyes && !helmTest) ReadHelm();
            }
            else if (InMenu || StationLocked) command.Buttons = 0;
            else if (reviveTest) { if(testTreat && FocusedRevive) command.Buttons=ReviveButton; }
            else if (sprintTest || crouchTest) command = movementInput;
            else if (mendForTest) command.Buttons |= HullDamage.Repair;
            else if (damageTest != null)
            {
                damageTest.Input(ref command.Move,ref command.Buttons,ref command.Yaw,ref pitch);
                command.RepairTarget = damageTest.RepairTarget;
            }
            else if (walkTest)
            {
                if (crew.TryGetValue(LocalId, out var player))
                {
                    var feet = player.Pose.Feet;
                    sawJump |= feet.y > .3f;
                    if (!sawWalk && sawJump && feet.y == 0 && feet.z > -3)
                    {
                        sawWalk = true;
                        Debug.Log("Deck walk and jump confirmed");
                    }
                }
                float t = Time.time - joinedAt;
                if (t < 1.5f) command.Move = Vector2.up;
                if (t > .3f && t < .55f) command.Buttons = DeckLayout.Jump;
            }
            else if (!helmTest && route == null && eyes) ReadControls();
            if(helmTest && testGuard) command.Buttons|=GuardButton;

            if (!solo && network.IsConnectedClient && Time.time >= nextSend)
            {
                nextSend = Time.time + .025f;
                using var packet = new FastBufferWriter(21+sizeof(uint), Allocator.Temp);
                packet.WriteValueSafe(command.Move);
                packet.WriteValueSafe(command.Yaw);
                packet.WriteValueSafe(pitch);
                packet.WriteValueSafe(command.Buttons);
                packet.WriteValueSafe(command.RepairTarget);
                if(TimingBoarding) packet.WriteValueSafe(ClockMillis);
                network.CustomMessagingManager.SendNamedMessage(InputMessage, NetworkManager.ServerClientId,
                    packet, NetworkDelivery.UnreliableSequenced);
                command.Buttons = 0;
            }
            if (!eyes) return;
            HelmView();
            ShowQuickKeys();
            displayHands.Show(Hands,Watch,Battery,Sea.Time,Hull.Lost,this,Melee.Reactions,Melee.Blood);
            float blend = 1 - Mathf.Exp(-24 * Time.deltaTime);
            cameraKick=Quaternion.identity;
            if(!Piloting && !atStation && LocalGun<0 && !Hull.Lost && crew.TryGetValue(LocalId,out var localPlayer))
            {
                float height=Mathf.SmoothStep(EyeHeight-localPlayer.Pose.Lowered,.42f,(localPlayer.Health.FallenFor-.13f)/.76f);
                var offset=Vector3.up*height;
                var feet=localPlayer.Pose.Feet;
                if(WorkingCaptain(LocalId) && !localPlayer.Health.Disabled)
                {
                    feet=CaptainFeet(feet);
                    offset=CaptainView(feet);
                }
                eyes.transform.position=Vector3.Lerp(eyes.transform.position,feet+offset,blend);
                var level=Quaternion.Inverse(Sea.Rotation)*Quaternion.Euler(0,display.Heading,0);
                if(Melee.Camera && !localPlayer.Health.Disabled && !InMenu && !WorkingCaptain(LocalId))
                    cameraKick=localPlayer.Impact.Kick(LocalFlinch(localPlayer));
                eyes.transform.rotation=Quaternion.Slerp(Quaternion.identity,level,.42f)*Quaternion.Euler(pitch,command.Yaw,0)*cameraKick;
            }
        }

        System.Collections.IEnumerator SurveyTest()
        {
            var before = sailing.Ship;
            yield return new WaitForSecondsRealtime(1);
            view.Capture("SurveyHarbor");
            windward.InspectAt(new Vector3(13478,12,19453),0,22);
            yield return new WaitForSecondsRealtime(.35f);
            view.Capture("SurveyBeach");
            windward.InspectAt(new Vector3(13776,2450,19680),108,12);
            yield return new WaitForSecondsRealtime(.35f);
            view.Capture("SurveyDistance");
            windward.InspectAt(new Vector3(14248,26,19165),78,4);
            yield return new WaitForSecondsRealtime(.35f);
            view.Capture("SurveyRock");
            windward.Visit(39);
            yield return new WaitForSecondsRealtime(.5f);
            view.Capture("SurveyCay");
            Verify(sailing.Ship.Position == before.Position && sailing.Ship.Seconds == before.Seconds,"paused voyage");
            windward.EndSurvey();
            yield return new WaitForSecondsRealtime(.6f);
            view.Capture("SurveyReturn");
            Verify(sailing.Ship.Seconds > before.Seconds && !Surveying,"resume sailing");
            Debug.Log("Island survey passed");
            Application.Quit();
        }

        void LateUpdate()
        {
            if(view && Playing)
            {
                Reactions.Pause(solo && (InMenu || Shipyard.IsOpen || Surveying));
                deckMix.Update(solo && (InMenu || Shipyard.IsOpen || Surveying));
                if(RehearsingCombat) return;
                if(DuelMode) { DrawDuel(); return; }
                float blend=1-Mathf.Exp(-24*Time.deltaTime);
                foreach(var pair in crew)
                {
                    var player=pair.Value;
                    // Pose the body and both weapon arms together. Cameras that
                    // render between Update and LateUpdate see the last complete pose.
                    bool helm=pair.Key==sailing.Ship.Pilot;
                    if((pair.Key!=LocalId || helm && VoyageMotion.Available) && player.Model)
                    {
                        var feet=pair.Key==sailing.Ship.Pilot ? PilotStance : player.Pose.Feet;
                        // Keep the empty scabbard or holster while the actual
                        // weapon is lying beside its owner. Late arrivals still
                        // receive the complete packed outfit from the server.
                        if(!player.Health.Dead || (!player.Figure.Rig.WeaponOnDeck && player.Display?.Visible!=true))
                            player.Figure.Rig.Dress(player.Outfit,player.Strap,player.Look,WardrobeItems.PlayerFace(pair.Key));
                        player.Figure.Rig.ShowBoarderCuts(player.Health,Melee.Blood);
                        float heading=player.Pose.Yaw;
                        if(player.Figure.Rig.Wardrobe && player.Figure.Rig.Wardrobe.Motion)
                        {
                            player.Figure.Rig.Wardrobe.Motion.PilotRoute(helm,ref feet,ref heading,PilotStance);
                            if(!helm && fight.Bridged && !player.Steps.Air)
                            {
                                var frame=CutlassCrossing;
                                var shown=fight.Relative(Sea,Range.Brigs[fight.Ship]);
                                bool away=feet.x*fight.Side>=frame.Far(frame.PathAt(feet)).x*fight.Side;
                                player.Figure.Rig.Wardrobe.Motion.Crossing(frame,shown,feet,away);
                                if(away)
                                {
                                    feet=shown.position+shown.rotation*frame.There(feet);
                                    var line=shown.rotation*frame.Direction(Quaternion.Euler(0,heading,0)*Vector3.forward);
                                    heading=Mathf.Atan2(line.x,line.z)*Mathf.Rad2Deg;
                                }
                            }
                        }
                        player.Figure.Show(feet,heading,player.Health,blend,Melee.Reactions ? LocalFlinch(player) : default,
                            player.Pose.Lowered,player.Steps.Air,player.Display);
                        int gun=Battery.Held(pair.Key);
                        if(gun>=0 && !player.Health.Disabled)
                            player.Figure.Rig.Wardrobe.Prime(MatchStroke.Player(transform,Battery,gun,Battery.Guns[gun]));
                    }
                    DrawFirearm(pair.Key,player);
                    ShowCaptain(pair.Key,player);
                    ShowInstruments(pair.Key,player,helm);
                    Reactions.Player(ref player.Sounds,player.Health,player.Figure?.body,(int)pair.Key,pair.Key==LocalId);
                }
                DrawSteel();
                ShowRevives();
                DrawCargo();
                ShowShipwrights();
                if(practiceModel!=null) Reactions.Observe(practiceModel,Range.Practice[0].Health,true);
                for(int i=0;i<Watch.Poses.Length;i++)
                {
                    var model=displayHands.Body(i);
                    if(model!=null) Reactions.Observe(model,Watch.Poses[i].Health,false);
                }
            }
            if (route != null && view && route.Capture != null)
            {
                view.Capture(route.Capture);
                route.Capture = null;
            }
        }

        void ReadControls()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null || !Application.isFocused) return;
            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                RefreshCursor();
                return;
            }
            if (Cursor.lockState != CursorLockMode.Locked) return;
            if ((keys.eKey.wasPressedThisFrame || (!WeaponDrawn && mouse.leftButton.wasPressedThisFrame)) && !FocusedRevive && FocusedHelm)
            {
                command.Buttons = 0;
                OrderHelm(Sailing.Order.Take);
                return;
            }
            var delta = Options.Mouse(mouse.delta.ReadValue(), SightingFirearm || UsingSpyglass) * .11f;
            command.Yaw = Mathf.Repeat(command.Yaw + delta.x, 360);
            pitch = Mathf.Clamp(pitch - delta.y, -85, 85);
            command.Move = new Vector2(keys.dKey.ReadValue() - keys.aKey.ReadValue(),
                keys.wKey.ReadValue() - keys.sKey.ReadValue()).normalized;
            byte stance = keys.leftCtrlKey.isPressed ? DeckLayout.Crouch : (byte)0;
            if(Carrying || CargoUsed) { command.Buttons=stance; return; }
            command.Buttons |= stance;
            if (keys.shiftKey.isPressed) command.Buttons |= DeckLayout.Sprint;
            if (keys.spaceKey.wasPressedThisFrame) command.Buttons |= DeckLayout.Jump;
            if (!solo && CanDrill && keys.hKey.wasPressedThisFrame) command.Buttons |= HullDamage.Drill;
            FirearmControls(keys,mouse);
            if(InHand==Item.Spyglass && RightHeld) command.Buttons|=GuardButton;
            bool repairKey=!WeaponDrawn && keys.rKey.isPressed;
            bool aimed = !repairKey && (keys.eKey.isPressed || (!WeaponDrawn && mouse.leftButton.isPressed));
            if(aimed && FocusedRevive)
            {
                command.Buttons=(byte)(stance | ReviveButton);
                return;
            }
            if (aimed) command.RepairTarget = AimedCut;
            if (repairKey || command.RepairTarget != 0 || (aimed && AimedMast))
                command.Buttons |= HullDamage.Repair;
            else if (keys.qKey.isPressed) command.Buttons |= HullDamage.Bail;
        }

        internal void RefreshCursor()
        {
            SetMouseLook(Application.isFocused);
        }

        // Automated camera tests drive their own view and should not trap the mouse.
        bool freeTestCursor;
        void SetMouseLook(bool focused)
        {
            if (!eyes) return;
            if (!focused || InMenu || StationLocked) LowerHandTools();
            if (Application.isBatchMode) return;
            bool capture = !developerOpen && !freeTestCursor && focused && Playing && !InMenu && !Hull.Lost && !(Shipyard && Shipyard.IsOpen);
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        void OnApplicationFocus(bool focused) => SetMouseLook(focused);
        void OnDisable() => SetMouseLook(false);
    }
}
