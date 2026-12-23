using System;
using BepInEx.Logging;
using Mirage;
using NuclearOption.Chat;
using NuclearOption.ModdingApi;
using NuclearOption.Networking;

namespace GOverride
{
    // The game's server-command catalogue is already replicated, including to late
    // joiners. Only the server registers this read-only status command. There are
    // no chat sends, outgoing command calls or custom packets in this protocol.
    internal static class HostProtocol
    {
        internal const string Command = "goverride";
        private const string Prefix = "GOverride v1 | Allowed overrides: ";
        private const string Denied = Prefix + "none";
        private const string GOnly = Prefix + "G";
        private const string AoAOnly = Prefix + "AoA";
        private const string Both = Prefix + "G + AoA";

        internal static string Describe(Limits granted)
        {
            switch (granted)
            {
                case Limits.G: return GOnly;
                case Limits.AoA: return AoAOnly;
                case Limits.Both: return Both;
                default: return Denied;
            }
        }

        internal static bool TryRead(ChatCommandDescriptor entry, out Limits granted)
        {
            granted = Limits.None;
            // The game also matches aliases. Require the exact command and schema.
            if (entry.Name != Command || entry.RequiredPermissionLevel != PermissionLevel.Player ||
                entry.Aliases == null || entry.Aliases.Length != 0 ||
                entry.Arguments == null || entry.Arguments.Length != 0) return false;
            switch (entry.Description)
            {
                case GOnly: granted = Limits.G; return true;
                case AoAOnly: granted = Limits.AoA; return true;
                case Both: granted = Limits.Both; return true;
                case Denied: return true;
                default: return false;
            }
        }
    }

    internal sealed class HostPolicy : IDisposable
    {
        private readonly ManualLogSource log;
        private ChatCommand owned;
        private bool disposed;
        private bool warned;

        internal bool IsHost { get; private set; }
        internal bool Online { get; private set; }
        internal string Status { get; private set; }

        internal HostPolicy(ManualLogSource log)
        {
            this.log = log;
            Status = "No active mission";
        }

        internal Limits Poll(bool hostAllowG, bool hostAllowAoA)
        {
            IsHost = false;
            Online = false;
            if (disposed) return Limits.None;
            try
            {
                var state = GameManager.gameState;
                Online = state == GameState.Multiplayer || state == GameState.ServerWaiting;
                var net = NetworkManagerNuclearOption.IsLoaded ? NetworkManagerNuclearOption.i : null;
                if (net == null || net.Server == null || net.Client == null)
                    return Inactive("No active mission");

                var server = net.Server;
                var client = net.Client;
                // Single player uses a non-listening Mirage host. Never infer
                // offline from an empty player list or a lost client connection.
                if (state == GameState.SinglePlayer && server.Active && !server.Listening &&
                    server.IsHost && server.LocalClient == client && client.IsHost && client.IsConnected)
                {
                    Unpublish();
                    Status = "Single player";
                    return Limits.Both;
                }
                if (state != GameState.Multiplayer) return Inactive("No active mission");
                IsHost = server.Active && server.Listening;
                var commands = ChatCommandManager.i;
                if (commands == null) return Inactive("Waiting for host policy");

                if (IsHost)
                {
                    if (!commands.IsServer || commands.Server != server ||
                        !InWorld(commands, server.World))
                        return Inactive("Waiting for server");
                    Limits selected = (hostAllowG ? Limits.G : Limits.None) |
                                      (hostAllowAoA ? Limits.AoA : Limits.None);
                    if (!Publish(commands, selected))
                        return Inactive("Policy publication failed");
                    Status = HostProtocol.Describe(selected);
                    return selected;
                }

                Unpublish();
                // NetworkManager survives reconnects. Read only the currently
                // spawned, authenticated connection's server-owned catalogue.
                if (server.Active || client.IsHost || !client.IsConnected ||
                    client.Player == null || !client.Player.IsConnected || !client.Player.IsAuthenticated ||
                    !commands.IsClientOnly || commands.Client != client ||
                    !InWorld(commands, client.World))
                    return Inactive("Waiting for host policy");

                ChatCommandDescriptor entry;
                Limits granted;
                if (!commands.TryGetModServerCommandDescriptor(HostProtocol.Command, out entry) ||
                    !HostProtocol.TryRead(entry, out granted))
                    return Inactive("Host permission unavailable");
                Status = HostProtocol.Describe(granted);
                return granted;
            }
            catch (Exception ex)
            {
                Warn("Host policy disabled: " + ex.GetType().Name);
                return Inactive("Host policy unavailable");
            }
        }

        private static bool InWorld(ChatCommandManager commands, NetworkWorld world)
        {
            NetworkIdentity current;
            return world != null && commands.World == world &&
                   world.TryGetIdentity(commands.NetId, out current) && current == commands.Identity;
        }

        private Limits Inactive(string reason)
        {
            Unpublish();
            Status = reason;
            return Limits.None;
        }

        private bool Publish(ChatCommandManager commands, Limits selected)
        {
            var description = HostProtocol.Describe(selected);
            if (owned != null && owned.Descriptor.Description != description) Unpublish();
            if (owned == null && !Register(description)) return false;
            ChatCommandDescriptor entry;
            Limits actual;
            return commands.TryGetModServerCommandDescriptor(HostProtocol.Command, out entry) &&
                   HostProtocol.TryRead(entry, out actual) && actual == selected;
        }

        private bool Register(string description)
        {
            ChatCommand existing;
            if (ChatCommandCollections.TryGetModServerCommand(HostProtocol.Command, out existing) ||
                ChatCommandCollections.TryGetBuiltInServerCommand(HostProtocol.Command, out existing) ||
                ChatCommandCollections.TryGetClientCommand(HostProtocol.Command, out existing))
            {
                Warn("Command /goverride is already in use. Overrides disabled.");
                return false;
            }
            // Register/Unregister update Mirage's native SyncList. This also
            // refreshes help text for pilots who do not have this plugin.
            if (!ChatCommands.RegisterServerCommand(HostProtocol.Command, description,
                    new ChatCommandCallback(delegate(ChatCommandRequest request)
                    {
                        return ChatCommandResult.Ok(description);
                    }), null, PermissionLevel.Player, null)) return false;
            return ChatCommandCollections.TryGetModServerCommand(HostProtocol.Command, out owned);
        }

        private void Unpublish()
        {
            if (owned == null) return;
            try
            {
                ChatCommand current;
                if (ChatCommandCollections.TryGetModServerCommand(HostProtocol.Command, out current) &&
                    ReferenceEquals(current, owned))
                    ChatCommands.UnregisterServerCommand(HostProtocol.Command);
                owned = null;
            }
            catch (Exception ex)
            {
                Warn("Could not withdraw host policy: " + ex.GetType().Name);
            }
        }

        private void Warn(string message)
        {
            if (warned) return;
            warned = true;
            if (log != null) log.LogWarning(message);
        }

        public void Dispose()
        {
            disposed = true;
            IsHost = false;
            Online = false;
            Status = "Disabled";
            Unpublish();
        }
    }
}
