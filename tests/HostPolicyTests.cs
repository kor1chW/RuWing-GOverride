using System;
using Mirage.Collections;
using Mirage.Serialization;
using NuclearOption.Chat;
using NuclearOption.ModdingApi;

namespace GOverride
{
    internal static class HostPolicyTests
    {
        private static ChatCommandDescriptor Entry(Limits granted)
        {
            return new ChatCommandDescriptor(HostProtocol.Command, HostProtocol.Describe(granted),
                                             null, PermissionLevel.Player, null);
        }

        private static void Check(ChatCommandDescriptor descriptor, Limits expected, bool valid)
        {
            Limits actual;
            if (HostProtocol.TryRead(descriptor, out actual) != valid || actual != expected)
                throw new Exception("Invalid host policy result for " + descriptor.Name + " / " + descriptor.Description);
        }

        internal static void Run()
        {
            foreach (Limits value in new[] { Limits.None, Limits.G, Limits.AoA, Limits.Both })
                Check(Entry(value), value, true);
            Check(Entry((Limits)7), Limits.None, true);
            Check(default(ChatCommandDescriptor), Limits.None, false);

            var other = Entry(Limits.Both);
            other.Name = "othermod";
            other.Aliases = new[] { HostProtocol.Command };
            Check(other, Limits.None, false);
            other = Entry(Limits.Both);
            other.RequiredPermissionLevel = PermissionLevel.Admin;
            Check(other, Limits.None, false);
            other = Entry(Limits.Both);
            other.Arguments = new ChatCommandArgument[1];
            Check(other, Limits.None, false);
            other = Entry(Limits.Both);
            other.Description = other.Description.Replace("v1", "v2");
            Check(other, Limits.None, false);
            other = Entry(Limits.Both);
            other.Description += " (disabled)";
            Check(other, Limits.None, false);
            Console.WriteLine("PASS GOverride host policy, all grants + malformed or incompatible descriptors");

            // Unity's Mirage assembly uses mscorlib.ReadOnlySpan in WriteBytes.
            if (Environment.Version.Major >= 6) CheckWire();
            else Console.WriteLine("SKIP Mirage wire test, run the tests on .NET 8");
        }

        private static void CheckWire()
        {
            // Bind the game's generated serialization routines in the test
            // process, without launching Unity or contacting a network service.
            var codec = typeof(ChatCommandDescriptor).Assembly.GetType("Mirage.GeneratedNetworkCode", true);
            var write = codec.GetMethod("_Write_NuclearOption.Chat.ChatCommandDescriptor");
            var read = codec.GetMethod("_Read_NuclearOption.Chat.ChatCommandDescriptor");
            Writer<ChatCommandDescriptor>.Write = (Action<NetworkWriter, ChatCommandDescriptor>)
                Delegate.CreateDelegate(typeof(Action<NetworkWriter, ChatCommandDescriptor>), write);
            Reader<ChatCommandDescriptor>.Read = (Func<NetworkReader, ChatCommandDescriptor>)
                Delegate.CreateDelegate(typeof(Func<NetworkReader, ChatCommandDescriptor>), read);

            var host = new SyncList<ChatCommandDescriptor>();
            var client = new SyncList<ChatCommandDescriptor>();
            var writer = new NetworkWriter(1024);
            var other = new ChatCommandDescriptor("othermod", "unrelated", null, PermissionLevel.Player, null);
            host.Add(other);
            host.Add(Entry(Limits.Both));
            host.Flush();
            host.OnSerializeAll(writer);
            using (var reader = new NetworkReader())
            {
                reader.Reset(writer.ToArray());
                client.OnDeserializeAll(reader);
            }
            Check(client[1], Limits.Both, true);
            foreach (var value in new[] { Limits.AoA, Limits.None, Limits.G, Limits.Both })
            {
                // Native UnregisterServerCommand + RegisterServerCommand sequence.
                host.RemoveAt(1);
                host.Add(Entry(value));
                TransferChanges(host, client, writer);
                if (client.Count != 2 || client[0].Name != other.Name)
                    throw new Exception("Unexpected command list after changing policy");
                Check(client[1], value, true);
            }
            host.RemoveAt(1);
            TransferChanges(host, client, writer);
            if (client.Count != 1 || client[0].Name != other.Name)
                throw new Exception("Stale host grant after command removal");
            Console.WriteLine("PASS Mirage SyncList binary round trip, late join + updates + removal");
        }

        private static void TransferChanges(SyncList<ChatCommandDescriptor> host, SyncList<ChatCommandDescriptor> client,
                                            NetworkWriter writer)
        {
            writer.Reset();
            host.OnSerializeDelta(writer);
            using (var reader = new NetworkReader())
            {
                reader.Reset(writer.ToArray());
                client.OnDeserializeDelta(reader);
            }
            host.Flush();
        }
    }
}
