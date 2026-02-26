using Exiled.API.Enums;
using Exiled.API.Features;
using System;
using ContainmentBreachTimers.Configuration;

namespace ContainmentBreachTimers
{
    public class Plugin : Plugin<Config, Translation>
    {
        public static Plugin Instance { get; private set; }

        public override string Name => "ContainmentBreachTimers";
        public override string Author => "Mystic";
        public override PluginPriority Priority => PluginPriority.Last;
        public override Version Version => new Version(1, 0, 0);
        public override Version RequiredExiledVersion => new Version(9, 13, 1);

        private EventHandler _eventHandler;

        public override void OnEnabled()
        {
            Instance = this;
            _eventHandler = new EventHandler();

            RegisterEvents();

            base.OnEnabled();
        }

        public override void OnDisabled()
        {
            UnregisterEvents();
            _eventHandler = null;
            Instance = null;

            base.OnDisabled();
        }

        private void RegisterEvents()
        {
            Exiled.Events.Handlers.Server.WaitingForPlayers += _eventHandler.OnWaitingForPlayers;
            Exiled.Events.Handlers.Server.RoundStarted += _eventHandler.OnRoundStarted;
            Exiled.Events.Handlers.Server.RoundEnded += _eventHandler.OnRoundEnded;
            Exiled.Events.Handlers.Map.AnnouncingDecontamination += _eventHandler.OnAnnouncingDecontamination;
            Exiled.Events.Handlers.Player.Spawned += _eventHandler.OnPlayerSpawned;
            Exiled.Events.Handlers.Player.EnteringPocketDimension += _eventHandler.OnEnteringPocketDimension;
            Exiled.Events.Handlers.Player.EscapingPocketDimension += _eventHandler.OnEscapingPocketDimension;
            Exiled.Events.Handlers.Player.Hurting += _eventHandler.OnHurting;
            Exiled.Events.Handlers.Player.Dying += _eventHandler.OnPlayerDying;
            Exiled.Events.Handlers.Player.InteractingDoor += _eventHandler.OnPlayerInteractingDoor;
            Exiled.Events.Handlers.Player.OpeningGenerator += _eventHandler.OnPlayerOpeningGenerator;
            Exiled.Events.Handlers.Scp079.ChangingCamera += _eventHandler.OnScp079ChangingCamera;
        }

        private void UnregisterEvents()
        {
            Exiled.Events.Handlers.Server.WaitingForPlayers -= _eventHandler.OnWaitingForPlayers;
            Exiled.Events.Handlers.Server.RoundStarted -= _eventHandler.OnRoundStarted;
            Exiled.Events.Handlers.Server.RoundEnded -= _eventHandler.OnRoundEnded;
            Exiled.Events.Handlers.Map.AnnouncingDecontamination -= _eventHandler.OnAnnouncingDecontamination;
            Exiled.Events.Handlers.Player.Spawned -= _eventHandler.OnPlayerSpawned;
            Exiled.Events.Handlers.Player.EnteringPocketDimension -= _eventHandler.OnEnteringPocketDimension;
            Exiled.Events.Handlers.Player.EscapingPocketDimension -= _eventHandler.OnEscapingPocketDimension;
            Exiled.Events.Handlers.Player.Hurting -= _eventHandler.OnHurting;
            Exiled.Events.Handlers.Player.Dying -= _eventHandler.OnPlayerDying;
            Exiled.Events.Handlers.Player.InteractingDoor -= _eventHandler.OnPlayerInteractingDoor;
            Exiled.Events.Handlers.Player.OpeningGenerator -= _eventHandler.OnPlayerOpeningGenerator;
            Exiled.Events.Handlers.Scp079.ChangingCamera -= _eventHandler.OnScp079ChangingCamera;
        }
    }
}
