#if EXILED
using Exiled.API.Interfaces;

namespace ContainmentBreachTimers
{
    public sealed class Translation : ITranslation
    {
        public string GeneratorLockedMessage { get; set; } = "Los generadores están bloqueados durante la brecha de contención";

        public string ScpBreachTitle { get; set; } = "Brecha de contencion iniciada";

        public string ScpBreachSubtitle { get; set; } = "Mata a todos los humanos posibles";

        public string HudDecontaminationInProgress { get; set; } = "Descontaminacion en Proceso";

        public string HudDecontaminationOneMinute { get; set; } = "Descontaminacion LCZ: 1 minuto";

        public string HudBreachCountdown { get; set; } = "Brecha de contencion en: {time}";

        public string HudIsolationCountdown { get; set; } = "Aislamiento: {time}";
    }
}
#endif
