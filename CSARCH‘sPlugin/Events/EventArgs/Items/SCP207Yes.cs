using Exiled.API.Enums;
using Exiled.Events.EventArgs.Player;

namespace CSARCHsPlugins.Events.EventArgs.Items
{
    public class SCP207Yes
    {
        private readonly Config config;
        public SCP207Yes(Config config)
        {
            this.config = config;
        }
        public void OnHurting(HurtingEventArgs ev)
        {
            if (config.SCP207?.Enabled != true || ev?.DamageHandler?.Type != DamageType.Scp207)
                return;

            ev.IsAllowed = false;
        }
    }
}
