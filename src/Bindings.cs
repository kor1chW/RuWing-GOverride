using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;
using Rewired;
using UnityEngine;

namespace GOverride
{
    // Read the same physical controllers as the game without changing its maps.
    internal sealed class Bindings : IDisposable
    {
        private sealed class Device
        {
            public string Key;
            public string Name;
            public int Slot;
            public Controller Controller;
            public ConfigEntry<int> Binding;
            public bool Armed;
            public bool Down;

            public bool IsKeyboard { get { return Key == "Keyboard"; } }

            public bool Read()
            {
                int id = Binding.Value;
                if (id < 0) return false;
                return IsKeyboard
                    ? ((Keyboard)Controller).GetKey((KeyCode)id)
                    : Controller.GetButtonById(id);
            }

            // A button held through reconnect, menu dismissal, or a focus change
            // must return to neutral before it can command another manoeuvre.
            public bool Step(bool allow)
            {
                if (!allow || Controller == null || !Controller.enabled)
                {
                    Armed = Down = false;
                    return false;
                }
                bool value = Read();
                if (!value) Armed = true;
                bool pressed = Armed && value && !Down;
                Down = Armed && value;
                return pressed;
            }
        }

        private readonly ConfigFile config;
        private readonly ManualLogSource log;
        private readonly List<Device> devices = new List<Device>();
        private Device listening, lastSource;
        private int lastButton;
        private float deadline;
        private bool inputError;

        internal bool Held { get; private set; }
        internal bool Pressed { get; private set; }
        internal bool SourceLost { get; private set; }
        internal bool Capturing { get { return listening != null; } }

        internal Bindings(ConfigFile config, ManualLogSource log)
        {
            this.config = config;
            this.log = log;
        }

        private static string DeviceKey(Controller controller)
        {
            if (controller is Keyboard) return "Keyboard";
            if (controller is Mouse) return "Mouse";
            Guid instance = controller.deviceInstanceGuid;
            if (instance != Guid.Empty) return "Joystick_" + instance.ToString("N");

            // Some XInput devices expose only a model. Do not persist transient
            // Rewired ids or include driver-provided strings in config keys.
            string model = controller.hardwareTypeGuid.ToString("N") + "|" +
                controller.hardwareIdentifier + "|" + controller.hardwareName;
            ulong hash = 14695981039346656037UL;
            foreach (char ch in model) hash = unchecked((hash ^ ch) * 1099511628211UL);
            return "Model_" + hash.ToString("x16");
        }

        private void Attach(Controller controller)
        {
            if (controller == null || !controller.isConnected) return;
            foreach (Device d in devices)
                if (ReferenceEquals(controller, d.Controller)) return;

            string key = DeviceKey(controller);
            int slot = 1;
            foreach (Device d in devices)
            {
                if (d.Key != key) continue;
                if (d.Controller == null)
                {
                    d.Controller = controller;
                    return;
                }
                slot++;
            }
            bool keyboard = controller is Keyboard;
            string entry = slot == 1 ? key : key + "_" + slot;
            devices.Add(new Device {
                Key = key, Slot = slot, Controller = controller,
                Name = string.IsNullOrEmpty(controller.name) ? "Controller" : controller.name,
                Binding = config.Bind<int>("Bindings", entry, keyboard ? (int)KeyCode.Backslash : -1,
                    keyboard ? "Keyboard KeyCode. Backslash = 92, unbound = -1." :
                               "Rewired button element id on this device. Unbound = -1.")
            });
        }

        private void Detach(Device device)
        {
            if (device == lastSource)
            {
                SourceLost = true;
                lastSource = null;
            }
            if (device == listening) CancelCapture();
            device.Controller = null;
            device.Armed = device.Down = false;
        }

        private void DisconnectAll()
        {
            foreach (Device d in devices) Detach(d);
            Held = Pressed = false;
        }

        private void Refresh()
        {
            // Rewired may be reset in-place by the game's input source menu.
            // Compare references so a replacement at a reused index is detected.
            var input = ReInput.controllers;
            var sticks = input.Joysticks;
            foreach (Device d in devices)
            {
                Controller c = d.Controller;
                if (c == null) continue;
                if (ReferenceEquals(input.Keyboard, c) || ReferenceEquals(input.Mouse, c) ||
                    (c is Joystick && sticks.Contains((Joystick)c)))
                {
                    if (c.isConnected) continue;
                }
                Detach(d);
            }
            Attach(input.Keyboard);
            Attach(input.Mouse);
            for (int i = 0; i < sticks.Count; i++) Attach(sticks[i]);
        }

        internal void Poll(bool allowGameplay)
        {
            Pressed = Held = SourceLost = false;
            try
            {
                if (!ReInput.isReady)
                {
                    DisconnectAll();
                    return;
                }
                Refresh();
                bool allow = allowGameplay && !Capturing;
                if (Capturing) Capture();
                // With pause reset disabled a pilot can edit the active binding.
                // Never leave Toggle latched after its off switch was removed.
                if (lastSource != null && lastSource.Binding.Value != lastButton)
                {
                    SourceLost = true;
                    lastSource = null;
                }
                foreach (Device d in devices)
                {
                    // Track each edge independently, then coalesce simultaneous
                    // presses. A second device can toggle off a held first one.
                    if (d.Step(allow) && !Pressed)
                    {
                        Pressed = true;
                        lastSource = d;
                        lastButton = d.Binding.Value;
                    }
                    Held |= d.Down;
                }
                inputError = false;
            }
            catch (Exception ex)
            {
                DisconnectAll();
                if (!inputError) log.LogWarning("Rewired input unavailable: " + ex.Message);
                inputError = true;
            }
        }

        private void Capture()
        {
            Keyboard keyboard = ReInput.controllers.Keyboard;
            if (!Application.isFocused || Time.realtimeSinceStartup >= deadline ||
                (keyboard != null && keyboard.GetKeyDown(KeyCode.Escape)))
            {
                CancelCapture();
                return;
            }
            ControllerPollingInfo hit = listening.Controller.PollForFirstButtonDown();
            if (!hit.success) return;
            int id = listening.IsKeyboard ? (int)hit.keyboardKey : hit.elementIdentifierId;
            if (id < 0 || (listening.IsKeyboard && hit.keyboardKey == KeyCode.None)) return;
            listening.Binding.Value = id;
            CancelCapture();
        }

        internal void CancelCapture()
        {
            listening = null;
        }

        private static bool GameUses(Device d)
        {
            if (d.Binding.Value < 0 || d.Controller == null) return false;
            int id = d.Binding.Value;
            foreach (var player in ReInput.players.AllPlayers)
            {
                var maps = player.controllers.maps.GetMaps(d.Controller);
                if (maps == null) continue;
                foreach (var map in maps)
                {
                    if (!d.IsKeyboard && map.ContainsElementIdentifier(id)) return true;
                    if (d.IsKeyboard)
                        foreach (var action in map.ElementMaps)
                            if (action.keyCode == (KeyCode)id) return true;
                }
            }
            return false;
        }

        private static string ButtonName(Device d, bool ru)
        {
            int id = d.Binding.Value;
            if (id < 0) return ru ? "Назначить" : "Bind";
            if (d.IsKeyboard)
                return id == (int)KeyCode.Backslash ? "\\ (Backslash)" : ((KeyCode)id).ToString();
            if (d.Controller != null)
            {
                var element = d.Controller.GetElementIdentifierById(id);
                if (element != null && !string.IsNullOrEmpty(element.name)) return element.name;
            }
            return "#" + id;
        }

        internal sealed class Row
        {
            public string DeviceName, ButtonName;
            public bool Conflict, Offline, Listening, Bound, Duplicate;
        }

        // Entries keep their index when a device goes offline. Existing listeners
        // on the settings panel will still refer to the correct controller.
        internal List<Row> Rows(bool ru)
        {
            var rows = new List<Row>(devices.Count);
            if (!ReInput.isReady || inputError) return rows;
            bool connected = false;
            foreach (Device d in devices)
            {
                string title = d.IsKeyboard ? (ru ? "Клавиатура" : "Keyboard") :
                    d.Key == "Mouse" ? (ru ? "Мышь" : "Mouse") : d.Name;
                if (d.Slot > 1) title += " #" + d.Slot;
                bool offline = d.Controller == null || !d.Controller.isConnected;
                connected |= !offline;
                rows.Add(new Row {
                    DeviceName = title,
                    ButtonName = listening == d ? (ru ? "Нажмите кнопку" : "Press a button")
                        : ButtonName(d, ru),
                    Conflict = !offline && GameUses(d),
                    Offline = offline,
                    Listening = listening == d,
                    Bound = d.Binding.Value >= 0,
                    Duplicate = d.Slot > 1
                });
            }
            if (!connected) rows.Clear();
            return rows;
        }

        internal void Listen(int index)
        {
            if (Capturing || !ReInput.isReady || inputError || index < 0 || index >= devices.Count) return;
            Device d = devices[index];
            if (d.Controller == null || !d.Controller.isConnected) return;
            listening = d;
            deadline = Time.realtimeSinceStartup + 12f;
        }

        internal void Clear(int index)
        {
            if (Capturing || !ReInput.isReady || inputError || index < 0 || index >= devices.Count) return;
            devices[index].Binding.Value = -1;
        }

        public void Dispose()
        {
            DisconnectAll();
            devices.Clear();
        }
    }
}
