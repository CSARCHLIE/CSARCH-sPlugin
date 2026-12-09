using CSARCHsPlugins.Events.Handlers;
using Exiled.API.Features;
using System;

namespace CSARCHsPlugins
{
    public class Plugin : Plugin<Config>
    {
        public override string Author => "CSARCH";
        public override string Name => "CSARCH's Plugin";
        public override string Prefix => "CSARCH's Plugin";
        public override Version Version => typeof(Plugin).Assembly.GetName().Version;
        public override Version RequiredExiledVersion => new Version(9, 15, 3);
        private EventRegistrar handlers;

        public override void OnEnabled()
        {
            if (handlers != null)
                return;

            Log.Info($@"
╔══════════════════════════════════════════════════════╗
                     CSARCH's Plugin
╠══════════════════════════════════════════════════════╣
  Version : {Version}
  Author  : {Author}
  Loaded  : {DateTime.Now:yyyy-MM-dd HH:mm:ss}
╠══════════════════════════════════════════════════════╣
");

            if (!Config.IsEnabled)
            {
                Log.Warn("Plugin disabled by configuration.");
                base.OnEnabled();
                return;
            }

            handlers = new EventRegistrar(Config);
            try
            {
                handlers.Register();
            }
            catch
            {
                StopHandlers();
                throw;
            }

            Log.Warn("CSARCH's Plugin initialization completed.");
        
        Log.Info(@"
Welcome use:
   ██████╗███████╗ █████╗ ██████╗  ██████╗██╗  ██╗
  ██╔════╝██╔════╝██╔══██╗██╔══██╗██╔════╝██║  ██║
  ██║     ███████╗███████║██████╔╝██║     ███████║
  ██║     ╚════██║██╔══██║██╔══██╗██║     ██╔══██║
  ╚██████╗███████║██║  ██║██║  ██║╚██████╗██║  ██║
   ╚═════╝╚══════╝╚═╝  ╚═╝╚═╝  ╚═╝ ╚═════╝╚═╝  ╚═╝

        Copyright ©  2025-2026 CSARCH. All rights reserved.
╚══════════════════════════════════════════════════════╝
");

        }
        public override void OnDisabled()
        {
            Log.Info("插件已卸载，感谢使用");
            try
            {
                StopHandlers();
            }
            finally
            {
                base.OnDisabled();
            }
        }

        private void StopHandlers()
        {
            EventRegistrar registeredHandlers = handlers;
            handlers = null;
            registeredHandlers?.Unregister();
        }

    }
}
