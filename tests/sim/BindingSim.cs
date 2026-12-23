using System;
using System.Collections.Generic;
using UnityEngine;
using Rewired;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace BepInEx.Logging {
 public class ManualLogSource { public void LogWarning(string s){Console.WriteLine("Warning " + s);} }
}
namespace BepInEx.Configuration {
 public class ConfigEntry<T> { public T Value; }
 public class ConfigFile {
   public readonly Dictionary<string,object> Entries = new Dictionary<string,object>();
   public ConfigEntry<T> Bind<T>(string section,string key,T defaultValue, string desc) {
     if(!Entries.ContainsKey(key)) Entries[key]=new ConfigEntry<T> { Value=defaultValue };
     return (ConfigEntry<T>)Entries[key];
   }
   public int Id(string key){return ((ConfigEntry<int>)Entries[key]).Value;}
 }
}
namespace UnityEngine {
 public enum KeyCode { None=0, Escape=27, Backslash=92, U=117 }
 public static class Application { public static bool isFocused=true; }
 public static class Time { public static float realtimeSinceStartup=0f; }
}
namespace Rewired {
 public struct ControllerPollingInfo {
   public bool success;
   public KeyCode keyboardKey;
   public int elementIdentifierId;
 }
 public class Controller {
   public bool enabled=true, isConnected=true;
   public Guid deviceInstanceGuid,hardwareTypeGuid;
   public string hardwareIdentifier="sid",hardwareName="T-Flight",name="TFlight";
   public int down=-1;
   public bool GetButtonById(int id){return down==id;}
   public ControllerPollingInfo PollForFirstButtonDown(){return new ControllerPollingInfo {success=down>=0, keyboardKey=(KeyCode)down,elementIdentifierId=down};}
   public Controller GetElementIdentifierById(int id){return this;}
 }
 public class Keyboard:Controller {
   public bool GetKey(KeyCode key){return (int)key==down;}
   public bool GetKeyDown(KeyCode key){return (int)key==down;}
 }
 public class Mouse:Controller {}
 public class Joystick:Controller {}
 public class Helper {
   public Keyboard Keyboard=new Keyboard();
   public Mouse Mouse=new Mouse();
   public List<Joystick> Joysticks=new List<Joystick>();
   public List<Helper> AllPlayers=new List<Helper>();
   public List<Helper> ElementMaps=new List<Helper>();
   public Helper maps {get{return this;}}
   public Helper controllers {get{return this;}}
   public KeyCode keyCode;
   public bool ContainsElementIdentifier(int id){return false;}
   public List<Helper> GetMaps(Controller c){return new List<Helper>{this};}
 }
 public static class ReInput {
   public static Helper controllers=new Helper();
   public static Helper players=controllers;
   public static bool isReady;
 }
}
namespace GOverride {
 class Sim {
   static ConfigFile cfg = new ConfigFile();
   static Bindings b = new Bindings(cfg,new ManualLogSource());
   static int checks;
   static void Check(bool test,string name){if(!test)throw new Exception(name);checks++;}
   static void Bind(int row,Controller c,int id){
     b.Listen(row);
     Check(b.Capturing&&b.Rows(false)[row].Listening,"start capture "+row);
     c.down=id;
     b.Poll(false);
     Check(!b.Capturing&&!b.Pressed&&!b.Held,"no leaked capture "+row);
     b.Poll(true);
     Check(!b.Pressed&&!b.Held,"blocked until release "+row);
     c.down=-1;
     b.Poll(true);
   }
   static void Main(){
     var r=ReInput.controllers;
     var k=r.Keyboard;
     var m=r.Mouse;
     var j1=new Joystick{deviceInstanceGuid=Guid.NewGuid()};
     var j2=new Joystick{deviceInstanceGuid=Guid.NewGuid()};
     r.Joysticks.Add(j1);r.Joysticks.Add(j2);
     b.Poll(true);b.Listen(0);
     Check(!b.Capturing&&!b.Held&&!b.Pressed&&b.Rows(false).Count==0,"early startup");
     ReInput.isReady=true;
     b.Poll(true);
     Check(cfg.Id("Keyboard")==92&&cfg.Id("Mouse")==-1&&cfg.Entries.Count==4,"defaults");
     var rows=b.Rows(false);
     Check(rows.Count==4&&rows[0].DeviceName=="Keyboard"&&rows[0].Bound&&!rows[0].Offline,"keyboard row");
     Check(rows[1].DeviceName=="Mouse"&&!rows[1].Bound&&rows[1].ButtonName=="Bind","mouse row");
     Check(b.Rows(true)[1].DeviceName=="Мышь"&&b.Rows(true)[1].ButtonName=="Назначить","russian device labels");
     b.Listen(-1);b.Listen(4);b.Clear(-1);b.Clear(4);
     Check(!b.Capturing&&cfg.Id("Keyboard")==92,"stale button indices");
     k.down=92;
     b.Poll(true);Check(b.Pressed&&b.Held,"backslash");
     b.Poll(true);Check(!b.Pressed&&b.Held,"repeat");
     k.enabled=false;b.Poll(true);
     Check(!b.SourceLost&&!b.Held&&!b.Pressed&&!b.Rows(false)[0].Offline,"disabled input retains toggle source");
     k.enabled=true;b.Poll(true);
     Check(!b.SourceLost&&!b.Held&&!b.Pressed,"disabled input requires neutral");
     k.down=-1;b.Poll(true);k.down=92;b.Poll(true);
     Check(b.Pressed&&b.Held,"press after re-enable");
     b.Poll(false);Check(!b.Pressed&&!b.Held,"suspend");
     b.Poll(true);Check(!b.Pressed&&!b.Held,"guard previous");
     k.down=-1;b.Poll(true);
     Bind(1,m,4); Bind(2,j1,9); Bind(3,j2,11);
     Check(cfg.Id("Joystick_"+j1.deviceInstanceGuid.ToString("N"))==9&&cfg.Id("Joystick_"+j2.deviceInstanceGuid.ToString("N"))==11,"per-device");
     j2.down=9;b.Poll(true); Check(!b.Pressed&&!b.Held,"wrong device");
     m.down=4;k.down=92;b.Poll(true);
     Check(b.Pressed&&b.Held,"joint press");
     b.Poll(true);Check(!b.Pressed&&b.Held,"coalesced");
     k.down=-1;b.Poll(true);Check(!b.Pressed&&b.Held,"sustain mouse");
     m.down=-1;b.Poll(true);Check(!b.Pressed&&!b.Held,"neutral");
     j2.down=-1;b.Poll(true);
     k.down=92;b.Poll(true);
     j1.down=9;b.Poll(true);Check(b.Pressed&&b.Held,"second device edge");
     r.Joysticks.Remove(j1);b.Poll(true);Check(!b.Pressed&&b.Held&&b.SourceLost,"source lost while other held");
     b.Poll(true);Check(!b.SourceLost,"one lost pulse");
     k.down=-1;r.Joysticks.Add(j1);b.Poll(true);Check(!b.Pressed&&!b.Held,"reconnect held");
     j1.down=-1;b.Poll(true);j1.down=9;b.Poll(true);Check(b.Pressed&&b.Held,"new press");
     j1.down=-1;b.Poll(true);r.Joysticks.Remove(j1);b.Poll(false);
     Check(b.SourceLost&&!b.Held,"released toggle lost while UI");
     b.Listen(2);Check(!b.Capturing&&b.Rows(false)[2].Offline&&b.Rows(false)[2].Bound,"offline");
     b.Listen(0);b.Clear(0);b.Listen(1);
     Check(b.Rows(false)[0].Listening&&cfg.Id("Keyboard")==92,"capture excludes other actions");
     k.down=27;b.Poll(false);k.down=-1;
     Check(!b.Capturing&&cfg.Id("Keyboard")==92,"esc");
     b.Listen(0);Time.realtimeSinceStartup=13;b.Poll(false);
     Check(!b.Capturing&&cfg.Id("Keyboard")==92,"timeout");
     Bind(0,k,117);Check(cfg.Id("Keyboard")==117,"rebind");
     b.Clear(1);Check(cfg.Id("Mouse")==-1,"clear mouse");
     ReInput.players.AllPlayers.Add(ReInput.players);
     ReInput.players.ElementMaps.Add(new Helper{keyCode=KeyCode.U});
     Check(b.Rows(false)[0].Conflict&&!b.Rows(false)[1].Conflict,"warn conflict");
     b.Dispose();
     b=new Bindings(cfg,new ManualLogSource());
     r.Joysticks.Add(j1);b.Poll(true);
     j1.down=9;b.Poll(true);Check(b.Pressed&&b.Held,"device reorder persisted");
     ReInput.isReady=false;b.Poll(true);Check(b.SourceLost&&!b.Pressed&&!b.Held&&b.Rows(false).Count==0,"Rewired reset");
     ReInput.isReady=true;b.Poll(true);Check(!b.Pressed&&!b.Held,"Rewired reconnect held");
     j1.down=-1;b.Poll(true);
     var a=new Joystick();var z=new Joystick();
     r.Joysticks.Add(a);r.Joysticks.Add(z);b.Poll(true);
     Bind(4,a,19);Bind(5,z,20);
     Check(b.Rows(false)[5].Duplicate&&b.Rows(false)[5].DeviceName.EndsWith("#2"),"duplicate warning");
     z.down=19;b.Poll(true);Check(!b.Held&&!b.Pressed,"different slots");
     z.down=20;b.Poll(true);Check(b.Pressed&&b.Held,"slot 2");
     z.down=-1;b.Poll(false);b.Clear(5);b.Poll(false);
     Check(b.SourceLost&&!b.Held,"active binding cleared");
     b.Poll(true);k.down=117;b.Poll(true);Check(b.Held&&b.Pressed,"active key");
     k.down=-1;b.Poll(false);b.Listen(0);k.down=92;b.Poll(false);
     Check(b.SourceLost&&!b.Held,"active binding replaced");
     b.Listen(1);Application.isFocused=false;b.Poll(false);
     Check(!b.Capturing,"cancel capture on focus loss");
     r.Keyboard=null;r.Mouse=null;r.Joysticks.Clear();b.Poll(false);
     Check(b.Rows(false).Count==0,"no devices");
     Console.WriteLine("PASS: "+checks+" input checks (simulated)");
   }
 }
}
