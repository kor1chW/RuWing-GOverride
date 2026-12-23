using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using FBW = ControlsFilter.FlyByWire;

[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyTitle("RuWing-GOverride")]
[assembly: AssemblyProduct("RuWing-GOverride")]
[assembly: AssemblyCompany("kor1chW")]
[assembly: InternalsVisibleTo("Tests")]

namespace GOverride
{
    [BepInPlugin(Id, "RuWing-GOverride", "1.0.0")]
    [BepInProcess("NuclearOption.exe")]
    [BepInIncompatibility("NOCobra")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "com.ruwing.goverride";
        private readonly OverrideState state = new OverrideState();
        private ConfigEntry<bool> hostG, hostAoA;
        private HostPolicy network;
        private SettingsPanel panel;
        private Bindings bindings;
        private FlightHud hud;
        private Aircraft aircraft;
        private FBW controller;
        private GameState session;
        private bool ready, focused, suspended, hookInstalled;
        private Limits supported;
        private float refreshAfter;
        private int failures;
        private AirframeLoads loads;

        private void Awake()
        {
            try
            {
                hostG = Config.Bind("Host", "AllowG", false, "Authorize G override for pilots in your multiplayer session.");
                hostAoA = Config.Bind("Host", "AllowAoA", false, "Authorize angle-of-attack override in your multiplayer session.");
                network = new HostPolicy(Logger);
                Logger.LogInfo("Nuclear Option " + Application.version + " / Unity " + Application.unityVersion);
                if (!Application.isBatchMode)
                {
                    bindings = new Bindings(Config, Logger);
                    panel = new SettingsPanel(Config, bindings, network, hostG, hostAoA, ResetFlight);
                    hud = new FlightHud(Logger);
                    loads = new AirframeLoads(Logger);
                    focused = Application.isFocused;
                    try
                    {
                        FlightHooks.Install(Logger);
                        hookInstalled = true;
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError("Flight controls unavailable. Stock controls retained. " + ex);
                        FlightHooks.Uninstall();
                    }
                }
                ready = true;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex);
                Shutdown();
                enabled = false;
            }
        }

        private void ResetFlight()
        {
            state.Reset();
            FlightHooks.Clear();
            if (hud != null) hud.Show(null, false);
        }

        private void OnApplicationFocus(bool value)
        {
            focused = value;
            if (!value) Interrupt();
        }

        private void OnApplicationPause(bool value)
        {
            suspended = value;
            if (value) Interrupt();
        }

        private void Interrupt()
        {
            if (panel == null) return;
            bindings.CancelCapture();
            bindings.Poll(false);
            if (!panel.Toggle || panel.ResetOnPause || bindings.SourceLost) ResetFlight();
        }

        private static bool TextEntry()
        {
            if (CursorManager.GetFlag(CursorFlags.Chat)) return true;
            EventSystem events = EventSystem.current;
            GameObject go = events ? events.currentSelectedGameObject : null;
            if (!go) return false;
            var tmp = go.GetComponent<TMPro.TMP_InputField>();
            if (tmp && tmp.isFocused) return true;
            var legacy = go.GetComponent<UnityEngine.UI.InputField>();
            return legacy && legacy.isFocused;
        }

        private void Update()
        {
            if (!ready) return;
            try
            {
                Limits grants = network.Poll(hostG.Value, hostAoA.Value);
                if (panel == null) return;
                float now = Time.realtimeSinceStartup;
                panel.Tick(now);
                GameState game = GameManager.gameState;
                Aircraft local = null;
                if ((game != GameState.SinglePlayer && game != GameState.Multiplayer) ||
                    !GameManager.GetLocalAircraft(out local) || !FlightHooks.Manual(local))
                    local = null;

                ControlsFilter filter = local ? local.GetControlsFilter() : null;
                FBW fbw = filter == null || filter is HeloControlsFilter ? null : filter.GetFlyByWire();
                bool changed = game != session || !ReferenceEquals(aircraft, local) ||
                               !ReferenceEquals(controller, fbw);
                if (changed)
                {
                    loads.Clear();
                    ResetFlight();
                    aircraft = local;
                    controller = fbw;
                    session = game;
                    refreshAfter = 0;
                    supported = Limits.None;
                }

                bool pause = !focused || suspended || !Application.isFocused ||
                    Time.timeScale <= 0f || GameplayUI.GameIsPaused || panel.InSettings;
                const CursorFlags blocked = CursorFlags.Chat | CursorFlags.Dialogue |
                    CursorFlags.SelectionMenu | CursorFlags.Loading | CursorFlags.GameMenu |
                    CursorFlags.NotInGame | CursorFlags.EmptyScene | CursorFlags.Map | CursorFlags.CameraControlUI;
                bool input = local && !changed && !pause && (CursorManager.GetFlags() & blocked) == 0 &&
                    !TextEntry() && !bindings.Capturing;
                bindings.Poll(input);

                if (!local || (pause && (!panel.Toggle || panel.ResetOnPause)) ||
                    (panel.Toggle && bindings.SourceLost))
                {
                    if (state.Active != Limits.None || state.Label(now) != null) ResetFlight();
                    return;
                }

                if (now >= refreshAfter || bindings.Pressed)
                {
                    supported = hookInstalled ? FlightHooks.Supported(fbw) : Limits.None;
                    refreshAfter = now + .25f;
                }
                if (fbw == null || !fbw.Enabled) supported = Limits.None;
                Limits choice = panel.Selected;
                // Even when Toggle survives Alt+Tab, revocations must be honoured.
                if (input)
                    state.Input(panel.Toggle, bindings.Pressed, bindings.Held, bindings.SourceLost,
                                choice, supported, grants, now);
                else if (panel.Toggle)
                    state.Restrict(choice & supported & grants);
                else
                    state.Reset();

                FlightHooks.Set(local, fbw, state.Active, game);
            }
            catch (Exception ex)
            {
                ResetFlight();
                if (failures++ < 3) Logger.LogError(ex);
            }
        }

        private void FixedUpdate()
        {
            if (!ready || loads == null || panel == null) return;
            bool local = GameManager.gameState == session && controller != null &&
                         controller.Enabled && supported != Limits.None;
            loads.Tick(local ? aircraft : null, state.Active != Limits.None, panel.Fatigue);
        }

        private void LateUpdate()
        {
            if (ready && hud != null)
                hud.Show(state.Label(Time.realtimeSinceStartup), state.Active == Limits.None, loads.Alert);
        }

        private void Shutdown()
        {
            ready = false;
            if (loads != null) loads.Clear();
            ResetFlight();
            if (network != null) network.Dispose();
            if (hookInstalled) FlightHooks.Uninstall();
            if (panel != null) panel.Dispose();
            if (bindings != null) bindings.Dispose();
            if (hud != null) hud.Dispose();
            hookInstalled = false;
            network = null;
            panel = null;
            bindings = null;
            hud = null;
        }

        private void OnDisable() { Shutdown(); }
    }
}
