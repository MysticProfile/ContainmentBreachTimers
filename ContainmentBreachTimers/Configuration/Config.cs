#if EXILED
using Exiled.API.Interfaces;
#endif
using System.ComponentModel;

namespace ContainmentBreachTimers.Configuration
{
#if EXILED
    public sealed class Config : IConfig
#else
    public sealed class Config
#endif
    {
        [Description("Is the plugin enabled")]
        public bool IsEnabled { get; set; } = true;

        [Description("Enable debug logs")]
        public bool Debug { get; set; } = false;

        [Description("Containment breach lock duration in seconds")]
        public float BreachSeconds { get; set; } = 60f;

        [Description("Isolation lock duration (LCZ) in seconds")]
        public float IsolationSeconds { get; set; } = 120f;

        [Description("If true, SCP-079 cannot change camera during breach timer")]
        public bool LockScp079CamerasDuringBreach { get; set; } = true;

        [Description("If true, SCP-106 is forced into pocket dimension on spawn and returned when breach ends")]
        public bool ForceScp106PocketDuringBreach { get; set; } = true;

        [Description("HUD update interval in seconds")]
        public float HudIntervalSeconds { get; set; } = 1f;

        [Description("Whether to lock generators during containment breach")]
        public bool LockGeneratorsDuringBreach { get; set; } = true;

        [Description("Message to show when a player tries to interact with a generator during breach")]
        public string GeneratorLockedMessage { get; set; } = "Los generadores están bloqueados durante la brecha de contención";

        [Description("How many seconds to show the 'Decontamination in Progress' message")]
        public float DeconDisplaySeconds { get; set; } = 10f;

        [Description("How many seconds to show the SCP breach message")]
        public float ScpBreachMessageSeconds { get; set; } = 3f;

        [Description("While the SCP breach message is showing, hide the Isolation HUD line for this many seconds to prevent flicker")]
        public float HideIsolationDuringScpMessageSeconds { get; set; } = 3f;
    }
}
