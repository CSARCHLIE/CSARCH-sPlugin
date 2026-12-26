using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LightContainmentZoneDecontamination;
using MEC;
using DecontaminationController = LightContainmentZoneDecontamination.DecontaminationController;
using ExiledLog = Exiled.API.Features.Log;

namespace CSARCHsPlugins.Events.EventArgs.Server
{
    internal sealed class Lcz15min
    {
        private const string HarmonyId = "CSARCHsPlugins.Lcz15min";
        private const int ExpectedPhaseCount = 6;
        private const double DefaultDurationSeconds = 900d;
        private const float DebugIntervalSeconds = 10f;

        private static Lcz15min instance;

        private readonly Lcz15minConfig config;
        private readonly Stopwatch stopwatch = new Stopwatch();
        private Harmony harmony;
        private CoroutineHandle debugCoroutine;
        private DecontaminationController controller;
        private DecontaminationPhase[] originalPhases;
        private float[] originalTriggers;
        private bool isInitialized;
        private bool isRoundActive;
        private bool hasHandledRoundStart;

        public Lcz15min(Lcz15minConfig config)
        {
            this.config = config;
        }

        public void Initialize()
        {
            if (isInitialized)
                return;

            instance = this;
            try
            {
                MethodInfo getter = AccessTools.PropertyGetter(typeof(DecontaminationController), nameof(DecontaminationController.ElapsedTime));
                if (getter == null)
                    throw new MissingMethodException(typeof(DecontaminationController).FullName, "get_ElapsedTime");

                harmony = new Harmony(HarmonyId);
                MethodInfo prefix = typeof(Lcz15min).GetMethod(nameof(ElapsedTimePrefix), BindingFlags.NonPublic | BindingFlags.Static);
                harmony.Patch(getter, prefix: new HarmonyMethod(prefix));
                isInitialized = true;
                ExiledLog.Info("[LCZ15Min] Real-time decontamination timing patch installed.");
            }
            catch (Exception exception)
            {
                try
                {
                    harmony?.UnpatchAll(HarmonyId);
                }
                catch (Exception cleanupException)
                {
                    ExiledLog.Error($"[LCZ15Min] Failed to roll back a partial timer patch: {cleanupException}");
                }

                harmony = null;
                instance = null;
                ExiledLog.Error($"[LCZ15Min] Failed to install the native timer patch: {exception}");
            }
        }

        public void OnWaitingForPlayers()
        {
            StopTimer();
            isRoundActive = false;
            hasHandledRoundStart = false;
            RestoreOriginalPhases(safeToRestore: true);
        }

        public void OnRoundEnded(Exiled.Events.EventArgs.Server.RoundEndedEventArgs ev)
        {
            StopTimer();
            isRoundActive = false;
        }

        public void OnRestartingRound()
        {
            StopTimer();
            isRoundActive = false;
            hasHandledRoundStart = false;
        }

        public void OnRoundStarted()
        {
            if (hasHandledRoundStart)
                return;
            hasHandledRoundStart = true;

            if (!isInitialized)
            {
                ExiledLog.Error("[LCZ15Min] Timer patch is unavailable; native decontamination timing was not changed.");
                return;
            }

            if (!IsFinite(config.InitialDelay) || config.InitialDelay < 0f ||
                !IsFinite(config.Duration) || config.Duration <= 0f ||
                !IsFinite((double)config.InitialDelay + config.Duration))
            {
                ExiledLog.Error("[LCZ15Min] Invalid timing configuration; InitialDelay must be non-negative and Duration must be positive finite seconds.");
                return;
            }

            DecontaminationController currentController = DecontaminationController.Singleton;
            if (currentController == null)
            {
                ExiledLog.Error("[LCZ15Min] Native decontamination controller is unavailable; timing was not changed.");
                return;
            }

            if (currentController.DecontaminationOverride != DecontaminationStatus.Countdown)
            {
                ExiledLog.Warn("[LCZ15Min] Native decontamination is already disabled or forced; respecting the administrator's setting.");
                return;
            }

            try
            {
                CaptureOriginalPhases(currentController);
                if (!TryBuildTargetTriggers(originalPhases, out float[] targetTriggers, out string validationError))
                {
                    ExiledLog.Error($"[LCZ15Min] {validationError} Native phase data was left unchanged.");
                    return;
                }

                ApplyTargetTriggers(currentController, targetTriggers);
                controller = currentController;
                stopwatch.Reset();
                stopwatch.Start();
                isRoundActive = true;

                ExiledLog.Info($"[LCZ15Min] Countdown starts at {config.InitialDelay:F0}s; decontamination starts at {config.InitialDelay + config.Duration:F0}s.");
                if (config.Debug)
                    LogOriginalPhases();
                if (Math.Abs(config.Duration - DefaultDurationSeconds) > 0.01d)
                    ExiledLog.Warn("[LCZ15Min] The native announcement audio/subtitles may retain fixed 15-minute warning text while Duration is customized.");

                if (config.Debug)
                    debugCoroutine = Timing.RunCoroutine(DebugLoop());
            }
            catch (Exception exception)
            {
                isRoundActive = false;
                stopwatch.Reset();
                RestoreOriginalPhases(safeToRestore: true);
                ExiledLog.Error($"[LCZ15Min] Failed to apply native phase timings; original phase data was restored: {exception}");
            }
        }

        public void Stop()
        {
            StopTimer();
            isRoundActive = false;
            hasHandledRoundStart = false;

            if (Exiled.API.Features.Round.IsLobby)
                RestoreOriginalPhases(safeToRestore: true);

            try
            {
                harmony?.UnpatchAll(HarmonyId);
            }
            catch (Exception exception)
            {
                ExiledLog.Error($"[LCZ15Min] Failed to remove the timer patch: {exception}");
            }
            finally
            {
                harmony = null;
                isInitialized = false;
                if (ReferenceEquals(instance, this))
                    instance = null;
            }
        }

        private bool TryBuildTargetTriggers(DecontaminationPhase[] phases, out float[] triggers, out string error)
        {
            triggers = null;
            error = null;
            if (phases == null || phases.Length != ExpectedPhaseCount)
            {
                error = $"Expected {ExpectedPhaseCount} native phases, found {phases?.Length ?? 0}; refusing to guess phase meanings.";
                return false;
            }

            for (int i = 0; i < phases.Length; i++)
            {
                if (phases[i] == null || !IsFinite(phases[i].TimeTrigger) ||
                    !Enum.IsDefined(typeof(PhaseFunction), phases[i].Function) ||
                    (i > 0 && phases[i].TimeTrigger <= phases[i - 1].TimeTrigger))
                {
                    error = $"Native phase {i} has invalid, unordered, or unsupported timing/function data.";
                    return false;
                }
            }

            if (phases[phases.Length - 1].Function != PhaseFunction.Final)
            {
                error = "The final native phase is not the original Final phase; refusing to alter the timeline.";
                return false;
            }

            if (!phases.Take(phases.Length - 1).Any(phase => phase.Function == PhaseFunction.OpenCheckpoints))
            {
                error = "No original OpenCheckpoints phase was found; refusing to risk removing automatic checkpoint opening.";
                return false;
            }

            double duration = config.Duration;
            double countdownScale = duration / DefaultDurationSeconds;
            double[] offsets = { 0d, 300d, 600d, 840d, 870d, 900d };
            triggers = offsets.Select(offset => (float)(config.InitialDelay + offset * countdownScale)).ToArray();
            for (int i = 0; i < triggers.Length; i++)
            {
                if (!IsFinite(triggers[i]) || (i > 0 && triggers[i] <= triggers[i - 1]))
                {
                    triggers = null;
                    error = "Configured timing values do not produce a finite, strictly increasing phase schedule.";
                    return false;
                }
            }

            return true;
        }

        private void CaptureOriginalPhases(DecontaminationController currentController)
        {
            if (ReferenceEquals(controller, currentController) && originalPhases != null)
                return;

            controller = currentController;
            DecontaminationPhase[] phases = currentController.DecontaminationPhases;
            originalPhases = phases;
            originalTriggers = phases?.Select(phase => phase?.TimeTrigger ?? float.NaN).ToArray();
        }

        private static void ApplyTargetTriggers(DecontaminationController targetController, float[] targetTriggers)
        {
            for (int i = 0; i < targetTriggers.Length; i++)
                targetController.DecontaminationPhases[i].TimeTrigger = targetTriggers[i];

            for (int i = 0; i < targetTriggers.Length; i++)
            {
                if (Math.Abs(targetController.DecontaminationPhases[i].TimeTrigger - targetTriggers[i]) > 0.01f)
                    throw new InvalidOperationException($"Native phase {i} did not retain its requested trigger time.");
            }
        }

        private void RestoreOriginalPhases(bool safeToRestore)
        {
            if (originalPhases == null)
                return;

            if (!safeToRestore)
            {
                ExiledLog.Warn("[LCZ15Min] Kept modified phase timings during an active round to avoid triggering stale phases.");
                return;
            }

            if (controller != null)
            {
                try
                {
                    for (int i = 0; i < originalPhases.Length; i++)
                        if (originalPhases[i] != null)
                            originalPhases[i].TimeTrigger = originalTriggers[i];
                }
                catch (Exception exception)
                {
                    ExiledLog.Error($"[LCZ15Min] Failed to restore native phase data in the lobby: {exception}");
                    return;
                }
            }

            originalPhases = null;
            originalTriggers = null;
            controller = null;
        }

        private void LogOriginalPhases()
        {
            string triggers = string.Join(", ", originalTriggers.Select(trigger => trigger.ToString("F1")));
            string functions = string.Join(", ", originalPhases.Select(phase => phase.Function.ToString()));
            ExiledLog.Debug($"[LCZ15Min] Original phase triggers: {triggers}");
            ExiledLog.Debug($"[LCZ15Min] Original phase functions: {functions}");
        }

        private IEnumerator<float> DebugLoop()
        {
            while (isRoundActive && stopwatch.IsRunning)
            {
                double elapsed = stopwatch.Elapsed.TotalSeconds;
                double expectedRemaining = Math.Max(0d, Math.Min(config.Duration, config.InitialDelay + config.Duration - elapsed));
                double nativeElapsed = controller._timeElapsed;
                double nativeRemaining = Math.Max(0d, Math.Min(config.Duration, config.InitialDelay + config.Duration - nativeElapsed));
                ExiledLog.Debug($"[LCZ15Min] Real elapsed: {elapsed:F1}s; Expected remaining: {expectedRemaining:F1}s; Native remaining: {nativeRemaining:F1}s; Time deviation: {nativeRemaining - expectedRemaining:F1}s.");
                yield return Timing.WaitForSeconds(DebugIntervalSeconds);
            }
        }

        private void StopTimer()
        {
            stopwatch.Stop();
            if (Timing.IsRunning(debugCoroutine))
                Timing.KillCoroutines(debugCoroutine);
            debugCoroutine = default(CoroutineHandle);
        }

        private static bool ElapsedTimePrefix(ref float __result)
        {
            Lcz15min current = instance;
            if (current == null || !current.isRoundActive || !current.stopwatch.IsRunning)
                return true;

            __result = (float)current.stopwatch.Elapsed.TotalSeconds;
            return false;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
