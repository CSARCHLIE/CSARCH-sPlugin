using Exiled.API.Features.Ragdoll;
using CSARCHsPlugins.API.Enums;
using Exiled.API.Features;
using Exiled.API.Features.Pickups;
using Exiled.Events.EventArgs.Server;
using MEC;
using System.Collections.Generic;
using System.Linq;

namespace CSARCHsPlugins.Events.EventArgs.Server
{
    public class Cleaner
    {
        private readonly Config _config;
        private CoroutineHandle _loop;

        public Cleaner(Config config)
        {
            _config = config;
        }
        public void Start()
        {
            if (!_config.Cleaner.Enabled || Timing.IsRunning(_loop))
                return;

            if (float.IsNaN(_config.Cleaner.Interval) || float.IsInfinity(_config.Cleaner.Interval) || _config.Cleaner.Interval <= 0f)
            {
                Log.Error("[Cleaner] Interval must be a finite positive number of seconds.");
                return;
            }

            _loop = Timing.RunCoroutine(CleanLoop());
            Log.Info("[Cleaner] 已启动");
        }

        public void Stop()
        {
            if (!Timing.IsRunning(_loop))
                return;

            Timing.KillCoroutines(_loop);
            Log.Info("[Cleaner] 已停止");
        }

        public void OnRoundEnded(RoundEndedEventArgs ev) => Stop();

        private IEnumerator<float> CleanLoop()
        {
            float interval = _config.Cleaner.Interval;
            while (_config.Cleaner.Enabled)
            {
                yield return Timing.WaitForSeconds(interval);
                if (!Round.IsStarted || Round.IsEnded || !_config.Cleaner.Enabled)
                    yield break;

                CleanMap();
            }
        }
        public void CleanMap()
        {
            int rag = 0;
            int ammo = 0;
            if (_config.Cleaner.CleanRagdolls)
            {
                foreach (var r in Ragdoll.List.ToList())
                {
                    if (r.Owner == null)
                        continue;
                    r.Destroy();
                    rag++;
                }
            }
            if (_config.Cleaner.CleanAmmo)
            {
                foreach (var p in Pickup.List.ToList())
                {
                    var ammoPickup = p as Exiled.API.Features.Pickups.AmmoPickup;
                    if (ammoPickup == null)
                        continue;
                    if (ammoPickup.InUse)
                        continue;
                    ammoPickup.Destroy();
                    ammo++;
                }
            }
            Log.Info($"[Cleaner] 清理完成 | 尸体:{rag} 弹药:{ammo}");
            if (!_config.Cleaner.AnnounceOnClean || _config.Cleaner.BroadcastDuration == 0)
                return;

            string msg = (_config.Cleaner.BroadcastMessage ?? string.Empty)
                .Replace("{rag}", rag.ToString())
                .Replace("{ammo}", ammo.ToString());
            Map.Broadcast(_config.Cleaner.BroadcastDuration, $"{_config.Cleaner.BroadcastPrefix}{msg}");
        }
    }
}
