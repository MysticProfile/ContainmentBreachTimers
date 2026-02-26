#if EXILED
using Exiled.API.Enums;
using Exiled.API.Features;
using Exiled.API.Features.Doors;
using Exiled.API.Features.Roles;
using Exiled.Events.EventArgs.Player;
using Exiled.Events.EventArgs.Map;
using Exiled.Events.EventArgs.Scp079;
using Interactables.Interobjects.DoorUtils;
using MEC;
using PlayerRoles;
using UnityEngine;
using System.Linq;
#else
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Arguments.Scp079Events;
using LabApi.Events.Arguments.ServerEvents;
using LabApi.Features.Wrappers;
using LabApi.Features.Enums;
using MapGeneration;
using PlayerRoles;
using UnityEngine;
using System.Threading.Tasks;
#endif
using ContainmentBreachTimers.Configuration;
using System;
using System.Collections.Generic;

namespace ContainmentBreachTimers
{
    internal sealed class EventHandler
    {
        private static Config Config => Plugin.Instance.Config;

        // --- State ---
        private bool roundActive;
        private float breachEndTime;
        private float isolationEndTime;
        private float scpBreachStartMessageEndTime;
        private float scpBreachEndMessageEndTime;
        private float lczDeconOneMinuteMessageEndTime;
        private float deconDisplayEndTime;
        private bool didDumpDoorsThisRound;

#if EXILED
        private CoroutineHandle hudCoroutine;
#endif

        private Vector3? scp106ReturnPosition;
        private uint? scp106NetId;
        private bool forceScp106Pocket;
        private bool pendingForceScp106Pocket;

#if EXILED
        private readonly HashSet<DoorType> breachLockedDoorTypesExiled = new()
        {
            DoorType.Scp173Gate,
            DoorType.Scp173Connector,
            DoorType.Scp173Armory,
            DoorType.Scp173Bottom,
            DoorType.Scp173NewGate,
            DoorType.Scp049Gate,
            DoorType.Scp096,
            DoorType.Scp939Cryo,
        };

        private readonly HashSet<RoomType> breachLockedRoomTypesExiled = new()
        {
            RoomType.Lcz173,
            RoomType.Hcz049,
            RoomType.Hcz096,
            RoomType.Hcz939,
        };

        private readonly HashSet<Door> exiledLockedByPlugin = new();
#else
        private readonly HashSet<DoorName> breachLockedDoorNamesLabApi = new()
        {
            DoorName.Lcz173Gate,
            DoorName.Lcz173Connector,
            DoorName.Lcz173Armory,
            DoorName.Lcz173Bottom,
            DoorName.Hcz939Cryo,
            DoorName.Hcz096,
        };

        private readonly HashSet<RoomName> breachLockedRoomNamesLabApi = new()
        {
            RoomName.Lcz173,
            RoomName.Hcz096,
            RoomName.Hcz939,
        };

        private readonly HashSet<DoorName> isolationLockedDoorNamesLabApi = new()
        {
            DoorName.LczCheckpointA,
            DoorName.LczCheckpointB,
        };

        private readonly HashSet<LabApi.Features.Wrappers.Door> labApiLockedByPlugin = new();
#endif

        // --- Lifecycle ---

        public void OnWaitingForPlayers()
        {
            roundActive = false;
            breachEndTime = 0f;
            isolationEndTime = 0f;
            scpBreachStartMessageEndTime = 0f;
            scpBreachEndMessageEndTime = 0f;
            lczDeconOneMinuteMessageEndTime = 0f;
            deconDisplayEndTime = 0f;
            didDumpDoorsThisRound = false;
            scp106ReturnPosition = null;
            scp106NetId = null;
            forceScp106Pocket = false;
            pendingForceScp106Pocket = false;
            
#if EXILED
            exiledLockedByPlugin.Clear();
#else
            labApiLockedByPlugin.Clear();
#endif

#if EXILED
            if (hudCoroutine.IsRunning)
                Timing.KillCoroutines(hudCoroutine);
#endif
        }

        public void OnRoundStarted()
        {
            if (!Config.IsEnabled)
                return;

            roundActive = true;
            breachEndTime = Time.time + Mathf.Max(0f, Config.BreachSeconds);
            isolationEndTime = Time.time + Mathf.Max(0f, Config.IsolationSeconds);
            scpBreachStartMessageEndTime = 0f;
            scpBreachEndMessageEndTime = 0f;
            lczDeconOneMinuteMessageEndTime = 0f;
            deconDisplayEndTime = 0f;

            if (Config.Debug && !didDumpDoorsThisRound)
            {
                didDumpDoorsThisRound = true;
                DumpDoorsForDebug();
            }

            ApplyDoorLocks();
            StartHud();

#if EXILED
            if (pendingForceScp106Pocket && Config.ForceScp106PocketDuringBreach)
                Timing.CallDelayed(0.2f, TryForceScp106IntoPocket);

            if (Config.ForceScp106PocketDuringBreach && breachEndTime > 0f && Time.time < breachEndTime)
                Timing.CallDelayed(0.3f, TryForceScp106IntoPocket);
#endif
        }

#if EXILED
        public void OnRoundEnded(Exiled.Events.EventArgs.Server.RoundEndedEventArgs ev)
        {
            roundActive = false;
            deconDisplayEndTime = 0f;
            UnlockAllDoors();
            TryReturnScp106();

            if (hudCoroutine.IsRunning)
                Timing.KillCoroutines(hudCoroutine);
        }
#else
        public void OnRoundEnded(LabApi.Events.Arguments.ServerEvents.RoundEndedEventArgs ev)
        {
            roundActive = false;
            deconDisplayEndTime = 0f;
            UnlockAllDoors();
            TryReturnScp106();
        }
#endif

        // --- SCP-106 Pocket Dimension ---

#if EXILED
        public void OnPlayerSpawned(SpawnedEventArgs ev)
        {
            if (ev?.Player is null)
                return;

            if (ev.Player.Role.Type == RoleTypeId.Scp106)
            {
                scp106NetId = ev.Player.NetId;
                scp106ReturnPosition = ev.Player.Position;

                if (!Config.IsEnabled || !Config.ForceScp106PocketDuringBreach)
                    return;

                if (breachEndTime <= 0f || Time.time >= breachEndTime)
                    return;

                if (!roundActive)
                {
                    pendingForceScp106Pocket = true;
                    return;
                }

                forceScp106Pocket = true;
                ev.Player.EnableEffect<CustomPlayerEffects.PocketCorroding>(0f);
            }
        }

        public void OnEnteringPocketDimension(EnteringPocketDimensionEventArgs ev)
        {
            if (ev?.Player is null)
                return;

            if (!forceScp106Pocket)
                return;

            if (scp106NetId.HasValue && ev.Player.NetId == scp106NetId.Value && ev.Player.Role.Type == RoleTypeId.Scp106)
            {
                if (Time.time >= breachEndTime || breachEndTime <= 0f)
                {
                    ev.Player.DisableEffect<CustomPlayerEffects.PocketCorroding>();
                    forceScp106Pocket = false;
                }
            }
        }

        public void OnEscapingPocketDimension(EscapingPocketDimensionEventArgs ev)
        {
            if (!Config.IsEnabled || !roundActive || ev?.Player is null)
                return;

            if (!Config.ForceScp106PocketDuringBreach)
                return;

            if (ev.Player.Role.Type != RoleTypeId.Scp106)
                return;

            if (breachEndTime > 0f && Time.time < breachEndTime)
            {
                ev.IsAllowed = false;

                Timing.CallDelayed(0.2f, () =>
                {
                    if (!roundActive)
                        return;

                    Player p = ev.Player;
                    if (p is null || !p.IsAlive || p.Role.Type != RoleTypeId.Scp106)
                        return;

                    if (!p.IsInPocketDimension)
                        p.EnableEffect<CustomPlayerEffects.PocketCorroding>(0f);
                });
            }
        }

        public void OnHurting(HurtingEventArgs ev)
        {
            if (ev?.Player is null)
                return;

            if (!scp106NetId.HasValue || ev.Player.NetId != scp106NetId.Value)
                return;

            if (ev.Player.Role.Type != RoleTypeId.Scp106)
                return;

            if (ev.Player.IsInPocketDimension)
                ev.IsAllowed = false;
        }

        public void OnPlayerDying(DyingEventArgs ev)
        {
            if (ev?.Player is null)
                return;

            if (scp106NetId.HasValue && ev.Player.NetId == scp106NetId.Value)
            {
                scp106NetId = null;
                scp106ReturnPosition = null;
                forceScp106Pocket = false;
            }
        }

        private void TryForceScp106IntoPocket()
        {
            if (!Config.IsEnabled || !roundActive || !Config.ForceScp106PocketDuringBreach)
                return;

            if (!scp106NetId.HasValue)
            {
                pendingForceScp106Pocket = false;
                return;
            }

            Player player = Player.Get(scp106NetId.Value);
            if (player is null || !player.IsAlive || player.Role.Type != RoleTypeId.Scp106)
            {
                pendingForceScp106Pocket = false;
                return;
            }

            forceScp106Pocket = true;
            player.EnableEffect<CustomPlayerEffects.PocketCorroding>(0f);
            pendingForceScp106Pocket = false;
        }

        private void TryReturnScp106()
        {
            if (!Config.ForceScp106PocketDuringBreach)
                return;

            if (!scp106NetId.HasValue || !scp106ReturnPosition.HasValue)
                return;

            Player player = Player.Get(scp106NetId.Value);
            if (player is null || !player.IsAlive || player.Role.Type != RoleTypeId.Scp106)
                return;

            if (player.IsInPocketDimension)
            {
                player.DisableEffect<CustomPlayerEffects.PocketCorroding>();
            }

            player.Teleport(scp106ReturnPosition.Value);

            scp106NetId = null;
            scp106ReturnPosition = null;
        }
#else
        public void OnPlayerSpawned(PlayerSpawnedEventArgs ev)
        {
            if (!roundActive || ev?.Player is null)
                return;

            if (ev.Player.Role == PlayerRoles.RoleTypeId.Scp106)
            {
                scp106NetId = ev.Player.NetworkId;
                scp106ReturnPosition = ev.Player.Position;
                forceScp106Pocket = true;
                PocketDimension.ForceInside(ev.Player);
            }
        }

        public void OnPlayerDying(PlayerDyingEventArgs ev)
        {
            if (ev?.Player is null)
                return;

            if (scp106NetId.HasValue && ev.Player.NetworkId == scp106NetId.Value)
            {
                scp106NetId = null;
                scp106ReturnPosition = null;
            }
        }

        private void TryReturnScp106()
        {
            if (!Config.ForceScp106PocketDuringBreach)
                return;

            if (!scp106NetId.HasValue || !scp106ReturnPosition.HasValue)
                return;

            Player player = Player.Get(scp106NetId.Value);
            if (player is null || !player.IsAlive || player.Role != PlayerRoles.RoleTypeId.Scp106)
                return;

            if (PocketDimension.IsPlayerInside(player))
                PocketDimension.ForceExit(player);

            player.Position = scp106ReturnPosition.Value;

            scp106NetId = null;
            scp106ReturnPosition = null;
        }
#endif

        // --- Door Locking ---

#if EXILED
        public void OnPlayerInteractingDoor(InteractingDoorEventArgs ev)
        {
            if (!Config.IsEnabled || !roundActive || ev?.Door is null)
                return;

            if (Config.Debug)
            {
                string roomTypes = ev.Door.Rooms is null
                    ? "null"
                    : string.Join(",", ev.Door.Rooms.Where(r => r is not null).Select(r => r.Type.ToString()));
                string nametag = ev.Door.Nametag is null ? "null" : ev.Door.Nametag.GetName;
                string goName = ev.Door.GameObject is null ? "null" : ev.Door.GameObject.name;
                Log.Info($"[CBT] InteractingDoor Player={ev.Player?.Nickname} Type={ev.Door.Type} Name={ev.Door.Name} Nametag={nametag} GameObject={goName} Rooms={roomTypes}");
            }

            bool inBreach = Time.time < breachEndTime;
            bool matchScp = IsScpDoorDuringBreachExiled(ev.Door);

            if (Config.Debug)
            {
                bool matchType = breachLockedDoorTypesExiled.Contains(ev.Door.Type);
                bool matchRoom = ev.Door.Rooms is not null && ev.Door.Rooms.Any(r => r is not null && breachLockedRoomTypesExiled.Contains(r.Type));
                bool matchTypeOrRoom = matchType || matchRoom;

                bool matchIsolationType = ev.Door.Type == DoorType.CheckpointLczA || ev.Door.Type == DoorType.CheckpointLczB;

                bool isLockedByAdmin = ev.Door.DoorLockType.HasFlag(DoorLockType.AdminCommand);
                bool pluginThinksShouldLockBreach = breachEndTime > 0f && Time.time < breachEndTime && matchScp;
                bool pluginThinksShouldLockIsolation = isolationEndTime > 0f && Time.time < isolationEndTime && matchIsolationType;

                Log.Info($"[CBT] DoorDecision inBreach={inBreach} matchScp={matchScp} typeOrRoomMatch={matchTypeOrRoom} matchType={matchType} matchRoom={matchRoom} isolationMatch={matchIsolationType} shouldLockBreach={pluginThinksShouldLockBreach} shouldLockIsolation={pluginThinksShouldLockIsolation} adminLocked={isLockedByAdmin} isOpen={ev.Door.IsOpen}");
            }

            if (Config.Debug)
            {
                bool matchType = ev.Door.Type.ToString().IndexOf("096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ev.Door.Type.ToString().IndexOf("173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ev.Door.Type.ToString().IndexOf("049", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    ev.Door.Type.ToString().IndexOf("939", StringComparison.OrdinalIgnoreCase) >= 0;

                bool matchRoom = ev.Door.Rooms is not null && ev.Door.Rooms.Any(r => r is not null &&
                    (r.Type.ToString().IndexOf("Hcz096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     r.Type.ToString().IndexOf("Lcz173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     r.Type.ToString().IndexOf("Hcz049", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     r.Type.ToString().IndexOf("Hcz939", StringComparison.OrdinalIgnoreCase) >= 0));

                bool matchName = false;
                if (!string.IsNullOrWhiteSpace(ev.Door.Name))
                {
                    string name = ev.Door.Name;
                    matchName = name.IndexOf("096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("049", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("939", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                bool matchNametag = false;
                if (ev.Door.Nametag is not null && !string.IsNullOrWhiteSpace(ev.Door.Nametag.GetName))
                {
                    string tag = ev.Door.Nametag.GetName;
                    matchNametag = tag.IndexOf("096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tag.IndexOf("173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tag.IndexOf("049", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tag.IndexOf("939", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                bool matchGoName = false;
                if (ev.Door.GameObject is not null && !string.IsNullOrWhiteSpace(ev.Door.GameObject.name))
                {
                    string goName = ev.Door.GameObject.name;
                    matchGoName = goName.IndexOf("096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("049", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("939", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                Log.Info($"[CBT] InteractingDoor match inBreach={inBreach} matchScp={matchScp} type={matchType} room={matchRoom} name={matchName} nametag={matchNametag} go={matchGoName}");
            }

            if (inBreach && matchScp)
            {
                ev.IsAllowed = false;

                ForceLockDoorExiled(ev.Door);

                Timing.CallDelayed(0.05f, () =>
                {
                    if (roundActive && Time.time < breachEndTime)
                        ForceLockDoorExiled(ev.Door);
                });

                Timing.CallDelayed(0.2f, () =>
                {
                    if (roundActive && Time.time < breachEndTime)
                        ForceLockDoorExiled(ev.Door);
                });
            }

            if (Config.Debug)
                Log.Info($"[CBT] InteractingDoor breachLeft={Mathf.Max(0f, breachEndTime - Time.time):0.00}s denied={!ev.IsAllowed}");
        }

        private void ForceLockDoorExiled(Door door)
        {
            if (door is null)
                return;

            door.IsOpen = false;

            if (!door.DoorLockType.HasFlag(DoorLockType.AdminCommand))
                door.Base.ServerChangeLock(DoorLockReason.AdminCommand, true);
        }

        private static bool IsElevatorDoorExiled(Door door)
        {
            if (door?.Base is null)
                return false;

            return door.Base.GetType().Name.IndexOf("Elevator", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool IsScpDoorDuringBreachExiled(Door door)
        {
            if (door is null)
                return false;

            if (door.Type == DoorType.Scp049Armory)
                return false;

            if (IsElevatorDoorExiled(door))
                return false;

            if (!string.IsNullOrWhiteSpace(door.Name) && (door.Name.IndexOf("PT 00", StringComparison.OrdinalIgnoreCase) >= 0 || door.Name.IndexOf("Prison", StringComparison.OrdinalIgnoreCase) >= 0))
                return false;

            if (door.Nametag is not null && !string.IsNullOrWhiteSpace(door.Nametag.GetName) && (door.Nametag.GetName.IndexOf("PT 00", StringComparison.OrdinalIgnoreCase) >= 0 || door.Nametag.GetName.IndexOf("Prison", StringComparison.OrdinalIgnoreCase) >= 0))
                return false;

            if (door.GameObject is not null && !string.IsNullOrWhiteSpace(door.GameObject.name) && (door.GameObject.name.IndexOf("PT 00", StringComparison.OrdinalIgnoreCase) >= 0 || door.GameObject.name.IndexOf("Prison", StringComparison.OrdinalIgnoreCase) >= 0))
                return false;

            if (door.Rooms != null && door.Rooms.Any(r => r != null && r.Type == RoomType.Lcz173))
            {
                if (door.Name == "173_BOTTOM" || door.Name == "173_ARMORY" || door.Name == "173_CONNECTOR")
                    return false;
            }

            if (breachLockedDoorTypesExiled.Contains(door.Type))
                return true;

            if (door.Rooms is not null && door.Rooms.Any(r => r is not null && breachLockedRoomTypesExiled.Contains(r.Type)))
                return true;

            return false;
        }
#else
        public void OnPlayerInteractingDoor(PlayerInteractingDoorEventArgs ev)
        {
            if (!Config.IsEnabled || !roundActive || ev?.Door is null)
                return;

            if (Config.Debug)
            {
                string roomNames;
                if (ev.Door.Rooms is null)
                {
                    roomNames = "null";
                }
                else
                {
                    string[] names = Array.ConvertAll(ev.Door.Rooms, r => r is null ? string.Empty : r.Name.ToString());
                    roomNames = string.Join(",", names);
                }

                string goName = ev.Door.GameObject is null ? "null" : ev.Door.GameObject.name;
                LabApi.Features.Console.Logger.Info($"[CBT] InteractingDoor Player={ev.Player?.Nickname} DoorName={ev.Door.DoorName} NameTag={ev.Door.NameTag} GameObject={goName} Zone={ev.Door.Zone} Rooms={roomNames}");
            }

            if (Time.time < breachEndTime && IsScpDoorDuringBreachLabApi(ev.Door))
                ev.IsAllowed = false;
        }

        private bool IsScpDoorDuringBreachLabApi(Door door)
        {
            if (door is null || door.IsDestroyed)
                return false;

            if (breachLockedDoorNamesLabApi.Contains(door.DoorName))
                return true;

            Room[] rooms = door.Rooms;
            if (rooms != null && rooms.Length > 0 && Array.Exists(rooms, r => r != null && breachLockedRoomNamesLabApi.Contains(r.Name)))
                return true;

            bool lock049GateFallback = door.NameTag != null && door.NameTag.Equals("Unsecured", StringComparison.OrdinalIgnoreCase);
            if (lock049GateFallback)
                return true;

            if (!string.IsNullOrWhiteSpace(door.NameTag))
            {
                string tag = door.NameTag;
                if (tag.IndexOf("096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tag.IndexOf("173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tag.IndexOf("939", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }
#endif

        private void UpdateLocksIfNeeded()
        {
            if (!roundActive)
                return;

            if (Warhead.IsDetonated || Warhead.IsInProgress)
            {
                if (breachEndTime > 0f || isolationEndTime > 0f)
                {
                    breachEndTime = 0f;
                    isolationEndTime = 0f;
                    UnlockAllDoors();
                    TryReturnScp106();
                }
                return;
            }

            if (Time.time >= breachEndTime && breachEndTime > 0f)
            {
                breachEndTime = 0f;
                TryReturnScp106();

                pendingForceScp106Pocket = false;
                forceScp106Pocket = false;

                scpBreachStartMessageEndTime = 0f;
                scpBreachEndMessageEndTime = Time.time + Mathf.Max(0f, Config.ScpBreachMessageSeconds);
            }

            if (Time.time >= isolationEndTime && isolationEndTime > 0f)
                isolationEndTime = 0f;

            ApplyDoorLocks();
        }

        private void ApplyDoorLocks()
        {
#if EXILED
            foreach (Door door in Door.List)
            {
                if (door is null)
                    continue;

                if (door.Type == DoorType.Scp049Armory)
                    continue;

                if (IsElevatorDoorExiled(door))
                    continue;

                if (!string.IsNullOrWhiteSpace(door.Name) && (door.Name.Equals("049_ARMORY", StringComparison.OrdinalIgnoreCase) || door.Name.IndexOf("049_ARMORY", StringComparison.OrdinalIgnoreCase) >= 0))
                    continue;

                bool shouldLockByRoom = false;
                if (door.Rooms is not null)
                    shouldLockByRoom = door.Rooms.Any(r => r is not null && breachLockedRoomTypesExiled.Contains(r.Type));

                bool shouldLockByName = false;
                if (!string.IsNullOrWhiteSpace(door.Name))
                {
                    string name = door.Name;
                    shouldLockByName = name.IndexOf("096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("939", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                bool shouldLockByNametag = false;
                if (door.Nametag is not null && !string.IsNullOrWhiteSpace(door.Nametag.GetName))
                {
                    string tag = door.Nametag.GetName;
                    shouldLockByNametag = tag.IndexOf("096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tag.IndexOf("173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tag.IndexOf("939", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                bool shouldLockByGameObjectName = false;
                if (door.GameObject is not null && !string.IsNullOrWhiteSpace(door.GameObject.name))
                {
                    string goName = door.GameObject.name;
                    shouldLockByGameObjectName = goName.IndexOf("096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("939", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                bool shouldLockBreach = breachEndTime > 0f && Time.time < breachEndTime && IsScpDoorDuringBreachExiled(door);
                bool shouldLockIsolation = isolationEndTime > 0f && Time.time < isolationEndTime && (door.Type == DoorType.CheckpointLczA || door.Type == DoorType.CheckpointLczB);

                if (shouldLockBreach || shouldLockIsolation)
                {
                    ForceLockDoorExiled(door);
                    exiledLockedByPlugin.Add(door);
                }
                else
                {
                    if (exiledLockedByPlugin.Contains(door) && door.DoorLockType.HasFlag(DoorLockType.AdminCommand))
                    {
                        door.Base.ServerChangeLock(DoorLockReason.AdminCommand, false);
                        exiledLockedByPlugin.Remove(door);
                    }
                }
            }
#else
            foreach (Door door in Map.Doors)
            {
                if (door is null || door.IsDestroyed)
                    continue;

                bool shouldLockByRoom = false;
                Room[] rooms = door.Rooms;
                if (rooms != null && rooms.Length > 0)
                    shouldLockByRoom = Array.Exists(rooms, r => r != null && breachLockedRoomNamesLabApi.Contains(r.Name));

                bool lock049GateFallback = door.NameTag != null && door.NameTag.Equals("Unsecured", StringComparison.OrdinalIgnoreCase);

                bool lockByNameTagFallback = false;
                if (!string.IsNullOrWhiteSpace(door.NameTag))
                {
                    string tag = door.NameTag;
                    lockByNameTagFallback = tag.IndexOf("096", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tag.IndexOf("173", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tag.IndexOf("939", StringComparison.OrdinalIgnoreCase) >= 0;
                }

                bool shouldLockBreach = breachEndTime > 0f && Time.time < breachEndTime && IsScpDoorDuringBreachLabApi(door);
                bool shouldLockIsolation = isolationEndTime > 0f && Time.time < isolationEndTime && isolationLockedDoorNamesLabApi.Contains(door.DoorName);

                if (shouldLockBreach || shouldLockIsolation)
                {
                    door.IsOpened = false;
                    door.IsLocked = true;
                    labApiLockedByPlugin.Add(door);
                }
                else
                {
                    if (labApiLockedByPlugin.Contains(door) && door.IsLocked)
                    {
                        door.IsLocked = false;
                        labApiLockedByPlugin.Remove(door);
                    }
                }
            }
#endif
        }

        private void UnlockAllDoors()
        {
#if EXILED
            foreach (Door door in new List<Door>(exiledLockedByPlugin))
            {
                if (door is null)
                    continue;

                if (door.DoorLockType.HasFlag(DoorLockType.AdminCommand))
                    door.ChangeLock(DoorLockType.AdminCommand);
            }

            exiledLockedByPlugin.Clear();
#else
            foreach (Door door in new List<Door>(labApiLockedByPlugin))
            {
                if (door is null || door.IsDestroyed)
                    continue;
                door.IsLocked = false;
            }

            labApiLockedByPlugin.Clear();
#endif
        }

        // --- HUD & Messages ---

        private void StartHud()
        {
#if EXILED
            if (hudCoroutine.IsRunning)
                Timing.KillCoroutines(hudCoroutine);

            hudCoroutine = Timing.RunCoroutine(HudLoop());
#else
            _ = HudLoopLabApi();
#endif
        }

#if EXILED
        private IEnumerator<float> HudLoop()
        {
            while (roundActive)
            {
                UpdateLocksIfNeeded();
                ShowHudToAll();
                yield return Timing.WaitForSeconds(Mathf.Max(0.2f, Config.HudIntervalSeconds));
            }
        }
#else
        private async Task HudLoopLabApi()
        {
            while (roundActive)
            {
                UpdateLocksIfNeeded();
                ShowHudToAll();
                await Task.Delay(TimeSpan.FromSeconds(Mathf.Max(0.2f, Config.HudIntervalSeconds)));
            }
        }
#endif

        private void ShowHudToAll()
        {
            if (!roundActive)
                return;

#if EXILED
            if (Warhead.IsDetonated || Warhead.IsInProgress)
                return;

            // En EXILED, Map.IsLczDecontaminated se vuelve true justo cuando empieza el gas.
            if (Map.IsLczDecontaminated && deconDisplayEndTime <= 0f)
            {
                deconDisplayEndTime = Time.time + Mathf.Max(0f, Config.DeconDisplaySeconds);
            }

            bool isDecontaminating = deconDisplayEndTime > 0f && Time.time < deconDisplayEndTime;
#else
            if (Warhead.IsDetonated || Warhead.IsInProgress)
                return;

            bool isDecontaminating = deconDisplayEndTime > 0f && Time.time < deconDisplayEndTime && Decontamination.IsDecontaminating;
#endif

            if (Config.Debug && (isDecontaminating || (deconDisplayEndTime > 0f && Time.time < deconDisplayEndTime)))
                Log.Info($"[CBT] DeconHUD isDecontaminating={isDecontaminating} now={Time.time:0.00} deconDisplayEndTime={deconDisplayEndTime:0.00} oneMinuteEnd={lczDeconOneMinuteMessageEndTime:0.00}");

            string breach = FormatTime(Mathf.Max(0f, breachEndTime - Time.time));
            string isolation = FormatTime(Mathf.Max(0f, isolationEndTime - Time.time));

            string leftRed = "<color=red>«</color>";
            string rightRed = "<color=red>»</color>";

            bool showOneMinuteWarning = !isDecontaminating && lczDeconOneMinuteMessageEndTime > 0f && Time.time < lczDeconOneMinuteMessageEndTime;

            bool breachActive = breachEndTime > 0f && Time.time < breachEndTime;
            bool isolationActive = isolationEndTime > 0f && Time.time < isolationEndTime;

            bool scpMessageActive = (scpBreachStartMessageEndTime > 0f && Time.time < scpBreachStartMessageEndTime) ||
                (scpBreachEndMessageEndTime > 0f && Time.time < scpBreachEndMessageEndTime);

            string line1 = isDecontaminating
                ? $"<color=red>« {Plugin.Instance.Translation.HudDecontaminationInProgress} »</color>"
                : showOneMinuteWarning
                    ? $"{leftRed} {Plugin.Instance.Translation.HudDecontaminationOneMinute} {rightRed}"
                : breachActive
                    ? $"{leftRed} {Plugin.Instance.Translation.HudBreachCountdown.Replace("{time}", breach)} {rightRed}"
                    : isolationActive
                        ? $"{leftRed} {Plugin.Instance.Translation.HudIsolationCountdown.Replace("{time}", isolation)} {rightRed}"
                        : string.Empty;

            string line2 = (isDecontaminating || showOneMinuteWarning || breachActive) && isolationActive
                ? $"{leftRed} {Plugin.Instance.Translation.HudIsolationCountdown.Replace("{time}", isolation)} {rightRed}"
                : string.Empty;

            string msg = string.IsNullOrEmpty(line2) ? line1 : $"{line1}\n{line2}";

            if (string.IsNullOrEmpty(msg))
                return;

            string styled = $"<align=right><size=70%><line-height=85%><voffset=50em>{msg}</voffset></line-height></size></align>";

#if EXILED
            foreach (Player p in Player.List)
            {
                if (p.Role.Type == RoleTypeId.Spectator || p.Role.Type == RoleTypeId.Overwatch)
                    continue;

                bool hideIsolationForPlayer = Config.HideIsolationDuringScpMessageSeconds > 0f && scpMessageActive && p.IsScp;
                bool showScpBreachMessageForPlayer = p.IsScp && (Time.time < scpBreachStartMessageEndTime || Time.time < scpBreachEndMessageEndTime);

                if (hideIsolationForPlayer && !string.IsNullOrEmpty(msg))
                {
                    string tmpLine1 = line1;
                    string tmpLine2 = string.Empty;

                    if (isolationActive)
                    {
                        if (breachActive || isDecontaminating || showOneMinuteWarning)
                            tmpLine2 = string.Empty;
                        else
                            tmpLine1 = string.Empty;
                    }

                    string tmpMsg = string.IsNullOrEmpty(tmpLine2) ? tmpLine1 : $"{tmpLine1}\n{tmpLine2}";
                    if (!string.IsNullOrEmpty(tmpMsg))
                    {
                        string tmpStyled = $"<align=right><size=70%><line-height=85%><voffset=50em>{tmpMsg}</voffset></line-height></size></align>";
                        p.ShowHint(tmpStyled, Mathf.Max(0.5f, Config.HudIntervalSeconds + 0.3f));
                    }
                }

                if (showScpBreachMessageForPlayer)
                {
                    string header = $"<color=red><b><size=115%>{Plugin.Instance.Translation.ScpBreachTitle}</size></b></color>";
                    string sub = $"<color=red><size=85%>{Plugin.Instance.Translation.ScpBreachSubtitle}</size></color>";
                    string scpMsg = $"{header}\n{sub}";
                    string scpStyled = $"<align=center><line-height=90%><voffset=7em>{scpMsg}</voffset></line-height></align>";
                    p.ShowHint(scpStyled, 1.2f);
                }

                if (!hideIsolationForPlayer && !showScpBreachMessageForPlayer)
                    p.ShowHint(styled, Mathf.Max(0.5f, Config.HudIntervalSeconds + 0.3f));
            }
#else
            foreach (Player p in Player.List)
            {
                if (p.Role == PlayerRoles.RoleTypeId.Spectator || p.Role == PlayerRoles.RoleTypeId.Overwatch)
                    continue;

                p.SendHint(styled, Mathf.Max(0.2f, Config.HudIntervalSeconds + 0.1f));
            }
#endif
        }

        private static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            int m = s / 60;
            int r = s % 60;
            return $"{m:00}:{r:00}";
        }

        // --- Misc ---

        private void DumpDoorsForDebug()
        {
#if EXILED
            Log.Info("[ContainmentBreachTimers] Door dump (EXILED):");
            foreach (Door d in Door.List)
            {
                if (d is null)
                    continue;

                string roomTypes = d.Rooms is null
                    ? "null"
                    : string.Join(",", d.Rooms.Where(r => r is not null).Select(r => r.Type.ToString()));

                string nametag = d.Nametag is null ? "null" : d.Nametag.GetName;
                string goName = d.GameObject is null ? "null" : d.GameObject.name;

                Log.Info($"[CBT] Type={d.Type} Name={d.Name} Nametag={nametag} GameObject={goName} Rooms={roomTypes}");
            }
#else
            LabApi.Features.Console.Logger.Info("[ContainmentBreachTimers] Door dump (LabAPI):");
            foreach (Door d in Map.Doors)
            {
                if (d is null || d.IsDestroyed)
                    continue;

                string roomNames;
                if (d.Rooms is null)
                {
                    roomNames = "null";
                }
                else
                {
                    string[] names = Array.ConvertAll(d.Rooms, r => r is null ? string.Empty : r.Name.ToString());
                    roomNames = string.Join(",", names);
                }

                string goName = d.GameObject is null ? "null" : d.GameObject.name;

                LabApi.Features.Console.Logger.Info($"[CBT] DoorName={d.DoorName} NameTag={d.NameTag} GameObject={goName} Zone={d.Zone} Rooms={roomNames}");
            }
#endif
        }

#if EXILED
        public void OnAnnouncingDecontamination(AnnouncingDecontaminationEventArgs ev)
        {
            if (!Config.IsEnabled || !roundActive || ev is null)
                return;

            if (Config.Debug)
                Log.Info($"[CBT] DeconEvent state={ev.State} time={Time.time:0.00}");

            if (ev.State == DecontaminationState.Remain1Minute)
            {
                lczDeconOneMinuteMessageEndTime = Time.time + 60f;
            }
        }

        private void DenyGeneratorIfInBreach(Exiled.API.Features.Player player, ref bool isAllowed)
        {
            if (!Config.IsEnabled || !roundActive)
                return;

            if (!Config.LockGeneratorsDuringBreach)
                return;

            if (Time.time >= breachEndTime)
                return;

            isAllowed = false;

            if (player is null)
                return;

            string message = Config.GeneratorLockedMessage;

            if (string.IsNullOrWhiteSpace(message) && Plugin.Instance is not null)
                message = Plugin.Instance.Translation.GeneratorLockedMessage;

            if (!string.IsNullOrWhiteSpace(message))
                player.ShowHint(message, 3f);
        }

        public void OnPlayerOpeningGenerator(OpeningGeneratorEventArgs ev)
        {
            if (ev is null)
                return;

            bool allowed = ev.IsAllowed;
            DenyGeneratorIfInBreach(ev.Player, ref allowed);
            ev.IsAllowed = allowed;
        }

        public void OnScp079ChangingCamera(ChangingCameraEventArgs ev)
        {
            if (!Config.IsEnabled || !roundActive)
                return;

            if (!Config.LockScp079CamerasDuringBreach)
                return;

            if (Time.time < breachEndTime)
                ev.IsAllowed = false;
        }
#else
        public void OnScp079ChangingCamera(Scp079ChangingCameraEventArgs ev)
        {
            if (!Config.IsEnabled || !roundActive)
                return;

            if (!Config.LockScp079CamerasDuringBreach)
                return;

            if (Time.time < breachEndTime)
                ev.IsAllowed = false;
        }

        public void OnLczDecontaminationAnnounced(LczDecontaminationAnnouncedEventArgs ev)
        {
            if (!Config.IsEnabled || !roundActive || ev is null)
                return;

            if (ev.Phase == 3)
                lczDeconOneMinuteMessageEndTime = Time.time + 60f;

            if (ev.Phase == 1)
            {
                lczDeconOneMinuteMessageEndTime = 0f;
                deconDisplayEndTime = Time.time + Mathf.Max(0f, Config.DeconDisplaySeconds);
            }
        }

        public void OnPlayerInteractingGenerator(PlayerInteractingGeneratorEventArgs ev)
        {
            if (!Config.IsEnabled || !roundActive || ev?.Player is null)
                return;

            if (Config.LockGeneratorsDuringBreach && Time.time < breachEndTime)
            {
                ev.IsAllowed = false;
                if (!string.IsNullOrWhiteSpace(Config.GeneratorLockedMessage))
                    ev.Player.SendHint(Config.GeneratorLockedMessage, 3f);
            }
        }
#endif
    }
}
