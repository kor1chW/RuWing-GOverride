using System;
public enum GameState { SinglePlayer, Multiplayer, ServerWaiting, Menu }
public static class GameManager { public static GameState gameState; }
namespace BepInEx.Logging { public class ManualLogSource { public void LogWarning(string message){Console.WriteLine("Expected warning in mock: "+message);} } }
namespace Mirage {
 public class NetworkIdentity {}
 public class NetworkWorld {
    public NetworkIdentity Identity = new NetworkIdentity();
    public bool TryGetIdentity(uint id, out NetworkIdentity identity) { identity=Identity; return id==1; }
 }
 public class NetworkServer {
    public bool Active,Listening,IsHost;
    public NetworkClient LocalClient;
    public NetworkWorld World;
 }
 public class NetworkPlayer { public bool IsConnected=true,IsAuthenticated=true; }
 public class NetworkClient {
    public bool IsHost,IsConnected;
    public NetworkPlayer Player = new NetworkPlayer();
    public NetworkWorld World;
 }
}
namespace NuclearOption.Networking {
 public class NetworkManagerNuclearOption {
   public static bool IsLoaded=true;
   public static NetworkManagerNuclearOption i=new NetworkManagerNuclearOption();
   public Mirage.NetworkClient Client = new Mirage.NetworkClient();
   public Mirage.NetworkServer Server = new Mirage.NetworkServer();
 }
}
namespace NuclearOption.Chat {
 using NuclearOption.ModdingApi;
 public class ChatCommandManager {
    public static ChatCommandManager i;
    public bool IsServer,IsClientOnly;
    public Mirage.NetworkClient Client;
    public Mirage.NetworkServer Server;
    public Mirage.NetworkWorld World;
    public Mirage.NetworkIdentity Identity;
    public uint NetId=1;
    public ChatCommandDescriptor? Received;
    public bool TryGetModServerCommandDescriptor(string name,out ChatCommandDescriptor entry) {
        entry=Received.GetValueOrDefault(); return Received.HasValue;
    }
 }
 public class ChatCommand { public ChatCommandDescriptor Descriptor; }
 public struct ChatCommandDescriptor {
    public string Name,Description;
    public PermissionLevel RequiredPermissionLevel;
    public string[] Aliases;
    public int[] Arguments;
 }
 public static class ChatCommandCollections {
    public static ChatCommand Existing;
    public static bool TryGetModServerCommand(string name, out ChatCommand current) { current=Existing; return current!=null; }
    public static bool TryGetBuiltInServerCommand(string name, out ChatCommand current) {current=null; return false;}
    public static bool TryGetClientCommand(string name, out ChatCommand current) {current=null; return false;}
 }
}
namespace NuclearOption.ModdingApi {
 using NuclearOption.Chat;
 public enum PermissionLevel { Player }
 public struct ChatCommandResult { public static ChatCommandResult Ok(string s) {return new ChatCommandResult();} }
 public class ChatCommandRequest {}
 public delegate ChatCommandResult ChatCommandCallback(ChatCommandRequest p);
 public static class ChatCommands {
    public static int Writes;
    public static bool RegisterServerCommand(string name,string description,ChatCommandCallback cb,int[] args,PermissionLevel lev,string[] aliases) {
      Writes++; var descriptor = new ChatCommandDescriptor { Name=name, Description=description, RequiredPermissionLevel=lev, Arguments=new int[0], Aliases=new string[0] };
      ChatCommandCollections.Existing = new ChatCommand { Descriptor=descriptor };
      ChatCommandManager.i.Received=descriptor;
      return true;
    }
    public static void UnregisterServerCommand(string name) {Writes++;ChatCommandCollections.Existing=null;ChatCommandManager.i.Received=null;}
 }
}
namespace GOverride {
 using NuclearOption.Chat;
 using NuclearOption.Networking;
 using NuclearOption.ModdingApi;
 using Mirage;
 class Runner {
   static int checks;
   static void Expect(bool b,string msg){if(!b)throw new Exception(msg); checks++;}
   public static void Main(){
     var y=new HostPolicy(new BepInEx.Logging.ManualLogSource());
     var net=NetworkManagerNuclearOption.i; var c=net.Client; var s=net.Server;
     GameManager.gameState=GameState.SinglePlayer;
     Expect(y.Poll(true,true)==Limits.None,"uninitialized session");
     s.Active=s.IsHost=true;s.LocalClient=c;c.IsConnected=c.IsHost=true;
     Expect(y.Poll(false,false)==Limits.Both,"solo");
     s.Listening=true; Expect(y.Poll(true,true)==Limits.None,"not solo");
     GameManager.gameState=GameState.Multiplayer;
     Expect(y.Poll(true,true)==Limits.None,"no commands");
     s.World=new NetworkWorld(); var mgr = ChatCommandManager.i=new ChatCommandManager{Server=s,Client=c,IsServer=true,World=s.World,Identity=s.World.Identity};
     Expect(y.Poll(false,false)==Limits.None&&y.IsHost,"blocked host");
     Expect(y.Poll(true,false)==Limits.G,"grant G");var g=mgr.Received;
     int writes=ChatCommands.Writes;
     for(int i=0;i<1000;i++) y.Poll(true,false);
     Expect(ChatCommands.Writes==writes,"redundant sends");
     Expect(y.Poll(false,true)==Limits.AoA,"grant AoA");
     Expect(y.Poll(true,true)==Limits.Both,"grant both");
     Expect(y.Poll(false,false)==Limits.None,"revoke both");
     GameManager.gameState=GameState.Menu;Expect(y.Poll(true,true)==Limits.None&&!mgr.Received.HasValue,"menu cleanup");
     GameManager.gameState=GameState.Multiplayer;
     var other = ChatCommandCollections.Existing=new ChatCommand();
     Expect(y.Poll(true,true)==Limits.None&&ChatCommandCollections.Existing==other,"collision");
     ChatCommandCollections.Existing=null;
     Expect(y.Poll(true,true)==Limits.Both,"after collision");
     ChatCommandCollections.Existing=other;
     y.Dispose();Expect(ChatCommandCollections.Existing==other,"dispose other");
     Expect(y.Poll(true,true)==Limits.None,"disposed");
     ChatCommandCollections.Existing=null; y=new HostPolicy(null);
     s.Active=false; c.IsHost=false; c.World=new NetworkWorld();
     mgr=ChatCommandManager.i=new ChatCommandManager{Client=c,IsClientOnly=true,World=c.World,Identity=c.World.Identity};
     Expect(y.Poll(true,true)==Limits.None&&!y.IsHost,"unmodded server");
     mgr.Received=g;
     Expect(y.Poll(true,true)==Limits.G,"authenticated client");
     c.Player.IsAuthenticated=false;
     Expect(y.Poll(true,true)==Limits.None,"unauthenticated client");
     c.Player.IsAuthenticated=true;c.IsConnected=false;
     Expect(y.Poll(true,true)==Limits.None,"disconnect");
     c.IsConnected=true;c.World=new NetworkWorld();
     Expect(y.Poll(true,true)==Limits.None,"prior world");
     mgr.World=c.World;
     Expect(y.Poll(true,true)==Limits.None,"stale identity");
     mgr.Identity=c.World.Identity;
     Expect(y.Poll(false,false)==Limits.G,"current identity");
     mgr.Received=null;
     Expect(y.Poll(true,true)==Limits.None,"withdrawn");
     Console.WriteLine("PASS synthetic role transitions / ownership / withdrawal: "+checks+" checks");
   }
 }
}
